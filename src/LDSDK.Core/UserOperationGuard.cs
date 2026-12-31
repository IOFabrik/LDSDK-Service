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
        try
        {
            return new UserOperationGuard(new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        }
        catch (IOException error) when (IsHeld(error))
        {
            throw new GenerationFailure("busy", "Another preview operation is active.");
        }
    }

    // Windows reports a sharing or lock violation. The tests also run on Linux
    // and macOS, which report EWOULDBLOCK. A full disk is not a held lock.
    internal static bool IsHeld(IOException error) => OperatingSystem.IsWindows()
        ? error.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021)
        : error.HResult is 11 or 35;

    public void Dispose() => handle.Dispose();
}
