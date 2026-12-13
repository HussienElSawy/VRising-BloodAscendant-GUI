# VRising-BloodAscendant-GUI

Client-side V Rising mod, version **0.2.46**. This repository is public; the
authoritative server implementation is maintained separately in the private
[VRising-BloodAscendant](https://github.com/HussienElSawy/VRising-BloodAscendant)
repository.

## Features

- Progression HUD, familiar collection and summoning controls.
- Paragon board with one-point skill sockets and paired yellow-corner bonuses.
- Sigil management, teleport controls and character-stat inspection.
- Server-authoritative shard-boss levels and modifiers in the native V Blood menu.
- Blood moon tint controls and native UI lifecycle/restoration handling.

Gameplay changes require the matching Blood Ascendant server plugin. The client
does not grant progression, spawn bosses or apply authoritative combat modifiers.
Update client and server together; this version uses board protocol v9.

## Build

Install a .NET SDK supporting .NET 6. From the repository root:

```powershell
dotnet build .\Client\BloodAscendant.Client.csproj -c Release
dotnet run --project .\Client\Tests\BloodAscendant.Client.Tests.csproj
```

NuGet restores the pinned BepInEx IL2CPP and V Rising reference packages. To
compile against an installed game's generated interop instead:

```powershell
dotnet build .\Client\BloodAscendant.Client.csproj -c Release "-p:VRisingBepInEx=D:\YourGame\VRising\BepInEx"
```

The optional native compatibility checker validates type loading against your
own installation:

```powershell
dotnet run --project .\Client\InteropCheck\BloodAscendant.Client.InteropCheck.csproj -- .\Client\bin\Release\net6.0\BloodAscendant.Client.dll D:\YourGame\VRising\BepInEx
```

## Install

Install BepInEx 6 IL2CPP for V Rising first. With the game closed, copy only
`Client\bin\Release\net6.0\BloodAscendant.Client.dll` into
`BepInEx\plugins\Blood Ascendant`. Do not copy reference assemblies. Launch the
game and connect to a server running the matching server plugin.

## Repository contents

- `Client`: plugin source, isolated client tests and native compatibility checker.
- `Shared`: wire protocols and pure helpers required by the client and its tests.

Game binaries, generated interop, builds, personal configuration, saves,
ownership keys and diagnostic logs are intentionally excluded. Server-only gate
tests live in the private server repository, not in this public client tree.
