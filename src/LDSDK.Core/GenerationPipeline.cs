using L5xploderLib;
using L5xploderLib.Services;
using System.Security.Cryptography;
using System.Text;

namespace LDSDK.Core;

public interface ILogixConverter
{
    // Opens one project and saves it in the format of the destination name.
    // Call settled only after the SDK project was deterministically disposed.
    Task ConvertAsync(string source, string destination, Action settled);
}

public sealed class GenerationPipeline(ILogixConverter converter)
{
    private readonly Action<int>? copiedForTest;

    internal GenerationPipeline(ILogixConverter converter, Action<int> copiedForTest)
        : this(converter) => this.copiedForTest = copiedForTest;

    public async Task<GenerateResult> RunAsync(GenerateRequest request, string operationsRoot,
        string stateDirectory, Action<GenerateProgress> report)
    {
        var stage = "validate";
        var cleanupConfirmed = true;
        var rebuild = request.Operation == "rebuild";
        var acd = Path.Combine(request.WorkDirectory, rebuild ? "rebuilt.ACD" : "input.ACD");
        var reconstructed = Path.Combine(request.WorkDirectory, "rebuilt.L5X");
        var exported = Path.Combine(request.WorkDirectory, "export.L5X");
        var output = Path.Combine(request.WorkDirectory, "output");
        var ownsArtifacts = false;
        var succeeded = false;
        IReadOnlyList<string>? differences = null, notChecked = null;

        void Begin(string next)
        {
            stage = next;
            report(new(Protocol.Version, request.OperationId, stage));
        }
        async Task Convert(string source, string destination)
        {
            cleanupConfirmed = false;
            await converter.ConvertAsync(source, destination, () => cleanupConfirmed = true);
            if (!cleanupConfirmed || !File.Exists(destination) || new FileInfo(destination).Length == 0)
                throw new GenerationFailure(stage == "build" ? "invalidBuild" : "invalidExport",
                    "The SDK did not produce a complete project.");
        }

        try
        {
            GenerationPaths.ValidateRequest(request, operationsRoot);
            using var guard = UserOperationGuard.Acquire(stateDirectory);
            ownsArtifacts = true;

            FileDigest source;
            SortedDictionary<string, FileDigest>? input = null;
            if (rebuild)
            {
                Begin("reconstruct");
                input = Reconstruct(request.SourcePath, reconstructed);
                Begin("build");
                await Convert(reconstructed, acd);
                source = HashFile(acd);
            }
            else
            {
                Begin("copy");
                // Studio can retain a writable handle between saves. Capture with
                // shared reads and retry observed changes; export only private bytes.
                source = SourceCapture.Copy(request.SourcePath, acd, copiedForTest);
            }

            Begin("export");
            await Convert(acd, exported);
            if (HashFile(acd) != source)
                throw new GenerationFailure("sourceChanged", "The private source changed during export.");

            Begin("explode");
            using (var export = File.OpenRead(exported))
            {
                var persistence = PersistenceServiceFactory.Create(
                    L5xSerializationOptions.DefaultOptions, output);
                L5xExploder.Explode(export, L5xDefaultConfig.DefaultConfig, persistence);
            }
            RequireCompleteOutput(output);

            var content = ProjectComparison.Inventory(output);
            if (input != null)
            {
                (differences, notChecked) = ProjectComparison.Compare(request.SourcePath, input, output, content);
                if (!input.SequenceEqual(ProjectComparison.Inventory(request.SourcePath)))
                    throw new GenerationFailure("sourceChanged", "The project files changed during the build.");
                if (differences.Count != 0)
                    throw new GenerationFailure("contentDiffers", "The new ACD does not match the project files.");
            }

            File.WriteAllText(Path.Combine(output, ".gitattributes"), PreviewManifest.Attributes, new UTF8Encoding(false));
            var files = Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories)
                .Select(file => (File: file, Path: Path.GetRelativePath(output, file).Replace('\\', '/')))
                .Select(file => (file.Path, Digest: content.GetValueOrDefault(file.Path) ?? HashFile(file.File)))
                // UTF-8 byte order matches the Go verifier, including non-BMP names.
                .OrderBy(file => System.Convert.ToHexString(Encoding.UTF8.GetBytes(file.Path)), StringComparer.Ordinal)
                .Select(file => new GeneratedFile(file.Path, file.Digest.Sha256, file.Digest.SizeBytes)).ToArray();
            var manifest = PreviewManifest.Create(source, files);
            succeeded = true;
            return new(Protocol.Version, request.OperationId, true, output, Manifest: manifest, Unchecked: notChecked);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            var code = error is GenerationFailure failure ? failure.Code
                : MissingVersion(error) ? "versionUnavailable" : stage + "Failed";
            return new(Protocol.Version, request.OperationId, false, FailureCode: code,
                DiagnosticReference: "diagnostics.log", SdkCleanupConfirmed: cleanupConfirmed,
                Differences: code == "contentDiffers" ? differences : null);
        }
        finally
        {
            // Preserve the failed operation’s private files for diagnostics. A retry
            // always uses its own directory and takes the live helper lock.
            if (ownsArtifacts && cleanupConfirmed)
            {
                if (!rebuild || !succeeded) TryDelete(acd);
                TryDelete(reconstructed);
                TryDelete(exported);
            }
        }
    }

    // Everything wrong with the project files must fail here, before the SDK runs.
    private static SortedDictionary<string, FileDigest> Reconstruct(string input, string l5x)
    {
        try
        {
            RequireCompleteOutput(input);
            var inventory = ProjectComparison.Inventory(input);
            L5xImploder.Implode(l5x, L5xDefaultConfig.DefaultConfig,
                PersistenceServiceFactory.Create(L5xSerializationOptions.DefaultOptions, input));
            return inventory;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            throw new GenerationFailure("invalidInput", "The project files are incomplete or cannot be read.");
        }
    }

    // The SDK reports this only as text.
    private static bool MissingVersion(Exception error) =>
        error.Message.Contains("Required Logix Designer version", StringComparison.Ordinal);

    public static FileDigest HashFile(string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var size = input.Length;
        return new(Convert.ToHexStringLower(SHA256.HashData(input)), size);
    }

    public static void RequireCompleteOutput(string output)
    {
        var options = L5xSerializationOptions.LoadFromExplodedDir(output);
        if (options?.SchemaVersion != ExplodedSchemaVersion.Current.Value
            || options.Format != L5xSerializationOptions.DefaultOptions.Format
            || options.PrettyXmlAttributes || !options.OmitExportDate || options.UnsafeSkipDependencyCheck
            || !File.Exists(Path.Combine(output, "RSLogix5000Content", "RSLogix5000Content.xml")))
            throw new GenerationFailure("invalidOutput", "The generated project is incomplete or incompatible.");
        GenerationPaths.RequirePhysicalPath(output);
        // A folder is listed before its contents, so no link is followed here.
        foreach (var entry in new DirectoryInfo(output).EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
            GenerationPaths.RequireNoLink(entry.Attributes);
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Temporary cleanup failed: {error}");
        }
    }
}
