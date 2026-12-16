[![License](https://img.shields.io/github/license/SkyCD/SkyCD.IO.OpticalDrives?style=flat-square&label=license&color=blue&logo=opensourceinitiative&logoColor=white)](https://github.com/SkyCD/SkyCD.IO.OpticalDrives/blob/main/LICENSE)
[![Release](https://img.shields.io/github/v/release/SkyCD/SkyCD.IO.OpticalDrives?style=flat-square&sort=semver&logo=github&logoColor=white&label=release&color=brightgreen)](https://github.com/SkyCD/SkyCD.IO.OpticalDrives/releases)
[![Build](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.IO.OpticalDrives/ci.yml?style=flat-square&branch=main&logo=github&logoColor=white&label=build)](https://github.com/SkyCD/SkyCD.IO.OpticalDrives/actions/workflows/ci.yml?branch=main)
[![NuGet downloads](https://img.shields.io/nuget/dt/SkyCD.IO.OpticalDrives?style=flat-square&logo=nuget&logoColor=white&label=NuGet%20downloads)](https://www.nuget.org/packages/SkyCD.IO.OpticalDrives)
[![.NET](https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2FSkyCD%2FSkyCD.IO.OpticalDrives%2Fmain%2FDirectory.Build.props&query=%2F%2FTargetFramework%5B1%5D&label=.NET&color=512BD4&logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/dotnet/core/versions/)

# SkyCD.IO.OpticalDrives

This library lets a program notice a CD, DVD, or Blu-ray drive and the disc in it, and ask the system to open the tray
so the disc can be swapped. It works on Windows, Linux, and macOS, and answers conservatively: a disc still in use is
left closed rather than forced, and a system it does not cover is reported as unsupported rather than failing.

## Why this library?

The library declares no package dependency, so nothing is installed alongside it: the system calls are plain P/Invoke
into `libc`, IOKit and CoreFoundation, and `kernel32.dll`. One type, `OpticalDrives`, answers for all three systems and
chooses the platform at run time through `OperatingSystem.IsWindows()`, `IsLinux()`, and `IsMacOS()` in
`src/SkyCD.IO.OpticalDrives/OpticalDrives.cs`, with `IsSupported` reporting whether the current system is covered. No
host application, plugin SDK or UI framework sits in the graph, and the per-OS probes and ejectors are internal and
reachable only from the test assembly.

## Installation

### From the SkyCD NuGet feed

Packages publish to the SkyCD GitHub Packages feed, which needs a token with the `read:packages` scope even for public
packages. Package source mapping in `NuGet.Config` keeps that token pointed only at `nuget.pkg.github.com`.

```powershell
dotnet nuget add source https://nuget.pkg.github.com/SkyCD/index.json --name skycd
dotnet add package SkyCD.IO.OpticalDrives --version 1.0.0
```

### From source

The repository needs the current .NET SDK, which is what CI installs; there are no submodules and no native build step.

```sh
git clone https://github.com/SkyCD/SkyCD.IO.OpticalDrives.git
cd SkyCD.IO.OpticalDrives
dotnet restore SkyCD.IO.OpticalDrives.slnx --locked-mode
dotnet pack src/SkyCD.IO.OpticalDrives -c Release --no-restore -o artifacts
dotnet nuget add source "$PWD/artifacts" --name local-opticaldrives
```

## Usage

Everything goes through the static `OpticalDrives` class in the `SkyCD.IO.OpticalDrives` namespace.

```csharp
using SkyCD.IO.OpticalDrives;

// Ready optical drives that mounted-drive enumeration misses: /dev/sr0 on Linux, /dev/rdisk2 on macOS.
foreach (var device in OpticalDrives.GetDevicePaths())
    Console.WriteLine(device);
```

```csharp
// Validate the address, confirm a disc is present, then ask the tray to open.
if (OpticalDrives.IsDeviceAddress("/dev/sr0") && OpticalDrives.HasMedia("/dev/sr0"))
{
    bool accepted = OpticalDrives.TryEject("/dev/sr0");
}
```

```csharp
// On Windows the address is a drive letter, so guard on platform support first.
if (OpticalDrives.IsSupported && OpticalDrives.TryEject(@"E:\"))
    Console.WriteLine("Eject requested.");
```

Addresses must match the running operating system: `/dev/srN` on Linux, `/dev/rdiskN` or `/dev/diskN` on macOS, `E:`
on Windows, optionally with a trailing `\` or `/`. The four `bool` members answer instead of throwing: null, blank,
malformed, and unsupported-platform addresses return `false`, and `IOException`, `UnauthorizedAccessException`,
`DllNotFoundException`, and `EntryPointNotFoundException` are caught internally. `TryEject` answers only whether the
system accepted the request, since Windows stops at the volume lock and Unix returns false on a non-zero `ioctl`, so
a busy drive keeps its disc. `GetDevicePaths()` enumerates on Linux and macOS and answers empty on Windows, where a
drive letter is the address; on Linux it skips drives whose media is already mounted, so the result supplements a
mount enumeration. Ejection and the Linux media check open the node read-only and non-blocking, so an idle or absent
drive cannot stall a caller, while macOS reads media presence from the IOKit listing. The class holds no state;
every call re-probes the system.

## Testing & Quality

The workflow `Optical drives package` runs these steps in order:

```sh
dotnet restore SkyCD.IO.OpticalDrives.slnx --locked-mode
dotnet format --verify-no-changes --no-restore --verbosity minimal
dotnet test SkyCD.IO.OpticalDrives.slnx -c Release --no-restore
dotnet pack src/SkyCD.IO.OpticalDrives -c Release --no-restore -o artifacts
test "$GITHUB_REF_NAME" = "v$(dotnet msbuild src/SkyCD.IO.OpticalDrives -getProperty:PackageVersion)"
dotnet nuget push artifacts/*.nupkg --source https://nuget.pkg.github.com/SkyCD/index.json --api-key "$NUGET_API_KEY" --skip-duplicate
```

The last two commands run only on a `v*` tag: the tag check on Linux, then the publish job pushing to the SkyCD feed
with `GITHUB_TOKEN`. The `package` job runs on `ubuntu-latest`, `windows-latest`, and `macos-latest`, and
`actions/setup-dotnet@v6` installs the .NET SDK version it pins; the repository has no `global.json`. Tests use xUnit
2.9.3 with `Microsoft.NET.Test.Sdk` 18.0.1: seven test methods, fourteen cases.

Hardware is not touched. Ejection is tested through `WindowsOpticalEjector.EjectLockedVolume`, which takes the
`DeviceIoControl` call as a delegate and is asserted to send `FSCTL_LOCK_VOLUME`, `FSCTL_DISMOUNT_VOLUME`, and
`IOCTL_STORAGE_EJECT_MEDIA` in that order and to stop at the first failure. Linux discovery is tested against a
temporary directory tree of fake `sr0`, `sr1`, `sr2`, `sda`, and `sr` entries with the media check supplied as a
delegate, so no drive is opened and no tray moves; those tests reach the internal probes through the
`InternalsVisibleTo` grant. `Directory.Build.props` sets the single `TargetFramework`, `Nullable` and
`RestorePackagesWithLockFile`, and both projects commit a `packages.lock.json` for the `--locked-mode` restore. The
build sets no warnings-as-errors, and this workflow has no license, SBOM, or dependency-audit gate.

## Contributing

- Report a bug at <https://github.com/SkyCD/SkyCD.IO.OpticalDrives/issues/new> with the package version, the operating
  system, and a minimal repro. For symptoms inside SkyCD, use the host repository
  <https://github.com/SkyCD/SkyCD> instead.
- Open an issue first if none covers the change, then branch from `main` as `<issue>-<short-slug>`, one issue per
  branch.
- Commit messages begin with the issue number, for example `[31] Accept /dev/sr10 as a drive address`.
- Pull requests target `main`, open with `Fixes #<issue-number>: <issue title>`, and list the local commands from
  `## Testing & Quality` that you ran.
- Before committing, run `dotnet format --verify-no-changes --no-restore --verbosity minimal` on
  `SkyCD.IO.OpticalDrives.slnx`.
- New NuGet dependencies must pass the SkyCD license gate, which rejects GPL/LGPL/AGPL, SSPL-1.0, and CC-BY-NC:
  <https://github.com/SkyCD/SkyCD/blob/main/docs/legal/dependency-policy.md>.

The library is licensed under the BSD-2-Clause license in `LICENSE`, which the package also carries, and it bundles no third-party code, artwork or native library.
