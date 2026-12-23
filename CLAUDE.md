# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

```bash
dotnet build src/IndoWildWater.Desktop -c Release
dotnet run --project src/IndoWildWater.Desktop -c Release -- --play uluwatu:FreeSurf:shortboard

dotnet test tests/IndoWildWater.Tests -c Release
dotnet test tests/IndoWildWater.Tests -c Release --filter "FullyQualifiedName~SurfTests"   # a suite, or one test by name
```

- Three.Net comes from NuGet (`ThreeNetVersion` in `Directory.Build.props`). To build against its source, add
  `-p:ThreeNetRoot=C:\experiment\VibeCoding\Vibe_Graphics\ThreeNet -p:SkipRustBuild=true`; without `SkipRustBuild` every build
  runs cargo.
- Suites are independent: `SurfTests`, `RiverTests`, `DataTests`, `GameLayerTests`, `AudioTests`, `UiTests`. Build once,
  then run them side by side with `--no-build`.
- Look at a change without a window: `tools/IndoWildWater.Shots` (water) and `tools/IndoWildWater.Screens` (interface).
  Their options are listed at the top of each `Program.cs`.
- Measure speed in the real window: `IndoWildWater.Desktop --play citarik:RiverRace:raft --bench 12 --profile <folder>`.
  `--profile` takes a folder and keeps the player's own progress out of it. Rebuild first, or the old program is measured.
  Leave the window in front: the game pauses when it loses focus, and the measurement then waits for ever.
- On a device: `adb shell am start -n com.syubadubin.indowildwater/crc64bf0d906e375486f3.MainActivity --es play citarik:RiverRace:raft --ei bench 10`,
  result in logcat under `IndoWildWater`. Taps sent with `adb shell input tap` never reach Avalonia's controls; touch has to be
  tested with a finger.
- Installers: a tag `v*` runs `.github/workflows/release.yml` and makes a draft release. The APK is added by hand, signed with a
  key that is not in the repository. See `docs/en/building.md`.

## Architecture

`Core` (rules, no graphics) ← `Game` (stages, actors, shaders, sound; no windows) ← `UI` (Avalonia screens, HUD, input) ←
`Desktop` / `Android` (start-up only). Details in `docs/en/architecture.md`. What breaks things when overlooked:

- **A run is deterministic.** `Run` advances in fixed 1/60 s steps from its `RunSetup`, its seed and the inputs. Replays,
  ghosts and challenge codes depend on it. No clocks, no `Random.Shared`, nothing read back from the stage.
- **Stages read the run and never change it.**
- **Waves are defined once and evaluated twice**, in C# for the craft and in WGSL for the picture. Both sides live in
  Three.Net (`OceanWaves`, `BreakingWave`, `FlowSurface`); its `OpenWaterTests` compare them.
- **Props, craft and equipment have no ordinary texture coordinates.** `u` is a palette column, `v` baked shade; leaf cards
  carry more. Bodies and the four animals of `build_animals.py` do have them, with a picture in `assets/textures`. Models
  and `assets/models/palette.json` are exported together by `tools/blender/*.py`, and those scripts clear the open scene.
- Every number that costs frame time is in `Quality.cs`.
- Texts go into `Strings.cs` in both languages; `DataTests` finds missing keys.

## Sources of truth

- `IndoWildWater.txt` (Indonesian): the brief. Tech stack, deliverables and working rules. **It wins on conflicts.**
- `solution-design.md` (Indonesian): the game design document. Use it for gameplay, arenas, scoring, modes,
  progression, art direction and MVP scope (section 22).

Section 19 of the design document recommends Unreal Engine 5 (or Unity HDRP), and its header lists PlayStation / Xbox.
Ignore both: the brief fixes the stack below and targets Windows, macOS, Linux and Android. Read the UE features named
there (Niagara, Lumen, Motion Matching...) as the visual result wanted, not as tools to use.

## Stack

- .NET 10, Avalonia UI (ThreeNet uses 12.1.2; match it), Rust only where low-level performance needs it.
- 3D engine: **Three.Net**, a local library at `C:\experiment\VibeCoding\Vibe_Graphics\ThreeNet` (Rust/wgpu core behind
  a C ABI, C# API). Read its `CLAUDE.md` before touching it, and its `docs/` before writing rendering code.
- `global.json` pins a 10.0 SDK; without it `dotnet` resolves to an 11.0 SDK on this machine.

## Working with Three.Net

If the game needs a graphics feature Three.Net lacks, the brief says to **add it to the library**, not work around it in
the game. The library has its own repo, tests, docs and changelog (`Progress.md`); a feature added there follows its rules,
including the ABI versioning steps.

Consuming it:

- The game uses the NuGet packages. While changing the library, build with `ThreeNetRoot` (above), then release a new
  version: pushing a new `VersionPrefix` to its `main` makes its CI test and publish it. A NuGet version is permanent.
- The NuGet packages (`ThreeNet`, `ThreeNet.Native`, `ThreeNet.Avalonia`) carry native binaries for every target
  platform, but only published features.
- On Android, a source reference additionally needs `cargo ndk` builds and `AndroidNativeLibrary` items; the NuGet
  package handles this itself. See `docs/platforms.md`.

Choosing the render host matters for the 60 FPS targets:

- `ThreeNetView` (Avalonia) renders offscreen and reads pixels back into a `WriteableBitmap`. Easy to overlay with
  Avalonia UI, but it pays for a readback every frame.
- `AppWindow` (winit) presents directly, with the native HUD in `Overlay.cs` instead of Avalonia controls. Desktop only.
- `Renderer.CreateForAndroid` draws straight into a `SurfaceView`.

Water, the core of this game:

- `WaterSurface` / `WaterSimulation` (`ThreeNet.Effects`) is a **CPU wave-equation height field over a fixed square**.
  It suits a pool, not a whole ocean; the game doesn't use it.
- A height field has one height per (x, z), so it **cannot represent a barrel or an overhanging breaking wave**. The
  barrel is the curled mesh of `BreakingWave`.
- The game's water is in the library too: `OceanWaves`, `OceanSurface`, `BreakingWave`, `FlowSurface`, `WaterInteraction`,
  `WaterDetail`, `SkyBaker` (`docs/effects.md` there), since 0.14.0.
- Not in the library: FFT / spectral ocean, shallow-water flow, buoyancy forces, screen-space refraction in `WaterSurface`.
- The hook for adding more is a material's `custom_texture` slot: a float texture updated in place each frame (height
  field, flow map) and read by the custom WGSL shader. Sample it with `textureLoad`; the slot is non-filterable.

Other building blocks:

- `Scene.Physics` (Rapier) has forces, impulses, joints, character movement and triangle-mesh colliders, but no
  heightfield collider; terrain goes in as a triangle mesh.
- `GpuParticleEffect` is for mass spray and mist; `ParticleEffect` runs on the CPU, caps out in the low thousands, and is
  the one to use when particles must react to the world.
- `ThreeNet.Networking` is a UDP session where the host relays traffic and replicates node transforms with
  interpolation. It is not the server-authoritative physics the design's multiplayer assumes.
- `samples/ThreeNet.Samples.MotoCross` is the closest existing game (vehicle physics, track, terrain, audio, Avalonia
  shell) and the best structural reference.

## Asset pipeline

`.mcp.json` configures both servers:

- **Blender MCP**: modelling, sculpting, rigging, animation. Needs a running Blender with the add-on.
- **Rodin MCP**: images and 2D art through `GenerateImageWithGptImageFlare`.

Use the project skill `frontend-design` for UI/UX work.

## Required deliverables

From the brief, easy to miss:

- Documentation in **both English and Bahasa Indonesia**, with real screenshots in the README and docs.
- `PLAN.md` (roadmap) and `Progress.md` (development log), kept current.
- This credit in the documentation **and** inside the app:
  "Dibuat oleh Ariana Mischa Fadhila dan Raihanna Feyza Jasmine dari Syubadubin Studios".

## Design rules that constrain code

- Male and female characters are both playable from the start in every mode, vehicle and campaign chapter, with **no
  gender-based stat differences** and equal model and animation quality. Bima and Nadia are presets, not limits.
- Cosmetics never give a competitive advantage. Equipment upgrades are trade-offs, not straight improvements.
- Every activity supports two handling styles: **Arcade** and **Simulation**.
- **Tsunami Survival** (warning, evacuation, rescue) and **Mega Wave Fantasy** (arcade giant waves) are separate modes.
  Never present a tsunami as a surfable wave.
- Flood, canal and disaster arenas are fictional places; keep them labelled that way.
- Detailed water simulation runs only around the player, with cheaper approximations for distant water, LOD on floating
  objects and a physics activation radius. Targets are 60 FPS on every preset, from 1080p Low to 4K Ultra with upscaling.
