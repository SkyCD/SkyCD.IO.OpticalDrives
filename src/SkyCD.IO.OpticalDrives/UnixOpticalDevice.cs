using System;
using System.Runtime.InteropServices;

namespace SkyCD.IO.OpticalDrives;

/// <summary>
/// Ejects an optical device on Linux (<c>CDROMEJECT</c>) and on macOS (<c>DKIOCEJECT</c>). The device is opened
/// read-only and non-blocking so an idle or missing drive cannot hang the finished scan.
/// </summary>
internal static class UnixOpticalDevice
{
    private const int OpenReadOnlyLinux = 0x0000;
    private const int OpenNonBlockingLinux = 0x0800;
    private const int OpenReadOnlyMacOs = 0x0000;
    private const int OpenNonBlockingMacOs = 0x0004;
    private const int Ejected = 0;
    private const nuint IoctlEjectLinux = 0x5309; // CDROMEJECT
    private const nuint IoctlEjectMacOs = 0x20006415; // DKIOCEJECT

    private const nuint IoctlDriveStatusLinux = 0x5326; // CDROM_DRIVE_STATUS
    private const int DiscReady = 4; // CDS_DISC_OK

    internal static bool HasMedia(string devicePath) =>
        OperatingSystem.IsLinux() &&
        Request(devicePath, OpenReadOnlyLinux | OpenNonBlockingLinux, IoctlDriveStatusLinux) == DiscReady;

    internal static bool TryEject(string devicePath) =>
        OperatingSystem.IsLinux()
            ? Request(devicePath, OpenReadOnlyLinux | OpenNonBlockingLinux, IoctlEjectLinux) == Ejected
            : OperatingSystem.IsMacOS() &&
              Request(devicePath, OpenReadOnlyMacOs | OpenNonBlockingMacOs, IoctlEjectMacOs) == Ejected;

    private static int Request(string devicePath, int flags, nuint request)
    {
        var descriptor = open(devicePath, flags);
        if (descriptor < 0)
            return -1;

        try
        {
            return ioctl(descriptor, request, IntPtr.Zero);
        }
        finally
        {
            _ = close(descriptor);
        }
    }

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

    [DllImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    private static extern int ioctl(int descriptor, nuint request, IntPtr argument);

    [DllImport("libc", EntryPoint = "close")]
    private static extern int close(int descriptor);
}
