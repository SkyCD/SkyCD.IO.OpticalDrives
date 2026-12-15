using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SkyCD.IO.OpticalDrives;

/// <summary>Disc discovery and best-effort ejection on Windows, Linux and macOS.</summary>
public static class OpticalDrives
{
    public static bool IsSupported =>
        OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

    /// <summary>Returns ready optical device nodes that may not appear in mounted-drive enumeration.</summary>
    public static IReadOnlyList<string> GetDevicePaths() =>
        OperatingSystem.IsLinux() ? LinuxOpticalDriveProbe.GetDevicePaths() :
        OperatingSystem.IsMacOS() ? MacOpticalDriveProbe.GetDevicePaths() : [];

    /// <summary>Checks the address format for the current platform without opening the device.</summary>
    public static bool IsDeviceAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return false;

        var value = address.Trim();
        if (OperatingSystem.IsWindows())
            return value.Length is 2 or 3 && char.IsAsciiLetter(value[0]) && value[1] == ':' &&
                   (value.Length == 2 || value[2] is '\\' or '/');

        if (OperatingSystem.IsLinux())
            return HasNumberSuffix(value, "/dev/sr");

        if (OperatingSystem.IsMacOS())
            return HasNumberSuffix(value, "/dev/rdisk") || HasNumberSuffix(value, "/dev/disk");

        return false;
    }

    /// <summary>Checks whether an address currently identifies an optical device containing media.</summary>
    public static bool HasMedia(string? address) => CheckDevice(address, eject: false);

    /// <summary>Attempts to eject optical media without forcing a busy device.</summary>
    public static bool TryEject(string? address) => CheckDevice(address, eject: true);

    private static bool CheckDevice(string? address, bool eject)
    {
        if (!IsDeviceAddress(address))
            return false;

        var value = address!.Trim();
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var root = value[..2] + "\\";
                var drive = new DriveInfo(root);
                return drive.DriveType == DriveType.CDRom &&
                       (eject ? WindowsOpticalEjector.TryEject(root) : drive.IsReady);
            }

            var ready = OperatingSystem.IsLinux()
                ? UnixOpticalDevice.HasMedia(value)
                : MacOpticalDriveProbe.GetDevicePaths().Contains(RawMacDevice(value), StringComparer.Ordinal);
            return ready && (!eject || UnixOpticalDevice.TryEject(value));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                          or DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    private static string RawMacDevice(string path) =>
        path.StartsWith("/dev/disk", StringComparison.Ordinal) ? "/dev/r" + path[5..] : path;

    private static bool HasNumberSuffix(string value, string prefix) =>
        value.StartsWith(prefix, StringComparison.Ordinal) && value.Length > prefix.Length &&
        value.AsSpan(prefix.Length).IndexOfAnyExceptInRange('0', '9') < 0;
}
