namespace LDSDK.Core;

// A Windows share-denying file handle coordinates all helper processes for this
// user, across app instances, repositories and interactive sessions.
public sealed class UserOperationGuard : IDisposable
{
    private readonly FileStream handle;
    public string InterruptedPath { get; }

    private UserOperationGuard(FileStream handle, string interruptedPath)
    {
        this.handle = handle;
        InterruptedPath = interruptedPath;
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
        var guard = new UserOperationGuard(handle, Path.Combine(stateDirectory, "sdk-interrupted.json"));
        if (File.Exists(guard.InterruptedPath))
        {
            guard.Dispose();
            throw new GenerationFailure("sdkCleanupRequired", "SDK cleanup has not been established after interruption.");
        }
        return guard;
    }

    public void MarkSdkStarted(string operationId) => Protocol.WriteAtomic(InterruptedPath,
        new { operationId, startedAtUtc = DateTimeOffset.UtcNow });

    public void MarkSdkSettled() => File.Delete(InterruptedPath);
    public void Dispose() => handle.Dispose();
}
