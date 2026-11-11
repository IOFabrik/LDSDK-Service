using System.Text.Json;
using LDSDK.Core;
using Xunit;

namespace LDSDK.Core.Tests;

public sealed class GenerationTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "ldsdk-tests-" + Guid.NewGuid());
    private string Operations => Path.Combine(root, "operations");
    private string State => Path.Combine(root, "state");

    private GenerateRequest Request(string name = "Controller.ACD")
    {
        Directory.CreateDirectory(Operations);
        var source = Path.Combine(root, "source.with.dots", name);
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllText(source, "original source");
        var id = Guid.NewGuid().ToString("D");
        var work = Path.Combine(Operations, id);
        Directory.CreateDirectory(work);
        return new(Protocol.Version, id, "exportExplode", source, work);
    }

    [Theory]
    [InlineData("Controller.ACD", true)]
    [InlineData("Controller.acd", true)]
    [InlineData("Controller.AcD", true)]
    [InlineData("Controller.BAK042.ACD", false)]
    [InlineData("Controller.something.acd", false)]
    [InlineData("Controller.acd.something", false)]
    [InlineData("Controller.txt", false)]
    [InlineData("Controller", false)]
    [InlineData(".ACD", false)]
    public void MatchesPhaseOneEligibility(string name, bool expected) =>
        Assert.Equal(expected, GenerationPaths.IsEligibleName(name));

    [Fact]
    public async Task CopiesOnceAndUsesCopyAfterSourceChanges()
    {
        var request = Request();
        var expectedSource = GenerationPipeline.HashFile(request.SourceAcdPath);
        var stages = new List<string>();
        var exporter = new Exporter((copy, output, settled) =>
        {
            File.WriteAllText(request.SourceAcdPath, "later Studio save");
            Assert.Equal("original source", File.ReadAllText(copy));
            File.Copy(Fixture("sample_structured_text.L5X"), output);
            settled();
            return Task.CompletedTask;
        });
        var result = await new GenerationPipeline(exporter, SigningTests.Signer()).RunAsync(request, Operations, State, p => stages.Add(p.Stage));
        Assert.True(result.Success);
        Assert.Equal(new[] { "copy", "export", "explode" }, stages);
        Assert.Equal("later Studio save", File.ReadAllText(request.SourceAcdPath));
        Assert.False(File.Exists(Path.Combine(request.WorkDirectory, "input.ACD")));
        Assert.False(File.Exists(Path.Combine(request.WorkDirectory, "export.L5X")));
        Assert.NotEmpty(Directory.GetFiles(result.OutputRoot!, "*.st", SearchOption.AllDirectories));
        var files = Directory.GetFiles(result.OutputRoot!, "*.xml", SearchOption.AllDirectories);
        Assert.Contains(files, p => File.ReadAllText(p).Contains("Type=\"ST\""));
        Assert.NotNull(result.Manifest);
        Assert.Equal(2, result.Manifest.Generator.FormatVersion);
        Assert.Equal(expectedSource, new FileDigest(result.Manifest.Source.Sha256, result.Manifest.Source.SizeBytes));
        Assert.NotNull(result.Manifest!.Files);
        Assert.Equal(result.Manifest!.Files.Select(f => f.Path).Order(StringComparer.Ordinal), result.Manifest!.Files.Select(f => f.Path));
        Assert.Equal(Directory.GetFiles(result.OutputRoot!, "*", SearchOption.AllDirectories).Length, result.Manifest!.Files.Count);
        foreach (var file in result.Manifest!.Files)
            Assert.Equal(GenerationPipeline.HashFile(Path.Combine(result.OutputRoot!, file.Path)), new FileDigest(file.Sha256, file.SizeBytes));
    }

    [Fact]
    public async Task RejectsPrivateSourceMutationDuringExport()
    {
        var request = Request();
        var result = await Run(request, new Exporter((copy, output, settled) =>
        {
            File.WriteAllText(copy, "mutated by exporter");
            File.Copy(Fixture("sample_structured_text.L5X"), output);
            settled();
            return Task.CompletedTask;
        }));
        Assert.False(result.Success);
        Assert.Equal("sourceChanged", result.FailureCode);
        Assert.True(result.SdkCleanupConfirmed);
        Assert.Null(result.Manifest);
    }

    [Fact]
    public async Task CapturesSourceWhileStudioKeepsWritableHandleOpen()
    {
        var request = Request();
        var expected = GenerationPipeline.HashFile(request.SourceAcdPath);
        using (var writer = new FileStream(request.SourceAcdPath, FileMode.Open,
            FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
        {
            var result = await Run(request, new Exporter((copy, output, settled) =>
            {
                Assert.Equal("original source", File.ReadAllText(copy));
                File.Copy(Fixture("sample_structured_text.L5X"), output);
                settled();
                return Task.CompletedTask;
            }));
            Assert.True(result.Success, result.FailureCode);
            Assert.Equal(expected.Sha256, result.Manifest!.Source.Sha256);
            Assert.Equal(expected.SizeBytes, result.Manifest.Source.SizeBytes);
            Assert.False(File.Exists(Path.Combine(request.WorkDirectory, "input.ACD")));
        }
        Assert.Equal("original source", File.ReadAllText(request.SourceAcdPath));
    }

    [Fact]
    public async Task RefusesExclusiveSourceLockWithoutCallingSdk()
    {
        var request = Request();
        var called = false;
        using var exclusive = new FileStream(request.SourceAcdPath, FileMode.Open,
            FileAccess.ReadWrite, FileShare.None);
        var result = await Run(request, new Exporter((_, _, _) =>
        {
            called = true;
            throw new InvalidOperationException("An exclusively locked source reached the SDK.");
        }));
        Assert.False(result.Success);
        Assert.Equal("copyFailed", result.FailureCode);
        Assert.False(called);
        Assert.True(result.SdkCleanupConfirmed);
        Assert.Null(result.Manifest);
        Assert.False(File.Exists(Path.Combine(request.WorkDirectory, "input.ACD")));
    }

    [Fact]
    public async Task RefusesSourceReplacedByLinkAfterRequestValidation()
    {
        if (OperatingSystem.IsWindows()) return;
        var request = Request();
        var outside = Path.Combine(root, "Outside.ACD");
        File.WriteAllText(outside, "outside source");
        var called = false;
        var result = await new GenerationPipeline(new Exporter((_, _, _) =>
        {
            called = true;
            throw new InvalidOperationException("An unsafe source reached the SDK.");
        }), SigningTests.Signer()).RunAsync(request, Operations, State, progress =>
        {
            if (progress.Stage != "copy") return;
            File.Delete(request.SourceAcdPath);
            File.CreateSymbolicLink(request.SourceAcdPath, outside);
        });
        Assert.Equal("unsafePath", result.FailureCode);
        Assert.False(called);
        Assert.Null(result.Manifest);
        Assert.False(File.Exists(Path.Combine(request.WorkDirectory, "input.ACD")));
        Assert.Equal("outside source", File.ReadAllText(outside));
    }

    [Fact]
    public async Task RetriesCaptureWhenSameSizeSaveOverlapsCopy()
    {
        var request = Request();
        var captured = 0;
        var modified = File.GetLastWriteTimeUtc(request.SourceAcdPath);
        var result = await new GenerationPipeline(ExporterExpectingSource("modified source"),
            SigningTests.Signer(), attempt =>
            {
                captured++;
                if (attempt != 1) return;
                File.WriteAllText(request.SourceAcdPath, "modified source");
                File.SetLastWriteTimeUtc(request.SourceAcdPath, modified);
            }).RunAsync(request, Operations, State, _ => { });
        Assert.True(result.Success, result.FailureCode);
        Assert.Equal(2, captured);
        Assert.Equal(GenerationPipeline.HashFile(request.SourceAcdPath).Sha256, result.Manifest!.Source.Sha256);
        Assert.Equal("modified source", File.ReadAllText(request.SourceAcdPath));
    }

    [Fact]
    public async Task RetriesCaptureWhenSourceIsReplacedDuringCopy()
    {
        var request = Request();
        var captured = 0;
        var replacement = Path.Combine(root, "replacement.ACD");
        File.WriteAllText(replacement, "replacement source");
        var result = await new GenerationPipeline(ExporterExpectingSource("replacement source"),
            SigningTests.Signer(), attempt =>
            {
                captured++;
                if (attempt != 1) return;
                // Windows can rename an open shared-delete file but refuses
                // replacing that open destination through File.Move overwrite.
                File.Move(request.SourceAcdPath, request.SourceAcdPath + ".old");
                File.Move(replacement, request.SourceAcdPath);
            }).RunAsync(request, Operations, State, _ => { });
        Assert.True(result.Success, result.FailureCode);
        Assert.Equal(2, captured);
        Assert.Equal(GenerationPipeline.HashFile(request.SourceAcdPath).Sha256, result.Manifest!.Source.Sha256);
    }

    [Fact]
    public async Task WindowsRetriesSameByteReplacementWithMatchingTimestamps()
    {
        if (!OperatingSystem.IsWindows()) return;
        var request = Request();
        var captured = 0;
        var replacement = Path.Combine(root, "replacement.ACD");
        File.WriteAllText(replacement, "original source");
        File.SetCreationTimeUtc(replacement, File.GetCreationTimeUtc(request.SourceAcdPath));
        File.SetLastWriteTimeUtc(replacement, File.GetLastWriteTimeUtc(request.SourceAcdPath));
        var result = await new GenerationPipeline(ExporterExpectingSource("original source"),
            SigningTests.Signer(), attempt =>
            {
                captured++;
                if (attempt != 1) return;
                File.Move(request.SourceAcdPath, request.SourceAcdPath + ".old");
                File.Move(replacement, request.SourceAcdPath);
            }).RunAsync(request, Operations, State, _ => { });
        Assert.True(result.Success, result.FailureCode);
        Assert.Equal(2, captured);
    }

    [Fact]
    public async Task RefusesRepeatedChangesAfterBoundedCaptureAttempts()
    {
        var request = Request();
        var captured = 0;
        var called = false;
        var result = await new GenerationPipeline(new Exporter((_, _, _) =>
        {
            called = true;
            throw new InvalidOperationException("Unstable input reached the SDK.");
        }), SigningTests.Signer(), attempt =>
        {
            captured++;
            File.WriteAllText(request.SourceAcdPath, $"source save {attempt}");
        }).RunAsync(request, Operations, State, _ => { });
        Assert.False(result.Success);
        Assert.Equal("sourceChanged", result.FailureCode);
        Assert.Equal(3, captured);
        Assert.False(called);
        Assert.True(result.SdkCleanupConfirmed);
        Assert.Null(result.Manifest);
        Assert.False(File.Exists(Path.Combine(request.WorkDirectory, "input.ACD")));
        Assert.False(Directory.Exists(Path.Combine(request.WorkDirectory, "output")));
    }

    [Fact]
    public async Task RefusesLinkReplacementDuringCapture()
    {
        if (OperatingSystem.IsWindows()) return;
        var request = Request();
        var outside = Path.Combine(root, "Outside.ACD");
        File.WriteAllText(outside, "outside source");
        var called = false;
        var result = await new GenerationPipeline(new Exporter((_, _, _) =>
        {
            called = true;
            throw new InvalidOperationException("A linked source reached the SDK.");
        }), SigningTests.Signer(), _ =>
        {
            File.Delete(request.SourceAcdPath);
            File.CreateSymbolicLink(request.SourceAcdPath, outside);
        }).RunAsync(request, Operations, State, _ => { });
        Assert.Equal("unsafePath", result.FailureCode);
        Assert.False(called);
        Assert.Null(result.Manifest);
        Assert.False(File.Exists(Path.Combine(request.WorkDirectory, "input.ACD")));
        Assert.Equal("outside source", File.ReadAllText(outside));
    }

    [Theory]
    [InlineData("original source with appended data")]
    [InlineData("short")]
    public async Task RetriesCaptureAfterObservedGrowthOrTruncation(string changedSource)
    {
        var request = Request();
        var captured = 0;
        var result = await new GenerationPipeline(ExporterExpectingSource(changedSource),
            SigningTests.Signer(), attempt =>
            {
                captured++;
                if (attempt == 1) File.WriteAllText(request.SourceAcdPath, changedSource);
            }).RunAsync(request, Operations, State, _ => { });
        Assert.True(result.Success, result.FailureCode);
        Assert.Equal(2, captured);
        Assert.Equal(changedSource, File.ReadAllText(request.SourceAcdPath));
        Assert.Equal(changedSource.Length, result.Manifest!.Source.SizeBytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefusesRepeatedGrowthOrTruncationAfterThreeAttempts(bool grow)
    {
        var request = Request();
        var captured = 0;
        var called = false;
        var result = await new GenerationPipeline(new Exporter((_, _, _) =>
        {
            called = true;
            throw new InvalidOperationException("A growing or truncated source reached the SDK.");
        }), SigningTests.Signer(), attempt =>
        {
            captured++;
            if (grow) File.AppendAllText(request.SourceAcdPath, "appended");
            else File.WriteAllText(request.SourceAcdPath, new string('s', 15 - attempt));
        }).RunAsync(request, Operations, State, _ => { });
        Assert.False(result.Success);
        Assert.Equal("sourceChanged", result.FailureCode);
        Assert.Equal(3, captured);
        Assert.False(called);
        Assert.True(result.SdkCleanupConfirmed);
        Assert.Null(result.Manifest);
        Assert.False(File.Exists(Path.Combine(request.WorkDirectory, "input.ACD")));
    }

    [Fact]
    public async Task GuardRefusesCompetingRequestBeforeCopy()
    {
        var first = Request();
        var second = Request("Second.ACD");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var exporter = new Exporter(async (_, output, settled) =>
        {
            entered.SetResult();
            await release.Task;
            File.Copy(Fixture("sample_structured_text.L5X"), output);
            settled();
        });
        var pending = new GenerationPipeline(exporter, SigningTests.Signer()).RunAsync(first, Operations, State, _ => { });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            var refused = await new GenerationPipeline(new Exporter((_, _, _) => throw new Exception("must not run")), SigningTests.Signer())
                .RunAsync(second, Operations, State, _ => { });
            Assert.Equal("busy", refused.FailureCode);
            Assert.Empty(Directory.GetFileSystemEntries(second.WorkDirectory));
        }
        finally { release.SetResult(); }
        Assert.True((await pending).Success);
    }

    [Fact]
    public async Task FailedOpenAllowsFreshRequestAfterHelperReleasesLock()
    {
        var request = Request();
        var failed = await Run(request, new Exporter((_, _, _) => throw new IOException("vendor failure")));
        Assert.Equal("exportFailed", failed.FailureCode);
        Assert.False(failed.SdkCleanupConfirmed);
        Assert.True(File.Exists(Path.Combine(request.WorkDirectory, "input.ACD")));
        var next = Request("Second.ACD");
        var retry = await Run(next, FixtureExporter("sample_structured_text.L5X"));
        Assert.True(retry.Success, retry.FailureCode);
    }

    [Fact]
    public async Task SettledSdkFailureCleansTemporaryFiles()
    {
        var request = Request();
        var result = await Run(request, new Exporter((_, _, settled) =>
        {
            settled();
            throw new IOException("save failed after deterministic disposal");
        }));
        Assert.Equal("exportFailed", result.FailureCode);
        Assert.True(result.SdkCleanupConfirmed);
        Assert.False(File.Exists(Path.Combine(request.WorkDirectory, "input.ACD")));
    }

    [Theory]
    [InlineData("raC_Opr_HTTP_Client_no_deps.L5X", false)]
    [InlineData("raC_Opr_HTTP_Client_deps.L5X", true)]
    public async Task PreservesVendorProtectedDependencyChecks(string fixture, bool expected)
    {
        var request = Request();
        var result = await Run(request, FixtureExporter(fixture));
        Assert.Equal(expected, result.Success);
        if (!expected) Assert.Equal("explodeFailed", result.FailureCode);
        Assert.True(result.SdkCleanupConfirmed);
        // No publication, Git actions or sibling output can occur in this helper.
        Assert.False(Directory.Exists(Path.ChangeExtension(request.SourceAcdPath, ".preview")));
    }

    [Fact]
    public async Task RejectsStaleArtifactsWithoutDeletingThem()
    {
        var request = Request();
        var stale = Path.Combine(request.WorkDirectory, "input.ACD");
        File.WriteAllText(stale, "do not touch");
        var result = await Run(request, FixtureExporter("sample_structured_text.L5X"));
        Assert.Equal("invalidWorkDirectory", result.FailureCode);
        Assert.Equal("do not touch", File.ReadAllText(stale));
    }

    [Fact]
    public async Task RejectsSymlinkedSourceAndWorkPaths()
    {
        // Windows junction behavior also needs the actual VM integration check.
        if (OperatingSystem.IsWindows()) return;
        var request = Request();
        var linked = Path.Combine(root, "Linked.ACD");
        File.CreateSymbolicLink(linked, request.SourceAcdPath);
        var result = await Run(request with { SourceAcdPath = linked }, FixtureExporter("sample_structured_text.L5X"));
        Assert.Equal("unsafePath", result.FailureCode);
        var alias = Path.Combine(root, "alias");
        Directory.CreateSymbolicLink(alias, Operations);
        result = await Run(request with { WorkDirectory = Path.Combine(alias, request.OperationId) },
            FixtureExporter("sample_structured_text.L5X"));
        Assert.Equal("unsafePath", result.FailureCode);
    }

    [Fact]
    public async Task RejectsMismatchedVersionWithoutCallingSdk()
    {
        var request = Request() with { ProtocolVersion = Protocol.Version + 1 };
        var result = await Run(request, new Exporter((_, _, _) => throw new Exception("must not run")));
        Assert.Equal("invalidRequest", result.FailureCode);
        Assert.Empty(Directory.GetFileSystemEntries(request.WorkDirectory));
    }

    [Fact]
    public void WritesCompleteJsonThroughRename()
    {
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "result.json");
        var result = new GenerateResult(Protocol.Version, Guid.NewGuid().ToString("D"), false, FailureCode: "busy");
        Protocol.WriteAtomic(path, result);
        Assert.Equal(result, JsonSerializer.Deserialize<GenerateResult>(File.ReadAllText(path), Protocol.Json));
        Assert.False(File.Exists(path + ".tmp"));
    }

    private Task<GenerateResult> Run(GenerateRequest request, ILogixExporter exporter) =>
        new GenerationPipeline(exporter, SigningTests.Signer()).RunAsync(request, Operations, State, _ => { });

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);
    private static Exporter FixtureExporter(string name) => new((_, output, settled) =>
    {
        File.Copy(Fixture(name), output);
        settled();
        return Task.CompletedTask;
    });

    private static Exporter ExporterExpectingSource(string expected) => new((copy, output, settled) =>
    {
        Assert.Equal(expected, File.ReadAllText(copy));
        File.Copy(Fixture("sample_structured_text.L5X"), output);
        settled();
        return Task.CompletedTask;
    });

    private sealed class Exporter(Func<string, string, Action, Task> action) : ILogixExporter
    {
        public Task ExportAsync(string copiedAcd, string exportedL5x, Action settled) => action(copiedAcd, exportedL5x, settled);
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }
}
