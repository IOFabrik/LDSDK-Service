using L5xploderLib;
using L5xploderLib.Services;
using System.Security.Cryptography;
using System.Text;

namespace LDSDK.Core;

public interface ILogixExporter
{
    // Call settled only after the SDK project was deterministically disposed.
    Task ExportAsync(string copiedAcd, string exportedL5x, Action settled);
}

public sealed class GenerationPipeline(ILogixExporter exporter, ManifestSigner signer)
{
    private readonly Action<int>? copiedForTest;

    internal GenerationPipeline(ILogixExporter exporter, ManifestSigner signer, Action<int> copiedForTest)
        : this(exporter, signer) => this.copiedForTest = copiedForTest;

    public async Task<GenerateResult> RunAsync(GenerateRequest request, string operationsRoot,
        string stateDirectory, Action<GenerateProgress> report)
    {
        var stage = "validate";
        var cleanupConfirmed = true;
        var copied = Path.Combine(request.WorkDirectory, "input.ACD");
        var exported = Path.Combine(request.WorkDirectory, "export.L5X");
        var output = Path.Combine(request.WorkDirectory, "output");
        var ownsArtifacts = false;
        try
        {
            GenerationPaths.ValidateRequest(request, operationsRoot);
            using var guard = UserOperationGuard.Acquire(stateDirectory);
            ownsArtifacts = true;

            stage = "copy";
            report(new(Protocol.Version, request.OperationId, stage));
            // Deny concurrent writes/replacement only while capturing the source.
            // Studio may save again during the long export; provenance identifies
            // this private copy, never the later live file.
            using (var input = new FileStream(request.SourceAcdPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var snapshot = new FileStream(copied, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                input.CopyTo(snapshot);
            copiedForTest?.Invoke(1);
            var source = HashFile(copied);

            stage = "export";
            report(new(Protocol.Version, request.OperationId, stage));
            cleanupConfirmed = false;
            await exporter.ExportAsync(copied, exported, () => cleanupConfirmed = true);
            if (!cleanupConfirmed || !File.Exists(exported) || new FileInfo(exported).Length == 0)
                throw new GenerationFailure("invalidExport", "The SDK did not produce a complete export.");
            if (HashFile(copied) != source)
                throw new GenerationFailure("sourceChanged", "The private source changed during export.");

            stage = "explode";
            report(new(Protocol.Version, request.OperationId, stage));
            using (var input = File.OpenRead(exported))
            {
                var persistence = PersistenceServiceFactory.Create(
                    L5xSerializationOptions.DefaultOptions, output);
                L5xExploder.Explode(input, L5xDefaultConfig.DefaultConfig, persistence);
            }

            RequireCompleteOutput(output);
            File.WriteAllText(Path.Combine(output, ".gitattributes"), ManifestSigner.Attributes, new UTF8Encoding(false));
            var files = Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories)
                .Select(file => (Path: Path.GetRelativePath(output, file).Replace('\\', '/'), Digest: HashFile(file)))
                // UTF-8 byte order matches the Go verifier, including non-BMP names.
                .OrderBy(file => Convert.ToHexString(Encoding.UTF8.GetBytes(file.Path)), StringComparer.Ordinal)
                .Select(file => new GeneratedFile(file.Path, file.Digest.Sha256, file.Digest.SizeBytes)).ToArray();
            return new(Protocol.Version, request.OperationId, true, output, Manifest: signer.Sign(source, files));
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            var code = error is GenerationFailure failure ? failure.Code : stage + "Failed";
            return new(Protocol.Version, request.OperationId, false, FailureCode: code,
                DiagnosticReference: "diagnostics.log", SdkCleanupConfirmed: cleanupConfirmed);
        }
        finally
        {
            // Preserve the failed operation’s private files for diagnostics. A retry
            // always uses its own directory and takes the live helper lock.
            if (ownsArtifacts && cleanupConfirmed)
            {
                TryDelete(copied);
                TryDelete(exported);
            }
        }
    }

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
        foreach (var path in Directory.EnumerateFileSystemEntries(output, "*", SearchOption.AllDirectories))
            GenerationPaths.RequirePhysicalPath(path);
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
