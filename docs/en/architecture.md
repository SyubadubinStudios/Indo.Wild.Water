# How the code is organised

[Bahasa Indonesia](../id/arsitektur.md) · [Back to the README](../../README.md)

```
IndoWildWater.Core      rules: waves, rivers, craft, runs, points, progress, texts. No graphics.
      ↑
IndoWildWater.Game      picture and sound of a run: stages, actors, shaders, cameras, music. No windows.
      ↑
IndoWildWater.UI        screens, HUD, input, settings (Avalonia).
      ↑
IndoWildWater.Desktop · IndoWildWater.Android      start-up, files, window. As thin as possible.
```

`tests/IndoWildWater.Tests` covers the first three. `tools/` holds the picture tools and the Blender scripts.

## A run is a calculation

`Run` (in Core) advances in steps of exactly 1/60 second and depends on nothing but its `RunSetup` (arena, mode, craft,
handling, seed) and the inputs. No clock, no random source of its own, nothing read back from the picture. Three
features fall out of that:

- A **replay** is the list of inputs played again. `GameSession.Replay` builds the same run and feeds it.
- A **challenge code** is a packed setup. The same code grows the same river everywhere.
- **Tests** ride waves and rivers without drawing anything.

If you add something to a run, keep it that way: take randomness from the seed, and never from `Random.Shared`, the time of
day or a frame's duration. `GameSession` turns display frames into steps.

## The same water for the eye and for the boat

Craft must float on the surface you see, so every wave is defined once and evaluated twice.

| | Defined by | On the CPU | On the GPU |
|---|---|---|---|
| Open sea | `OceanWaves` | `HeightAt`, used by craft and animals | `OceanSurface` |
| Breaking wave | `SurfBreak` + `BreakingWave` | the profile, used by `SurfRider` | a curled mesh, because a height field can't overhang |
| River | `RiverCourse` | bed, level and current, used by `RiverCraft` | `FlowSurface`, fed with the course as textures |
| Wakes and ripples | `WaterInteraction` | stamped by the stage | a float texture the shaders add on top |

`OceanWaves`, `OceanSurface`, `BreakingWave`, `FlowSurface`, `WaterInteraction`, `WaterDetail` and `SkyBaker` were written
for this game but live in Three.Net, because any game with water can use them. They are described in the library's
`docs/effects.md`. Its tests compare the C# height with the rendered surface; run them after touching either side.

![The wave from above](../images/uluwatu-drone.jpg)

## Stages

`Stage` turns a run into a scene. `SurfStage` and `RiverStage` build one, on a background thread, then move things each
frame. They read the run and never change it. What they share: `Atmosphere` (light, air and water colour from time and
weather), `Spray` (all particles), `ModelLibrary`, `CameraRig`.

A whole forest is a handful of draw calls: every prop uses one material, takes its colours from a shared palette texture
and is drawn as instances, in clusters that can be left out when they are behind you.

Characters have no recorded animation. `Pose` says where hips, hands and feet should be, and `Rig` solves the limbs. That
is why the same pose fits every body, hands stay on the paddle, and feet stay on the board as it tilts.

## Sound

`Synth`, `SoundBank` and `Music` compute all sound at start-up on a worker thread. There are no audio files. Music is
three takes of one tune, mixed live as a run heats up.

## Screens

`Shell` owns the 3D view, the current session and a stack of `Screen` objects. The simulation, the picture and the
interface run on the UI thread; building stages, music and saving don't. `Pilot` merges keyboard, gamepad and touch into
one `PlayerInput`. Texts come from `Strings.cs`, each in both languages next to each other.

## Speed

- `Quality` holds every number that costs time, for the four levels.
- `Pace` lowers the resolution when frames come late and raises it again carefully. If fewer pixels don't help, it stops
  trying, because then the graphics card isn't what is slow.
- Detailed water exists around the camera only. Far water uses fewer waves and a coarser mesh.
- Boats and animals far from the player are hidden and not animated. Rivals and crew use lighter models.
- A steady frame should not allocate. Reuse buffers in anything called from `Update`.

Measure in the real window, with a finished build:

```bash
IndoWildWater.Desktop --play citarik:RiverRace:raft --bench 12
```

## Adding things

| | |
|---|---|
| An arena | an entry in `ArenaCatalog.cs`, a picture in `assets/art/arenas/<id>.jpg`. `DataTests` checks it. |
| A craft | an entry in `CraftCatalog.cs`, a model from `tools/blender/build_craft.py` |
| An upgrade | `CraftCatalog.cs`. Its changes must add up to nothing; a test insists. |
| A text | `Strings.cs`, both languages |
| A trick | `TrickBook`, and the place in `SurfRider` or `RiverCraft` that notices it |
