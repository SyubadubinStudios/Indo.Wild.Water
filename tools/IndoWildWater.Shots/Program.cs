using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Profile;
using IndoWildWater.Core.Water;
using IndoWildWater.Game;
using IndoWildWater.Game.Stages;
using ThreeNet;

// Renders arenas without a window, for the arena cards, the documentation and for looking at a change.
//
//   IndoWildWater.Shots out=folder arena=uluwatu,citarik at=20 quality=High size=1600x900 camera=Chase cut=0 craft=raft time=Sunset weather=Clear bench=60
//
// focus=Village|Animal|Orangutan|Crocodile|Rival|canoe|Shark|Manta|... paddles up to the first one it finds and takes its portrait.

Dictionary<string, string> options = args.Select(a => a.Split('=', 2)).Where(a => a.Length == 2).ToDictionary(a => a[0], a => a[1], StringComparer.OrdinalIgnoreCase);
string folder = options.GetValueOrDefault("out", "shots");
Directory.CreateDirectory(folder);
QualityLevel level = Enum.Parse<QualityLevel>(options.GetValueOrDefault("quality", "High"), true);
int[] size = [.. options.GetValueOrDefault("size", "1600x900").Split('x').Select(int.Parse)];
float[] times = [.. options.GetValueOrDefault("at", "20").Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture))];
int bench = int.Parse(options.GetValueOrDefault("bench", "0"), CultureInfo.InvariantCulture);
string wanted = options.GetValueOrDefault("arena", "all");
FolderAssets assets = FolderAssets.Locate();
Quality quality = Quality.Of(level);

foreach (ArenaDefinition arena in ArenaCatalog.All.Where(a => wanted == "all" || wanted.Split(',').Contains(a.Id)))
{
    Stopwatch watch = Stopwatch.StartNew();
    RunSetup setup = new()
    {
        Arena = arena.Id,
        Mode = options.TryGetValue("mode", out string? mode) ? Enum.Parse<GameMode>(mode, true) : arena.Modes[0],
        Craft = options.GetValueOrDefault("craft", arena.DefaultCraft),
        Time = options.TryGetValue("time", out string? time) ? Enum.Parse<TimeOfDay>(time, true) : null,
        Weather = options.TryGetValue("weather", out string? weather) ? Enum.Parse<Weather>(weather, true) : null,
    };
    PlayerLook look = options.GetValueOrDefault("who", "nadia") == "bima" ? PlayerLook.Bima : PlayerLook.Nadia;
    using GameSession session = GameSession.Start(setup, new StageOptions(assets, quality, look));
    long built = watch.ElapsedMilliseconds;
    using Renderer renderer = Renderer.CreateOffscreen(quality.Renderer(session.Stage.Air) with { Width = size[0], Height = size[1] });
    session.Stage.Attach(renderer);
    session.Stage.Mode = Enum.Parse<CameraMode>(options.GetValueOrDefault("camera", "Chase"), true);
    if (options.TryGetValue("cut", out string? cut))
    {
        session.Stage.Hold(int.Parse(cut, CultureInfo.InvariantCulture));
    }

    Func<Run, PlayerInput> Drive = new Autopilot(session.Run).Drive;

    float clock = 0f;
    float aspect = size[0] / (float)size[1];
    foreach (float at in times)
    {
        session.Skip(MathF.Max(at - clock - 1.2f, 0f), Drive);
        for (int i = 0; i < 72; i++)
        {
            session.Update(Run.FixedStep, Drive(session.Run), aspect);
        }

        clock = at;
        if (options.TryGetValue("focus", out string? focus))
        {
            Portrait(session, Drive, focus, aspect);
        }

        renderer.Render(session.Stage.Scene, session.Stage.Camera);
        renderer.Render(session.Stage.Scene, session.Stage.Camera);
        string file = Path.Combine(folder, $"{arena.Id}{(times.Length > 1 ? "-" + at.ToString(CultureInfo.InvariantCulture) : "")}{options.GetValueOrDefault("suffix", "")}.png");
        PngFile.Save(file, renderer.ReadPixels(), size[0], size[1]);
        FrameStats stats = renderer.Stats;
        string state = session.Run is SurfRun surf ? $"{surf.Rider.State} phase={surf.Rider.Phase:0.00} index={surf.Rider.Index:0.0} barrel={surf.Rider.InBarrel} t={surf.Rider.StateTime:0.0}" : $"s={((RiverRun)session.Run).Craft.Spot.S:0}";
        Console.WriteLine($"{arena.Id,-13} t={at,-5} built={built}ms draws={stats.DrawCalls} tris={stats.Triangles / 1000}k nodes={stats.VisibleNodes}/{stats.VisibleNodes + stats.CulledNodes} cpu={stats.CpuTimeMs:0.0}ms {state}");
    }

    if (bench > 0)
    {
        byte[] pixels = new byte[size[0] * size[1] * 4];
        double simulate = 0, draw = 0;
        for (int i = 0; i < bench; i++)
        {
            long start = Stopwatch.GetTimestamp();
            session.Update(Run.FixedStep, Drive(session.Run), aspect);
            simulate += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            start = Stopwatch.GetTimestamp();
            renderer.Render(session.Stage.Scene, session.Stage.Camera);
            renderer.ReadPixels(pixels);
            draw += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        Console.WriteLine($"{arena.Id,-13} {level} {size[0]}x{size[1]}: update {simulate / bench:0.00} ms, draw+readback {draw / bench:0.0} ms, gpu {renderer.Stats.GpuTimeMs:0.0} ms -> {1000.0 / ((simulate + draw) / bench):0} fps");
    }
}

static void Portrait(GameSession session, Func<Run, PlayerInput> drive, string focus, float aspect)
{
    // Picked once, so that paddling past it does not change the subject.
    float start = (session.Run as RiverRun)?.Craft.Spot.S ?? 0f;
    Func<(float S, float L)>? found = null;
    bool ape = focus.Equals("Orangutan", StringComparison.OrdinalIgnoreCase);
    (float S, float L) Where(RiverRun river)
    {
        found ??= focus.Equals("Crocodile", StringComparison.OrdinalIgnoreCase)
            ? river.Crocodiles.Where(c => c.S > start).Select<Crocodile, Func<(float, float)>>(c => () => (c.S, c.L)).First()
            : Enum.TryParse(ape ? "Animal" : focus, true, out PickupKind kind)
                ? river.Pickups.Where(p => p.Kind == kind && p.S > start && !(ape && p.Variant == 1)).Select<Pickup, Func<(float, float)>>(p => () => (p.S, p.L)).First()
                : river.Floaters.Where(f => f.Model == focus && f.S > start).Select<Floater, Func<(float, float)>>(f => () => (f.S, f.L)).First();
        return found();
    }

    Vector3 At()
    {
        if (session.Run is SurfRun surf)
        {
            return surf.Life.Creatures.First(c => c.Kind.ToString().Equals(focus, StringComparison.OrdinalIgnoreCase)).Position;
        }

        RiverRun river = (RiverRun)session.Run;
        if (focus.Equals("Rival", StringComparison.OrdinalIgnoreCase))
        {
            return river.Rivals[0].Craft.Position;
        }

        if (focus.Equals("Bank", StringComparison.OrdinalIgnoreCase))
        {
            float s0 = river.Craft.Spot.S + 2f;
            return river.Course.ToWorld(s0, river.Course.HalfWidthAt(s0)) with { Y = river.Course.LevelAt(s0) };
        }

        (float s, float l) = Where(river);
        return river.Course.ToWorld(s, l) with { Y = river.Course.HeightAt(s, l) };
    }

    if (session.Run is RiverRun boat && !focus.Equals("Bank", StringComparison.OrdinalIgnoreCase))
    {
        bool rival = focus.Equals("Rival", StringComparison.OrdinalIgnoreCase);
        bool Far() => Vector3.Distance(At(), boat.PlayerPosition) > 16f && (rival || MathF.Abs(Where(boat).S - boat.Craft.Spot.S) > 10f);
        for (int i = 0; i < 60 * 240 && boat.Phase != RunPhase.Finished && Far(); i += 6)
        {
            session.Skip(0.1f, drive);
        }

        for (int i = 0; i < 30; i++)
        {
            session.Update(Run.FixedStep, drive(session.Run), aspect);
        }
    }

    Vector3 target = At();
    Vector3 away = session.Run is SurfRun ? new Vector3(-3f, 2.6f, 5f) : Vector3.Normalize((session.Run.PlayerPosition - target) with { Y = 0f }) * 8.5f + new Vector3(0f, 2.4f, 0f);
    session.Stage.Camera.Position = target + away;
    session.Stage.Camera.LookAt(target + new Vector3(0f, 0.7f, 0f));
}
