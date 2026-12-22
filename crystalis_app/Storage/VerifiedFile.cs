using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Crystalis.Storage;

internal readonly record struct DirectoryStamp(uint Volume, ulong Id, long Created);

internal static class VerifiedFile
{
    private const uint OpenReparsePoint = 0x00200000, BackupSemantics = 0x02000000;
    private const uint ReadAttributes = 0x80, Delete = 0x10000;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfoNative
    {
        public FileAttributes Attributes;
        public FILETIME Created, Accessed, Written;
        public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string path, uint access, FileShare share,
        nint security, int creation, uint flags, nint template);

    [DllImport("kernel32", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInfoNative info);


    [DllImport("kernel32", SetLastError = true)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle file, int type, ref int data, int size);

    private static SafeFileHandle Open(string path, bool lockPath)
    {
        var handle = CreateFile(@"\\?\" + path, ReadAttributes,
            lockPath ? FileShare.ReadWrite : FileShare.ReadWrite | FileShare.Delete,
            0, 3, OpenReparsePoint | BackupSemantics, 0);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        return handle;
    }

    private static FileInfoNative Info(SafeFileHandle handle)
    {
        if (!GetFileInformationByHandle(handle, out var info)) throw new Win32Exception(Marshal.GetLastWin32Error());
        if ((info.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) !=
            FileAttributes.Directory) throw new IOException("Link or unexpected file type");
        return info;
    }

    private static long Ticks(FILETIME time) => ((long)time.dwHighDateTime << 32) | (uint)time.dwLowDateTime;

    // Keep the entire path stable during a batch. Reject links at every level.
    internal static void InDirectory(string path, Action action)
    {
        var parents = new Stack<string>();
        for (var dir = new DirectoryInfo(path); dir.Parent != null; dir = dir.Parent)
            parents.Push(dir.FullName);
        var handles = new Stack<SafeFileHandle>();
        try
        {
            foreach (var parent in parents)
            {
                var handle = Open(parent, true);
                handles.Push(handle);
                Info(handle);
            }
            action();
        }
        finally
        {
            foreach (var handle in handles) handle.Dispose();
        }
    }

    private static DirectoryStamp Identity(SafeFileHandle directory)
    {
        var info = Info(directory);
        if ((info.Attributes & (FileAttributes.System | FileAttributes.ReadOnly)) != 0)
            throw new UnauthorizedAccessException();
        return new(info.Volume, ((ulong)info.IndexHigh << 32) | info.IndexLow, Ticks(info.Created));
    }

    internal static DirectoryStamp IdentifyDirectory(string path)
    {
        using var handle = Open(path, false);
        return Identity(handle);
    }

    internal static void RemoveEmptyDirectory(string path, DirectoryStamp expected)
    {
        InDirectory(Path.GetDirectoryName(path)!, () =>
        {
            using var handle = CreateFile(@"\\?\" + path, ReadAttributes | Delete, FileShare.None,
                0, 3, OpenReparsePoint | BackupSemantics, 0);
            if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            if (Identity(handle) != expected) throw new IOException("Folder changed after review");
            // Windows rejects FileDispositionInfo for non-empty directories.
            MarkForDeletion(handle);
        });
    }

    internal record FileStamp(uint Volume, ulong Id, long Created, long Written, long Length);

    private static FileStamp Stamp(SafeFileHandle handle)
    {
        if (!GetFileInformationByHandle(handle, out var info)) throw new Win32Exception(Marshal.GetLastWin32Error());
        if ((info.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.System |
            FileAttributes.ReadOnly | FileAttributes.Offline)) != 0 || info.Links != 1)
            throw new IOException("Unsafe cache entry");
        return new(info.Volume, ((ulong)info.IndexHigh << 32) | info.IndexLow, Ticks(info.Created),
            Ticks(info.Written), ((long)info.SizeHigh << 32) | info.SizeLow);
    }

    internal static FileStamp IdentifyFile(string path)
    {
        using var handle = Open(path, false);
        return Stamp(handle);
    }

    internal static void RemoveFile(string path, FileStamp expected)
    {
        InDirectory(Path.GetDirectoryName(path)!, () =>
        {
            using var handle = CreateFile(@"\\?\" + path, ReadAttributes | Delete, FileShare.None,
                0, 3, OpenReparsePoint | BackupSemantics, 0);
            if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            if (Stamp(handle) != expected) throw new IOException("Cache file changed after review");
            MarkForDeletion(handle);
        });
    }

    private static void MarkForDeletion(SafeFileHandle file)
    {
        int delete = 1;
        if (!SetFileInformationByHandle(file, 4, ref delete, sizeof(int)))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
