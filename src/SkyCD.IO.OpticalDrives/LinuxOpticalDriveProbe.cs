using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace SkyCD.IO.OpticalDrives;

/// <summary>
/// Lists optical drives on Linux through sysfs. An audio CD has no filesystem mount, so it never appears in
/// <see cref="DriveInfo.GetDrives"/>; the device node and the drive's media status are the only way to offer it
/// for scanning. Drives without a readable disc and drives already represented by a mount are skipped.
/// </summary>
internal static class LinuxOpticalDriveProbe
{
    private const string DefaultSysfsRoot = "/sys/class/block";
    private const string DefaultDeviceRoot = "/dev";
    private const string MountTablePath = "/proc/self/mounts";
    public static IReadOnlyList<string> GetDevicePaths()
    {
        if (!OperatingSystem.IsLinux())
        {
            return [];
        }

        string? mountTable = null;
        try
        {
            if (File.Exists(MountTablePath))
            {
                mountTable = File.ReadAllText(MountTablePath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            mountTable = null;
        }

        return GetDevicePaths(DefaultSysfsRoot, DefaultDeviceRoot, mountTable, UnixOpticalDevice.HasMedia);
    }

    /// <summary>Builds the drive entries from a sysfs tree; <paramref name="hasMedia"/> isolates the ioctl.</summary>
    internal static IReadOnlyList<string> GetDevicePaths(string sysfsRoot, string deviceRoot,
        string? mountTable, Func<string, bool> hasMedia)
    {
        var drives = new List<string>();
        if (!Directory.Exists(sysfsRoot))
        {
            return drives;
        }

        IEnumerable<string> entries;
        try
        {
            entries = Directory.GetDirectories(sysfsRoot, "sr*");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return drives;
        }

        foreach (var entry in entries)
        {
            var name = Path.GetFileName(entry);
            if (name.Length <= 2 || !int.TryParse(name.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture,
                    out _))
            {
                continue;
            }

            var device = Path.Combine(deviceRoot, name);
            if (!File.Exists(device) || IsMounted(device, mountTable) || !hasMedia(device))
            {
                continue;
            }

            drives.Add(device);
        }

        return drives;
    }

    internal static bool IsMounted(string device, string? mountTable)
    {
        if (mountTable is null)
        {
            return false;
        }

        foreach (var line in mountTable.Split('\n'))
        {
            var fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length >= 2 && string.Equals(Unescape(fields[0]), device, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string Unescape(string value) =>
        value.Contains('\\', StringComparison.Ordinal)
            ? value.Replace("\\040", " ", StringComparison.Ordinal).Replace("\\134", "\\", StringComparison.Ordinal)
            : value;
}
