using System.Text.Json;
using System.Text.Json.Serialization;

namespace LDSDK.Core;

public static class Protocol
{
    public const int Version = 2;
    public const string HelperVersion = "0.2.0";
    public const string VendorRevision = "923a9675a53637515c8a5088ff7eed41a9b3eb82";
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static void WriteAtomic<T>(string path, T value)
    {
        var temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, value, Json);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temporary, path, overwrite: true);
    }
}

public sealed record GenerateRequest(
    int ProtocolVersion,
    string OperationId,
    string Operation,
    string SourceAcdPath,
    string WorkDirectory);

public sealed record GenerateResult(
    int ProtocolVersion,
    string OperationId,
    bool Success,
    string? OutputRoot = null,
    int? FormatVersion = null,
    string HelperVersion = Protocol.HelperVersion,
    string VendorRevision = Protocol.VendorRevision,
    string? FailureCode = null,
    string? DiagnosticReference = null,
    bool SdkCleanupConfirmed = true,
    FileDigest? Source = null,
    IReadOnlyList<GeneratedFile>? Files = null);

public sealed record FileDigest(string Sha256, long SizeBytes);
public sealed record GeneratedFile(string Path, string Sha256, long SizeBytes);

public sealed record GenerateProgress(int ProtocolVersion, string OperationId, string Stage);

public sealed class GenerationFailure(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
