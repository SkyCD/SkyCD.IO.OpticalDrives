using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace SkyCD.IO.OpticalDrives;

/// <summary>
/// Ejects a disc tray on Windows with <c>IOCTL_STORAGE_EJECT_MEDIA</c>. The volume must lock successfully before dismounting,
/// so a drive with open files is left alone.
/// </summary>
internal static class WindowsOpticalEjector
{
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const uint IoctlStorageEjectMedia = 0x2D4808;
    private const uint FsctlLockVolume = 0x00090018;
    private const uint FsctlDismountVolume = 0x00090020;

    [SupportedOSPlatform("windows")]
    internal static bool TryEject(string driveRoot)
    {
        var devicePath = @"\\.\" + driveRoot.TrimEnd('\\', '/');
        using var handle = CreateFile(devicePath, GenericRead | GenericWrite, FileShareRead | FileShareWrite,
            IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        return !handle.IsInvalid && EjectLockedVolume(code =>
            DeviceIoControl(handle, code, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero));
    }

    internal static bool EjectLockedVolume(Func<uint, bool> send) =>
        send(FsctlLockVolume) && send(FsctlDismountVolume) && send(IoctlStorageEjectMedia);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(
        SafeFileHandle device,
        uint ioControlCode,
        IntPtr inBuffer,
        uint inBufferSize,
        IntPtr outBuffer,
        uint outBufferSize,
        out uint bytesReturned,
        IntPtr overlapped);
}
