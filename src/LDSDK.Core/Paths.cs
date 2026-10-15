namespace LDSDK.Core;

public static class GenerationPaths
{
    public static bool IsEligibleName(string name)
    {
        var extension = Path.GetExtension(name);
        var stem = Path.GetFileNameWithoutExtension(name);
        return string.Equals(extension, ".acd", StringComparison.OrdinalIgnoreCase)
            && stem.Length > 0 && !stem.Contains('.')
            && name == Path.GetFileName(name)
            && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    // Reject links at every existing level, including Windows junctions. The app
    // separately validates repository identity/containment before launching us.
    public static string RequirePhysicalPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            throw new GenerationFailure("invalidRequest", "An absolute path is required.");
        var full = Path.GetFullPath(path);
        for (var part = full; !string.IsNullOrEmpty(part); part = Path.GetDirectoryName(part))
        {
            if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                throw new GenerationFailure("unsafePath", "Links and junctions are not supported.");
        }
        return full;
    }

    public static void ValidateRequest(GenerateRequest request, string operationsRoot)
    {
        ValidateEnvelope(request, operationsRoot);

        var source = RequirePhysicalPath(request.SourceAcdPath);
        if (!IsEligibleName(Path.GetFileName(source)) || !File.Exists(source)
            || (File.GetAttributes(source) & FileAttributes.Directory) != 0)
            throw new GenerationFailure("invalidSource", "Select an eligible ACD file.");

        // Refuse reused operation storage rather than accepting stale artifacts.
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "request.json", "diagnostics.log" };
        if (Directory.EnumerateFileSystemEntries(request.WorkDirectory).Any(p => !allowed.Contains(Path.GetFileName(p))))
            throw new GenerationFailure("invalidWorkDirectory", "Use a fresh operation directory.");
    }

    public static void ValidateEnvelope(GenerateRequest request, string operationsRoot)
    {
        if (request.ProtocolVersion != Protocol.Version || request.Operation != "exportExplode"
            || !Guid.TryParseExact(request.OperationId, "D", out _))
            throw new GenerationFailure("invalidRequest", "Unsupported request or operation identifier.");

        var expected = Path.GetFullPath(Path.Combine(operationsRoot, request.OperationId));
        var actual = RequirePhysicalPath(request.WorkDirectory);
        if (!string.Equals(expected, actual, OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
            || !Directory.Exists(actual))
            throw new GenerationFailure("invalidWorkDirectory", "The work directory must belong to this operation.");

    }
}
