using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace LDSDK.Core;

internal static class SourceCapture
{
    private const int Attempts = 3;
    private const FileShare Sharing = FileShare.ReadWrite | FileShare.Delete;

    // Matching complete reads detect observed saves, but cannot establish that
    // Studio has completed a save. A writer can pause between its own writes.
    internal static FileDigest Copy(string sourcePath, string snapshotPath, Action<int>? copiedForTest = null)
    {
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            var accepted = false;
            try
            {
                GenerationPaths.RequirePhysicalPath(sourcePath);
                using var input = OpenSource(sourcePath);
                var identity = Identity(input);
                GenerationPaths.RequirePhysicalPath(sourcePath);
                var length = input.Length;
                var before = ReadPass(input, length);
                input.Position = 0;
                using (var snapshot = new FileStream(snapshotPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    ReadPass(input, length, snapshot);
                copiedForTest?.Invoke(attempt);
                var captured = GenerationPipeline.HashFile(snapshotPath);

                GenerationPaths.RequirePhysicalPath(sourcePath);
                using var current = OpenSource(sourcePath);
                var after = ReadPass(current, length);
                GenerationPaths.RequirePhysicalPath(sourcePath);
                using var named = OpenSource(sourcePath);
                GenerationPaths.RequirePhysicalPath(sourcePath);
                if (before == captured && captured == after && named.Length == captured.SizeBytes
                    && identity == Identity(current) && identity == Identity(named))
                {
                    accepted = true;
                    return captured;
                }
            }
            catch (GenerationFailure failure) when (failure.Code == "sourceChanged")
            {
                // A pass ended early, grew, or changed length. Discard it and
                // resample the length only when starting the next attempt.
            }
            catch (IOException) when (attempt < Attempts)
            {
                // A save may briefly replace the name or deny access. Retry in
                // the same bounded capture window, never while SDK work runs.
            }
            finally
            {
                if (!accepted) File.Delete(snapshotPath);
            }
            if (attempt < Attempts) Thread.Sleep(75);
        }
        throw ChangedSource();
    }

    private static FileStream OpenSource(string path) => new(path, FileMode.Open, FileAccess.Read, Sharing);

    internal static FileDigest ReadPass(Stream stream, long expectedLength, Stream? destination = null)
    {
        if (expectedLength < 0 || stream.Length != expectedLength) throw ChangedSource();
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        var remaining = expectedLength;
        while (remaining > 0)
        {
            var read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
            if (read == 0) throw ChangedSource();
            destination?.Write(buffer, 0, read);
            digest.AppendData(buffer, 0, read);
            remaining -= read;
        }
        if (stream.ReadByte() != -1 || stream.Length != expectedLength) throw ChangedSource();
        return new(Convert.ToHexStringLower(digest.GetHashAndReset()), expectedLength);
    }

    private static GenerationFailure ChangedSource() =>
        new("sourceChanged", "The source changed during capture. Wait for saving to finish and retry.");

    private static FileIdentity? Identity(FileStream stream)
    {
        // The production helper runs only on Windows. SDK-free tests also run
        // elsewhere, where content comparisons still detect changed bytes.
        if (!OperatingSystem.IsWindows()) return null;
        if (!GetFileInformationByHandle(stream.SafeFileHandle, out var information))
            throw new IOException("Source identity could not be read.", new Win32Exception(Marshal.GetLastWin32Error()));
        return new(information.VolumeSerialNumber, information.FileIndexHigh, information.FileIndexLow);
    }

    private readonly record struct FileIdentity(uint Volume, uint IndexHigh, uint IndexLow);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInformation
    {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInformation information);
}
