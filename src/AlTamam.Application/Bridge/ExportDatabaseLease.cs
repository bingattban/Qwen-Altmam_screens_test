using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AlTamam.Application.Bridge;

/// <summary>
/// Cooperative native export exclusion on the actual Windows database file.
/// A successful lease is not approval to reconcile any pending export.
/// The handle, not a thread-owned mutex or a path string, owns the lock.
/// </summary>
public sealed class ExportDatabaseLease : IDisposable
{
    // 1 PiB: beyond SQLite's maximum addressable database size (2^32-2
    // pages of at most 65536 bytes), and outside its VFS lock byte range.
    // Windows supports byte-range locking beyond EOF without extending a file.
    private const long LeaseOffset = 1L << 50;
    private const uint FileReadOnlyVolume = 0x00080000;
    private const int WriteProtectHResult = unchecked((int)0x80070013);

    [DllImport("kernel32.dll", EntryPoint = "GetVolumeInformationByHandleW", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeInformationByHandle(
        SafeFileHandle file, IntPtr volumeName, uint volumeNameSize,
        IntPtr serialNumber, IntPtr maximumComponentLength, out uint fileSystemFlags,
        IntPtr fileSystemName, uint fileSystemNameSize);

    private static void RequireWritableVolume(SafeFileHandle file)
    {
        // Query the actual opened file's volume. A write-capable open alone
        // can succeed on a read-only mounted virtual disk.
        if (!GetVolumeInformationByHandle(file, IntPtr.Zero, 0, IntPtr.Zero,
            IntPtr.Zero, out uint flags, IntPtr.Zero, 0))
            throw new IOException("Cannot verify export database volume writability.", Marshal.GetHRForLastWin32Error());
        if ((flags & FileReadOnlyVolume) != 0)
            throw new IOException("Export database volume is read-only.", WriteProtectHResult);
    }

    private FileStream? _handle;

    private ExportDatabaseLease(FileStream handle) => _handle = handle;

    public static ExportDatabaseLease Acquire(string databasePath, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Native export exclusion requires Windows.");
        string path = Path.GetFullPath(databasePath);
        if (path.StartsWith(@"\\", StringComparison.Ordinal))
            throw new IOException("Native export exclusion requires a local database.");
        var drive = new DriveInfo(Path.GetPathRoot(path)!);
        if (drive.DriveType != DriveType.Fixed ||
            !string.Equals(drive.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Native export exclusion requires a fixed NTFS volume.");
        // Reject reparse aliases rather than risk routing through another volume.
        // Hard-link and case aliases of the same NTFS file share its kernel lock.
        for (FileSystemInfo? entry = new FileInfo(path);
             entry is not null;
             entry = entry is FileInfo file ? file.Directory : ((DirectoryInfo)entry).Parent)
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Reparse paths are not supported for export exclusion.");
        }

        var handle = new FileStream(path, FileMode.Open, FileAccess.ReadWrite,
            FileShare.ReadWrite, 1, FileOptions.None);
        try
        {
            RequireWritableVolume(handle.SafeFileHandle);
            if (handle.Length <= 0 || handle.Length >= LeaseOffset)
                throw new IOException("Invalid database size for native export exclusion.");
            // Immediate exclusive acquisition. Contention/access errors fail closed.
            // No bytes are written. No lock sidecar is created or deleted.
            handle.Lock(LeaseOffset, 1);
            ct.ThrowIfCancellationRequested();
            return new ExportDatabaseLease(handle);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    // Closing the owning handle releases the OS lock, also on process death.
    public void Dispose() => Interlocked.Exchange(ref _handle, null)?.Dispose();
}
