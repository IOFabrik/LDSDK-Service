using LDSDK.Core;
using L5xploderLib;
using L5xploderLib.Services;
using Xunit;

namespace LDSDK.Core.Tests;

public sealed class RebuildTests : IDisposable
{
    private const string Main = "RSLogix5000Content/RSLogix5000Content.xml";
    private readonly string root = Path.Combine(Path.GetTempPath(), "ldsdk-rebuild-" + Guid.NewGuid());
    private readonly List<string> stages = [];
    private string Operations => Path.Combine(root, "operations");

    private GenerateRequest Request(string fixture = "sample_structured_text.L5X")
    {
        var id = Guid.NewGuid().ToString("D");
        var work = Path.Combine(Operations, id);
        var input = Path.Combine(work, "input");
        Directory.CreateDirectory(input);
        using var l5x = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "fixtures", fixture));
        L5xExploder.Explode(l5x, L5xDefaultConfig.DefaultConfig,
            PersistenceServiceFactory.Create(L5xSerializationOptions.DefaultOptions, input));
        return new(Protocol.Version, id, "rebuild", input, work);
    }

    // The stand-in ACD holds the L5X text. Edits applied on export represent
    // content that the SDK changed or dropped.
    private Task<GenerateResult> Run(GenerateRequest request, Func<string, string>? exported = null, Action? duringBuild = null) =>
        Run(request, new Converter((source, destination, settled) =>
        {
            var text = File.ReadAllText(source);
            if (destination.EndsWith(".ACD")) duringBuild?.Invoke();
            else if (exported != null) text = exported(text);
            File.WriteAllText(destination, text);
            settled();
            return Task.CompletedTask;
        }));

    private Task<GenerateResult> Run(GenerateRequest request, ILogixConverter converter) =>
        new GenerationPipeline(converter).RunAsync(request, Operations, Path.Combine(root, "state"), p => stages.Add(p.Stage));

    private static void AssertNoAcd(GenerateRequest request, GenerateResult result)
    {
        Assert.False(result.Success);
        Assert.Null(result.Manifest);
        Assert.Null(result.OutputRoot);
        Assert.False(File.Exists(Path.Combine(request.WorkDirectory, "rebuilt.ACD")));
    }

    [Fact]
    public void RefusesLinkInsideProjectFiles()
    {
        if (OperatingSystem.IsWindows()) return; // The Windows smoke test covers junctions.
        var input = Request().SourcePath;
        GenerationPipeline.RequireCompleteOutput(input);
        var outside = Directory.CreateDirectory(Path.Combine(root, "outside")).FullName;
        File.WriteAllText(Path.Combine(outside, "secret.xml"), "<Secret/>");
        var tags = Directory.CreateDirectory(Path.Combine(input, "RSLogix5000Content", "Deep", "Tags")).FullName;
        Directory.CreateSymbolicLink(Path.Combine(tags, "Linked"), outside);
        Assert.Equal("unsafePath", Assert.Throws<GenerationFailure>(() => GenerationPipeline.RequireCompleteOutput(input)).Code);
    }

    [Fact]
    public async Task ReturnsVerifiedAcdWithPreview()
    {
        var request = Request();
        var result = await Run(request, text => text.Replace("ProjectCreationDate=\"", "ProjectCreationDate=\"Later "));
        Assert.True(result.Success, result.FailureCode);
        Assert.Empty(result.Unchecked!);
        Assert.Equal(new[] { "reconstruct", "build", "export", "explode" }, stages);
        var acd = GenerationPipeline.HashFile(Path.Combine(request.WorkDirectory, "rebuilt.ACD"));
        Assert.Equal(acd, new FileDigest(result.Manifest!.Source.Sha256, result.Manifest.Source.SizeBytes));
        Assert.All(result.Manifest.Files, file => Assert.Equal(file.Sha256,
            GenerationPipeline.HashFile(Path.Combine(result.OutputRoot!, file.Path)).Sha256));
        Assert.Equal(new[] { "input", "output", "rebuilt.ACD" },
            Directory.GetFileSystemEntries(request.WorkDirectory).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task FailsAndNamesChangedReadableContent()
    {
        var request = Request();
        var result = await Run(request, text => text.Replace("TimeSlice=\"20\"", "TimeSlice=\"21\"").Replace("<Tag Name=\"", "<Tag Name=\"X"));
        AssertNoAcd(request, result);
        Assert.Equal("contentDiffers", result.FailureCode);
        Assert.NotEmpty(result.Differences!);
        Assert.All(result.Differences!, path => Assert.StartsWith("RSLogix5000Content/", path));
    }

    [Fact]
    public async Task ListsEncodedContentThatCannotBeCompared()
    {
        var result = await Run(Request("raC_Opr_HTTP_Client_deps.L5X"), ReplaceFirstEncodedText);
        Assert.True(result.Success, result.FailureCode);
        Assert.Single(result.Unchecked!);
        Assert.Contains("AddOnInstructionDefinitions", result.Unchecked![0]);
    }

    [Fact]
    public async Task FailsWhenReadablePartOfProtectedInstructionChanges()
    {
        var request = Request("raC_Opr_HTTP_Client_deps.L5X");
        var result = await Run(request, text => text.Replace("Convert an Array of Bytes", "Changed"));
        AssertNoAcd(request, result);
        Assert.Equal("contentDiffers", result.FailureCode);
    }

    private static string ReplaceFirstEncodedText(string text)
    {
        var document = System.Xml.Linq.XDocument.Parse(text, System.Xml.Linq.LoadOptions.PreserveWhitespace);
        var content = document.Descendants("EncodedData").First().Nodes().OfType<System.Xml.Linq.XText>().Last(node => node.Value.Trim() != "");
        content.Value = "AAAA" + content.Value.TrimStart();
        return document.ToString(System.Xml.Linq.SaveOptions.DisableFormatting);
    }

    [Fact]
    public async Task ListsSafetyLockThatCannotBePreserved()
    {
        var request = Request("minimal.L5X");
        var main = Path.Combine(request.SourcePath, Main);
        File.WriteAllText(main, File.ReadAllText(main).Replace("<SafetyInfo", "<SafetyInfo SafetyLocked=\"true\" SafetySignature=\"16#1234\""));
        var result = await Run(request, text => text.Replace("SafetyLocked=\"true\" SafetySignature=\"16#1234\"", "SafetyLocked=\"false\""));
        Assert.True(result.Success, result.FailureCode);
        Assert.Equal(new[] { "safetyLock" }, result.Unchecked);
    }

    [Fact]
    public async Task RejectsInputChangedDuringBuild()
    {
        var request = Request();
        var result = await Run(request, duringBuild: () => File.AppendAllText(Path.Combine(request.SourcePath, Main), "\n"));
        AssertNoAcd(request, result);
        Assert.Equal("sourceChanged", result.FailureCode);
    }

    [Theory]
    [InlineData("build", true, "invalidBuild")]
    [InlineData("export", true, "invalidExport")]
    [InlineData("build", false, "buildFailed")]
    [InlineData("export", false, "exportFailed")]
    public async Task ReportsMissingOutputAndSdkFailureByStage(string stage, bool missing, string code)
    {
        var request = Request();
        var before = Directory.GetFiles(request.SourcePath, "*", SearchOption.AllDirectories)
            .ToDictionary(path => path, path => GenerationPipeline.HashFile(path));
        var result = await Run(request, new Converter((source, destination, settled) =>
        {
            settled();
            if (stages[^1] != stage) File.Copy(source, destination);
            else if (!missing) throw new IOException("vendor failure");
            return Task.CompletedTask;
        }));
        AssertNoAcd(request, result);
        Assert.Equal(code, result.FailureCode);
        Assert.All(before, file => Assert.Equal(file.Value, GenerationPipeline.HashFile(file.Key)));
    }

    [Fact]
    public async Task ReportsMissingLogixVersionSeparately()
    {
        var result = await Run(Request(), new Converter((_, _, settled) =>
        {
            settled();
            throw new InvalidOperationException("Required Logix Designer version: 36.0 is not installed.");
        }));
        Assert.Equal("versionUnavailable", result.FailureCode);
    }

    [Theory]
    [InlineData(Main)]
    [InlineData("RSLogix5000Content/export-options.yaml")]
    public async Task RejectsIncompleteInputWithoutCallingSdk(string missing)
    {
        var request = Request();
        File.Delete(Path.Combine(request.SourcePath, missing));
        var result = await Run(request, new Converter((_, _, _) => throw new Exception("must not run")));
        AssertNoAcd(request, result);
        Assert.Equal("invalidInput", result.FailureCode);
        Assert.True(result.SdkCleanupConfirmed);
    }

    [Fact]
    public async Task RejectsMalformedXmlAsInvalidInput()
    {
        var request = Request();
        File.WriteAllText(Path.Combine(request.SourcePath, Main), "<<<<<<< conflict");
        var result = await Run(request, new Converter((_, _, _) => throw new Exception("must not run")));
        Assert.Equal("invalidInput", result.FailureCode);
    }

    [Fact]
    public async Task RequiresInputInsideItsOwnOperation()
    {
        var other = Request();
        var request = Request() with { SourcePath = other.SourcePath };
        var result = await Run(request, new Converter((_, _, _) => throw new Exception("must not run")));
        Assert.Equal("invalidSource", result.FailureCode);
    }

    private sealed class Converter(Func<string, string, Action, Task> action) : ILogixConverter
    {
        public Task ConvertAsync(string source, string destination, Action settled) => action(source, destination, settled);
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }
}
