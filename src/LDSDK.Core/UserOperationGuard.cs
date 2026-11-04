namespace LDSDK.Core;

// A Windows share-denying file handle coordinates all helper processes for this
// user, across app instances, repositories and interactive sessions.
public sealed class UserOperationGuard : IDisposable
{
    private readonly FileStream handle;

    private UserOperationGuard(FileStream handle)
    {
        this.handle = handle;
    }

    public static UserOperationGuard Acquire(string stateDirectory)
    {
        Directory.CreateDirectory(stateDirectory);
        GenerationPaths.RequirePhysicalPath(stateDirectory);
        var lockPath = Path.Combine(stateDirectory, "sdk.lock");
        if (File.Exists(lockPath)) GenerationPaths.RequirePhysicalPath(lockPath);
        FileStream handle;
        try
        {
            handle = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            throw new GenerationFailure("busy", "Another preview operation is active.");
        }
        var legacyMarker = Path.Combine(stateDirectory, "sdk-interrupted.json");
        // Holding the share-denying handle proves the previous helper has
        // exited. Its private diagnostics may remain, but cannot veto a retry.
        TryRetireLegacyMarker(legacyMarker);
        TryRetireLegacyMarker(legacyMarker + ".tmp");
        return new UserOperationGuard(handle);
    }

    private static void TryRetireLegacyMarker(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Only older helpers consult these files. Keep going with the live lock.
            Console.Error.WriteLine($"Could not retire a legacy SDK record: {error.Message}");
        }
    }

    public void Dispose() => handle.Dispose();
}
