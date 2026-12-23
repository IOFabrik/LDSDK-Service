using System.Runtime.InteropServices;
using System.Text.Json;
using LDSDK.Core;
using LDSDK.Helper;

// Stdout is JSON progress only. SDK output and exceptions belong to private diagnostics.
using var progress = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
try
{
    if (args.Length != 2 || args[0] != "--request")
        throw new GenerationFailure("invalidRequest", "Use --request followed by an absolute JSON request path.");
    var requestPath = GenerationPaths.RequirePhysicalPath(args[1]);
    if (new FileInfo(requestPath).Length > 65536)
        throw new GenerationFailure("invalidRequest", "Request exceeds the protocol size limit.");
    var request = JsonSerializer.Deserialize<GenerateRequest>(File.ReadAllText(requestPath), Protocol.Json)
        ?? throw new GenerationFailure("invalidRequest", "Request is empty.");
    var state = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IOFabrik", "LDSDK");
    var operations = Path.Combine(state, "operations");
    // Validate the work path before writing any diagnostics or result to it.
    GenerationPaths.ValidateEnvelope(request, operations);
    using var diagnostics = new StreamWriter(new FileStream(Path.Combine(request.WorkDirectory, "diagnostics.log"),
        FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
    Console.SetOut(diagnostics);
    Console.SetError(diagnostics);
    GenerateResult result;
    if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
        result = new(Protocol.Version, request.OperationId, false, FailureCode: "platformUnavailable");
    else
        result = await new GenerationPipeline(new LogixConverter(), LoadSigner()).RunAsync(request, operations, state,
            update => progress.WriteLine(JsonSerializer.Serialize(update, Protocol.Json)));
    Protocol.WriteAtomic(Path.Combine(request.WorkDirectory, "result.json"), result);
    return result.Success ? 0 : 1;
}
catch (Exception error)
{
    // No trusted operation path exists for malformed requests. Emit a stable
    // rejection on stderr and no success-shaped artifact.
    using var errors = new StreamWriter(Console.OpenStandardError()) { AutoFlush = true };
    errors.WriteLine(error is GenerationFailure failure ? failure.Code : "invalidRequest");
    return 2;
}

static ManifestSigner LoadSigner()
{
    using var resource = typeof(LogixConverter).Assembly.GetManifestResourceStream("LDSDK.SigningSeed")
        ?? throw new GenerationFailure("signingUnavailable", "The helper signing credential is missing.");
    var seed = new byte[32];
    resource.ReadExactly(seed);
    if (resource.ReadByte() != -1)
        throw new GenerationFailure("signingUnavailable", "The helper signing credential is invalid.");
    try { return new ManifestSigner(seed); }
    finally { System.Security.Cryptography.CryptographicOperations.ZeroMemory(seed); }
}
