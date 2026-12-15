# SkyCD.IO.OpticalDrives

.NET 10 helpers for optical media on Windows, Linux, and macOS. The package uses OS APIs and has no NuGet dependencies.

Use `OpticalDrives.GetDevicePaths()` to supplement mounted drive enumeration on Linux and macOS. Use `OpticalDrives.HasMedia(address)` to check a particular drive or node. `OpticalDrives.TryEject(address)` returns whether the OS accepted the eject request and leaves busy devices alone.

Run `dotnet test SkyCD.IO.OpticalDrives.slnx -c Release`. A matching version tag on `main` publishes the package to SkyCD's GitHub Packages feed.

The code is licensed under BSD-2-Clause. See LICENSE.
