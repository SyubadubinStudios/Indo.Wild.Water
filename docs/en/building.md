# Building, testing, packaging

[Bahasa Indonesia](../id/membangun.md) · [Back to the README](../../README.md)

## What you need

| | For |
|---|---|
| .NET 10 SDK (`global.json` asks for 10.0.4xx) | everything |
| `dotnet workload install android`, JDK 21, Android SDK | Android only |
| Blender 5 | only to rebuild the models |

The 3D engine, [Three.Net](https://www.nuget.org/packages/ThreeNet), comes from NuGet with its native core for every system.

## Desktop

```bash
dotnet build src/IndoWildWater.Desktop -c Release
dotnet run --project src/IndoWildWater.Desktop -c Release
```

Options of the program, for development:

| Option | |
|---|---|
| `--play uluwatu:FreeSurf:shortboard` | straight to the water: arena, mode, craft |
| `--bench 10` | with `--play`: measures ten seconds in the real window, prints one line, quits |
| `--profile folder` | keeps progress and settings somewhere else |

## Installers

`.github/workflows/release.yml` builds the installers for Windows, Linux and macOS on machines of that kind, runs the rule tests,
starts the installed game on Linux and macOS, and for a tag puts everything into a draft release:

```bash
git tag v0.1.0 && git push origin v0.1.0
```

By hand, on the system in question, with the version from `Directory.Build.props`:

```bash
dotnet publish src/IndoWildWater.Desktop -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -o dist/app
ISCC /DVersion=0.1.0 /DSource=%CD%\dist\app /DOutput=%CD%\dist\out packaging\windows\setup.iss   # Windows, Inno Setup 6
packaging/linux/build.sh 0.1.0 dist/app dist/out                                                    # .deb and AppImage, with -r linux-x64
packaging/macos/build.sh 0.1.0 arm64 dist/app dist/out                                              # .dmg, with -r osx-arm64
```

## Android

```bash
dotnet publish src/IndoWildWater.Android -c Release
adb install -r src/IndoWildWater.Android/bin/Release/net10.0-android/com.syubadubin.indowildwater-Signed.apk
```

That package carries the debug key of your computer. A release is signed with the studio's key, which is not in this
repository; without it an update cannot replace an installed game.
The password file has two lines, the password of the store and that of the key:

```bash
dotnet publish src/IndoWildWater.Android -c Release -p:AndroidKeyStore=true -p:AndroidSigningKeyStore=<file> \
  -p:AndroidSigningKeyAlias=indowildwater -p:AndroidSigningStorePass=file:<password file> -p:AndroidSigningKeyPass=file:<password file>
```

To measure a device, start a run from the computer and read the result in the log:

```bash
adb shell am start -n com.syubadubin.indowildwater/crc64bf0d906e375486f3.MainActivity --es play citarik:RiverRace:raft --ei bench 10
adb logcat -s IndoWildWater
```

## Changing the engine

To try a change to Three.Net before it is released, build its native core and point the game at the working copy:

```bash
cargo build --release --manifest-path <ThreeNet>/rust/threenet-core/Cargo.toml
dotnet run --project src/IndoWildWater.Desktop -c Release -p:ThreeNetRoot=<ThreeNet> -p:SkipRustBuild=true
```

The variable `THREENET_ROOT` does the same as `-p:ThreeNetRoot`. For Android run
`cargo ndk -t arm64-v8a -t x86_64 --platform 26 build --release` in `rust/threenet-core` first.

## Tests

```bash
dotnet test tests/IndoWildWater.Tests -c Release
dotnet test tests/IndoWildWater.Tests -c Release --filter "FullyQualifiedName~SurfTests"
dotnet test tests/IndoWildWater.Tests -c Release --filter "FullyQualifiedName~TheResolutionSettlesWhereTheDisplayIsMet"
```

The suites are independent and may run side by side: `SurfTests`, `RiverTests`, `DataTests`, `GameLayerTests`,
`AudioTests`, `UiTests`. The game layer draws offscreen, so those tests need a graphics adapter.

## Pictures

Two tools take every picture in this documentation, so they can be taken again after a change:

```bash
# the water: any arena, moment, camera, weather and quality
dotnet run --project tools/IndoWildWater.Shots -c Release -- out=shots arena=uluwatu at=18 camera=Chase quality=High size=1600x900
dotnet run --project tools/IndoWildWater.Shots -c Release -- out=shots arena=citarik at=33 camera=Cinematic cut=3

# the screens
dotnet run --project tools/IndoWildWater.Screens -c Release -- out=screens only=title,arena lang=en size=1360x800

# the posts for social media, from docs/marketing/art and docs/marketing/screenshots
python tools/marketing/build_posts.py
```
