using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Tutti.Node.Adapters;

/// <summary>Check the handle we will read. A directory entry alone cannot distinguish
/// a hard link or prevent following a substituted link. Unix pipes must not block open.</summary>
internal static class PublishedFile
{
    private const string Invalid = "Only regular files with no other links can be artifacts.";

    public static FileStream Open(FileInfo entry)
    {
        SafeFileHandle handle;
        if (OperatingSystem.IsWindows())
        {
            const uint read = 0x80000000, openExisting = 3, openReparsePoint = 0x00200000;
            handle = CreateFileW(entry.FullName, read, FileShare.Read, 0, openExisting, openReparsePoint, 0);
        }
        else
        {
            var mac = OperatingSystem.IsMacOS();
            var arm = RuntimeInformation.ProcessArchitecture is Architecture.Arm or Architecture.Arm64;
            // O_CLOEXEC | O_NONBLOCK | O_NOFOLLOW. The Linux ARM ABI uses different flag bits.
            var flags = mac ? 0x1000104 : 0x80800 | (arm ? 0x8000 : 0x20000);
            var directory = mac ? 0x100000 : arm ? 0x4000 : 0x10000;
            using var parent = new SafeFileHandle(OpenPath(entry.DirectoryName!, flags | directory), ownsHandle: true);
            if (parent.IsInvalid) throw new InvalidDataException(Invalid);
            handle = new SafeFileHandle(OpenAt(parent, entry.Name, flags), ownsHandle: true);
        }

        try
        {
            if (handle.IsInvalid || !IsRegular(handle)) throw new InvalidDataException(Invalid);
            return new FileStream(handle, FileAccess.Read);
        }
        catch { handle.Dispose(); throw; }
    }

    private static bool IsRegular(SafeFileHandle file)
    {
        if (OperatingSystem.IsWindows())
            return GetFileType(file) == 1 && GetFileInformationByHandle(file, out var info) && info.WindowsLinks == 1 &&
                (info.WindowsAttributes & (FileAttributes.ReparsePoint | FileAttributes.Directory | FileAttributes.Device)) == 0;
        const int type = 0xf000, regular = 0x8000;
        if (OperatingSystem.IsMacOS())
        {
            var ok = RuntimeInformation.ProcessArchitecture == Architecture.X64
                ? StatIntelMac(file, out var mac) : StatMac(file, out mac);
            return ok == 0 && mac.MacLinks == 1 && (mac.MacMode & type) == regular;
        }
        const int emptyPath = 0x1000, typeAndLinks = 0x0005;
        return StatLinux(file, "", emptyPath, typeAndLinks, out var linux) == 0 &&
            (linux.LinuxMask & typeAndLinks) == typeAndLinks && linux.LinuxLinks == 1 && (linux.LinuxMode & type) == regular;
    }

    // Fields from Darwin stat64, Linux statx and Windows BY_HANDLE_FILE_INFORMATION.
    // The buffer accommodates the largest of those structures (statx).
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct Status
    {
        [FieldOffset(4)] public ushort MacMode;
        [FieldOffset(6)] public ushort MacLinks;
        [FieldOffset(0)] public uint LinuxMask;
        [FieldOffset(16)] public uint LinuxLinks;
        [FieldOffset(28)] public ushort LinuxMode;
        [FieldOffset(0)] public FileAttributes WindowsAttributes;
        [FieldOffset(40)] public uint WindowsLinks;
    }

    [DllImport("libc", EntryPoint = "open")]
    private static extern int OpenPath(string path, int flags);
    [DllImport("libc", EntryPoint = "openat")]
    private static extern int OpenAt(SafeFileHandle dir, string name, int flags);
    [DllImport("libc", EntryPoint = "fstat")]
    private static extern int StatMac(SafeFileHandle file, out Status info);
    [DllImport("libc", EntryPoint = "fstat$INODE64")]
    private static extern int StatIntelMac(SafeFileHandle file, out Status info);
    [DllImport("libc", EntryPoint = "statx")]
    private static extern int StatLinux(SafeFileHandle file, string path, int flags, int mask, out Status info);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share, nint security, uint disposition, uint flags, nint template);
    [DllImport("kernel32.dll")]
    private static extern uint GetFileType(SafeFileHandle file);
    [DllImport("kernel32.dll")]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out Status info);
}
