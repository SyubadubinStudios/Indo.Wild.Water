# Indo Wild Water

**English** · [Bahasa Indonesia](README.id.md)

*Ride the waves. Read the river. Come home with a story.*

A 3D surfing, rafting and kayaking game across Indonesia: the barrels of Uluwatu, the rapids of the Asahan, crocodile
water on the Mamberamo, and a kayak race down a Jakarta canal that never was. Written in C# on .NET 10 with
[Avalonia UI](https://avaloniaui.net) and the Three.Net 3D engine.

[![Indo Wild Water](docs/marketing/banner.jpg)](https://github.com/SyubadubinStudios/Indo.Wild.Water/releases/latest)

All pictures below are the game itself:

![Inside a barrel at Uluwatu](docs/images/barrel.jpg)

| | |
|---|---|
| ![A raft in the rapids of the Citarik](docs/images/citarik.jpg) | ![Rain in the Asahan gorge](docs/images/asahan.jpg) |
| ![Sunset at Kuta](docs/images/kuta.jpg) | ![The giant wave of the fantasy mode](docs/images/megawave.jpg) |
| ![An orangutan watching from a log in the Kapuas swamp](docs/images/orangutan.jpg) | ![A saltwater crocodile in the Mamberamo](docs/images/crocodile.jpg) |

## What is in it

- **19 arenas**: six surf breaks, six rivers and swamps, five city waters, two lakes. The city, flood and tsunami
  arenas are invented places and say so.
- **13 modes**: free surf, championship, trick battle, races, time attack, rescue, clean the river, expedition, flood
  rush, tsunami evacuation, and the arcade giant waves. A tsunami is something to get away from here, never to surf.
- **17 craft**, from shortboard and raft to traditional canoe and inner tube, with upgrades that give and take.
- **Two ways to handle them**: Arcade, and Simulation where balance and timing are yours.
- **Life around the water**: sharks, manta rays, dolphins, turtles, crocodiles, orangutans, hornbills, fishing boats,
  jet skis, canoes and bamboo rafts. River villages welcome you, mend your boat and wave you off.
- **Male and female characters**, equal in every number, with batik *megamendung* sleeves, skin and hair to choose,
  and a sport hijab.
- **A story**, daily challenges, challenge codes to share, ghosts of your best run, replays and a photo mode.
- **Music and sound made by the game itself** as it runs, with a theme for each region.
- Indonesian and English. Keyboard, gamepad and touch.

## Download

Free, for every system, from the **[latest release](https://github.com/SyubadubinStudios/Indo.Wild.Water/releases/latest)**:

| System | File | Then |
|---|---|---|
| Windows 10 or 11, 64 bit | `…-windows-x64-setup.exe` | Run it. No administrator needed. If SmartScreen objects: *More info*, *Run anyway* |
| macOS 14 or later | `…-macos-arm64.dmg` (Apple silicon), `…-macos-x64.dmg` (Intel) | Drag the game to Applications. The first time: *System Settings, Privacy & Security, Open Anyway* |
| Ubuntu 24.04, Debian 13 or later | `…-linux-x64.deb` | `sudo apt install ./IndoWildWater-*.deb` |
| Other Linux | `…-linux-x64.AppImage` | `chmod +x` it and start it. Needs glibc 2.39 (Fedora 40, Mint 22) and a Vulkan driver |
| Android 8 or later | `…-android.apk` | Open it and allow the installation |

The warnings appear because the packages are not signed with a paid certificate and do not come from a store. An old
laptop is enough for quality *Low*. On Android the game wants a recent, fast phone: on a tablet with a Kirin 710,
a chip from 2018, it runs, but too slowly to enjoy. What was tried on which machine is in [Progress.md](Progress.md).

## Run it from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), nothing else. The engine comes from NuGet.

```bash
dotnet run --project src/IndoWildWater.Desktop -c Release
```

## Controls

| | Keyboard | Gamepad |
|---|---|---|
| Steer | A D or ← → | Left stick |
| Paddle, pump / brake, stall | W S or ↑ ↓ | Triggers |
| Stand up, launch, throw the rope | Space | A |
| Crouch, brace, roll up | Shift | B or LB |
| Lean, flip in the air | Q E | Right stick |
| Adrenaline boost | F | X or RB |
| Camera, photo mode, pause | C, P, Esc | Y, Select, Start |

## Documentation

| | English | Bahasa Indonesia |
|---|---|---|
| How to play | [playing.md](docs/en/playing.md) | [bermain.md](docs/id/bermain.md) |
| Build, test, package | [building.md](docs/en/building.md) | [membangun.md](docs/id/membangun.md) |
| How the code is organised | [architecture.md](docs/en/architecture.md) | [arsitektur.md](docs/id/arsitektur.md) |
| Models, textures, pictures | [assets.md](docs/en/assets.md) | [aset.md](docs/id/aset.md) |
| Pictures for social media | [marketing](docs/marketing/README.md) | [marketing](docs/marketing/README.md) |

[PLAN.md](PLAN.md) says what comes next, [Progress.md](Progress.md) what has been done and how far it was checked.

## Credits

**Dibuat oleh Ariana Mischa Fadhila dan Raihanna Feyza Jasmine dari Syubadubin Studios**
(Made by Ariana Mischa Fadhila and Raihanna Feyza Jasmine of Syubadubin Studios.)

3D engine: [Three.Net](https://github.com/DotNetVibeCoderz/Vibe_Graphics/tree/main/ThreeNet). Interface: Avalonia UI.
Models: Blender, with people and four animals sculpted by Rodin. Artwork and texture sources: GPT Image. Fonts: Unbounded and
Plus Jakarta Sans. Licence: [MIT](LICENSE).

Don't copy what you see in the game. Wear a life vest and go with a guide.
