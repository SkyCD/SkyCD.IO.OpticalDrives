using System;
using System.Collections.Generic;
using Xunit;

namespace SkyCD.IO.OpticalDrives.Tests;

public sealed class OpticalDrivesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("https://example.invalid/disc")]
    [InlineData("/dev/../etc/passwd")]
    [InlineData("/dev/sda")]
    [InlineData("/var/media")]
    [InlineData("C:/music")]
    public void NonDeviceAddressesAreRejected(string? address)
    {
        Assert.False(OpticalDrives.IsDeviceAddress(address));
        Assert.False(OpticalDrives.TryEject(address));
    }

    [Fact]
    public void SupportsOnlyTheNativeOpticalAddressShape()
    {
        Assert.Equal(OperatingSystem.IsWindows(), OpticalDrives.IsDeviceAddress(@"E:\"));
        Assert.Equal(OperatingSystem.IsMacOS(), OpticalDrives.IsDeviceAddress("/dev/rdisk2"));
        Assert.Equal(OperatingSystem.IsLinux(), OpticalDrives.IsDeviceAddress("/dev/sr2"));
    }

    [Fact]
    public void WindowsRefusesToDismountOrEjectABusyVolume()
    {
        var requests = new List<uint>();
        var result = WindowsOpticalEjector.EjectLockedVolume(code =>
        {
            requests.Add(code);
            return false;
        });
        Assert.False(result);
        Assert.Equal([0x00090018u], requests);
    }

    [Fact]
    public void WindowsLocksAndDismountsBeforeEjecting()
    {
        var requests = new List<uint>();
        Assert.True(WindowsOpticalEjector.EjectLockedVolume(code =>
        {
            requests.Add(code);
            return true;
        }));
        Assert.Equal([0x00090018u, 0x00090020u, 0x2D4808u], requests);
    }
}
