using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Profile;
using IndoWildWater.Core.Water;
using IndoWildWater.Game.Actors;
using IndoWildWater.Game.Rendering;
using ThreeNet;
using ThreeNet.Effects;

namespace IndoWildWater.Game.Stages;

/// <summary>A river, canal, flooded street or lake, with everything that lives on it and beside it.</summary>
public sealed class RiverStage : Stage
{
    private sealed class Boat
    {
        public required RiverCraft Craft { get; init; }

        public required Node Hull { get; init; }

        public required Avatar[] Crew { get; init; }

        public required Node?[] Paddles { get; init; }

        public float Wake { get; set; }

        public float Lean { get; set; }
    }

    private readonly RiverRun _run;
    private readonly RiverCourse _course;
    private readonly FlowSurface? _river;
    private readonly OceanSurface? _lake;
    private readonly Boat _player;
    private readonly List<Boat> _rivals = [];
    private readonly List<(Floater Floater, Node Node)> _floaters = [];
    private readonly List<(Pickup Pickup, Node Node, Avatar? Person)> _pickups = [];
    private readonly List<(Crocodile Crocodile, Node Node)> _crocodiles = [];
    private readonly List<(Avatar Person, Vector3 At, float Heading, float S)> _villagers = [];
    private readonly List<(Node Node, float S, float Phase)> _birds = [];
    private readonly List<Avatar> _rescued = [];
    private readonly Node? _ghost;
    private readonly Node _rope;
    private readonly Node? _surge;
    private Material? _gateDone;
    private Vector3 _heading = Vector3.UnitZ;
    private float _mistDebt;
    private bool _over;

    public RiverStage(RiverRun run, StageOptions options)
        : base(run, options)
    {
        _run = run;
        _course = run.Course;
        Quality quality = options.Quality;
        if (run.Lake is { } lake)
        {
            Vector3 middle = _course.CenterAt(_course.Length / 2f);
            Models.WaterLevel = middle.Y;
            _lake = new OceanSurface(Scene, lake, 1100f, quality.OceanSegments, quality.InteractionCells, WaterArt.Detail(Scene, options.Assets, quality.Anisotropy), quality.Lean) { Style = Water, BottomDepth = 22f };
            Models.Refresh();
        }
        else
        {
            RiverSection[] sections = new RiverSection[_course.Rows];
            for (int i = 0; i < sections.Length; i++)
            {
                float s = i * RiverCourse.Spacing;
                sections[i] = new RiverSection(_course.CenterAt(s), _course.TangentAt(s), _course.HalfWidthAt(s));
            }

            _river = new FlowSurface(Scene, sections, RiverCourse.Spacing, (row, across) => _course.Cell(row, across),
                quality.RiverSubdivision, quality.Level == QualityLevel.Low ? 16 : 24, quality.InteractionCells, WaterArt.Detail(Scene, options.Assets, quality.Anisotropy), quality.Lean)
            { Style = Water, Bed = WaterArt.Bed(run.Arena.Look) };
        }

        GroundLook look = GroundLook.Of(run.Arena);
        Material ground = Terrain.CreateMaterial(Scene, look, Air, quality, swash: false, woods: run.Arena.Scenery is Scenery.Jungle or Scenery.Village or Scenery.Swamp or Scenery.LakeShore);
        Terrain.BuildBanks(Scene, _course, ground, look);
        Terrain.BuildIslands(Scene, _course, ground, look);
        BuildSurroundings(ground, quality);
        BuildScenery(quality);

        _player = Launch(run.Craft, options.Look, false, run.Spec.Class == CraftClass.Raft ? 21 : 0);
        foreach (Rival rival in run.Rivals)
        {
            _rivals.Add(Launch(rival.Craft, Looks.Athlete(rival.Look + 40, rival.Female), true, rival.Look * 5));
        }

        foreach (Floater floater in run.Floaters)
        {
            _floaters.Add((floater, Float(floater)));
        }

        foreach (Pickup pickup in run.Pickups)
        {
            _pickups.Add(Show(pickup));
        }

        foreach (Crocodile crocodile in run.Crocodiles)
        {
            _crocodiles.Add((crocodile, Models.Place("crocodile", kind: PropKind.Fish)));
        }

        if (options.Ghost is { } track)
        {
            _ghost = CraftNode(CraftCatalog.Get(track.Craft), options.Look, 0.38f);
        }

        _rope = Models.Place("plank", material: Models.Painted(new Dictionary<string, Vector3> { ["wood_light"] = new(250, 200, 70), ["wood"] = new(250, 200, 70), ["wood_dark"] = new(250, 200, 70) }));
        _rope.Visible = false;
        if (run.HasSurge)
        {
            _surge = Scene.CreateNode(name: "surge");
        }
    }

    // ------------------------------------------------------------- building

    private static float HeadingOf(Vector2 tangent) => MathF.Atan2(tangent.X, tangent.Y);

    private Vector3 OnGround(float s, float l) => _course.ToWorld(s, l) with { Y = _course.GroundAt(s, l) };

    private void BuildSurroundings(Material ground, Quality quality)
    {
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        for (float s = 0f; s < _course.Length; s += 20f)
        {
            Vector3 p = _course.CenterAt(s);
            low = Vector3.Min(low, p);
            high = Vector3.Max(high, p);
        }

        Vector3 middle = (low + high) / 2f;
        float radius = ((high - low) with { Y = 0f }).Length() * 0.62f;
        float tall = _run.Arena.Scenery switch
        {
            Scenery.Jungle => 300f,
            Scenery.LakeShore => 340f,
            Scenery.Village => 260f,
            Scenery.Swamp => 45f,
            Scenery.FutureCity => 110f,
            _ => 60f,
        };
        Terrain.BuildHorizon(Scene, ground, middle with { Y = low.Y }, radius + 330f, tall, _run.Seed);
        if (_run.Arena.Scenery is not (Scenery.City or Scenery.FloodedCity or Scenery.PortTown or Scenery.FutureCity))
        {
            return;
        }

        // A skyline: the same few towers, in the haze, all the way round.
        Scatter skyline = new(Models, 260f);
        Random random = new(_run.Seed + 5);
        int count = (int)(130 * quality.Density) + 30;
        for (int i = 0; i < count; i++)
        {
            float a = random.NextSingle() * MathF.Tau;
            float r = radius + 60f + (random.NextSingle() * 300f);
            Vector3 at = middle + new Vector3(MathF.Cos(a) * r, 0f, MathF.Sin(a) * r);
            RiverSpot near = _course.LocateAnywhere(at.X, at.Z);
            if (MathF.Abs(near.L) < near.HalfWidth + 60f)
            {
                continue;
            }

            string model = _run.Arena.Scenery switch
            {
                Scenery.FutureCity => i % 2 == 0 ? "future_a" : "future_b",
                Scenery.PortTown => i % 5 == 0 ? "tower_a" : i % 2 == 0 ? "ruko_a" : "ruko_b",
                _ => i % 2 == 0 ? "tower_a" : "tower_b",
            };
            skyline.Add(model, at with { Y = low.Y }, (random.Next(4) * MathF.PI / 2f) + 0.1f, 0.9f + (random.NextSingle() * 0.7f));
        }

        skyline.Build(_ => float.PositiveInfinity, _ => false);
    }

    private void BuildScenery(Quality quality)
    {
        Scatter scatter = new(Models);
        Random random = new(_run.Seed + 31);
        float R() => random.NextSingle();
        float length = _course.Length;

        foreach (Rock rock in _course.Rocks)
        {
            string model = rock.Variant switch { 0 => "rock_a", 1 => "rock_b", 2 => "rock_c", _ => "rock_d" };
            Vector3 at = _course.ToWorld(rock.S, rock.L);
            scatter.Add(model, at with { Y = _course.LevelAt(rock.S) - (rock.Radius * 0.35f) }, rock.S, rock.Radius * 1.12f);
        }

        foreach (Drop drop in _course.Drops)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                if (_course.Shape.Bank is BankKind.Canal or BankKind.Street or BankKind.Terrace)
                {
                    continue;
                }

                for (int i = 0; i < 4; i++)
                {
                    float s = drop.At + (i * 1.9f) - 2.5f;
                    scatter.Add(i % 2 == 0 ? "rock_b" : "rock_d", OnGround(s, side * (_course.HalfWidthAt(s) + 0.2f + (R() * 1.2f))) - new Vector3(0f, 0.4f, 0f), R() * 6f, 1.1f + (R() * 1.3f));
                }
            }
        }

        foreach (Island island in _course.Islands)
        {
            int plants = (int)(island.HalfLength * 0.9f);
            for (int i = 0; i < plants; i++)
            {
                float s = island.S + (((R() * 2f) - 1f) * island.HalfLength * 0.72f);
                float l = island.L + (((R() * 2f) - 1f) * island.HalfWidth * 0.5f);
                if (island.Distance(s, l) > 0.75f)
                {
                    continue;
                }

                string model = _run.Arena.Scenery switch
                {
                    Scenery.Swamp => i % 2 == 0 ? "mangrove_a" : "mangrove_b",
                    Scenery.City or Scenery.FloodedCity or Scenery.PortTown => i % 3 == 0 ? "car_a" : "crate",
                    _ => i % 4 == 0 ? "tree_c" : i % 4 == 1 ? "fern" : i % 4 == 2 ? "reeds" : "rock_c",
                };
                bool plant = model is not ("car_a" or "crate" or "rock_c");
                scatter.Add(model, OnGround(s, l), R() * MathF.Tau, model is "tree_c" ? 0.7f : 0.9f + (R() * 0.4f), plant ? PropKind.Plant : PropKind.Solid);
            }
        }

        switch (_run.Arena.Scenery)
        {
            case Scenery.City or Scenery.FloodedCity or Scenery.PortTown:
                Streets(scatter, random, quality);
                break;
            case Scenery.FutureCity:
                Future(scatter, random, quality);
                break;
            default:
                Wild(scatter, random, quality);
                break;
        }

        Villages(scatter);
        Bridges(scatter);

        // The start and the finish.
        foreach (float s in (ReadOnlySpan<float>)[18f, _run.FinishAt])
        {
            float heading = HeadingOf(_course.TangentAt(s));
            float half = MathF.Min(_course.HalfWidthAt(s), 16f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 post = _run.Lake is not null ? _course.ToWorld(s, side * half) : OnGround(s, side * (half + 1.4f));
                for (int i = 0; i < 3; i++)
                {
                    scatter.Add("flagpost", post + new Vector3(_course.TangentAt(s).X, 0f, _course.TangentAt(s).Y) * (i * 2.4f), heading, 1.5f);
                }
            }
        }

        scatter.Build(
            model => model switch
            {
                "tower_a" or "tower_b" or "future_a" or "future_b" or "cliff" or "cliff_dark" => float.PositiveInfinity,
                "fern" or "reeds" or "crate" or "bottle" or "bush_a" or "bush_b" => quality.DrawDistance * 0.5f,
                "jungle_a" or "jungle_b" => quality.DrawDistance * 2.4f,
                "tree_a" or "tree_b" or "betang" or "bridge_hanging" or "bridge_road" or "ruko_a" or "ruko_b" => quality.DrawDistance * 1.6f,
                _ => quality.DrawDistance,
            },
            model => model is not ("fern" or "reeds" or "bush_a" or "bush_b" or "jungle_a" or "jungle_b" or "tower_a" or "tower_b" or "future_a" or "future_b"));

        int birds = _run.Arena.Scenery is Scenery.Jungle or Scenery.Swamp or Scenery.LakeShore or Scenery.Village ? 6 : 2;
        for (int i = 0; i < birds; i++)
        {
            Node bird = Models.Place("hornbill", scale: 0.9f, kind: PropKind.Wings);
            bird.CastShadow = false;
            _birds.Add((bird, length * (i + 0.5f) / birds, i * 2.1f));
        }

        void Wild(Scatter into, Random dice, Quality q)
        {
            Scenery scenery = _run.Arena.Scenery;
            float spacing = (scenery switch { Scenery.Jungle => 1.05f, Scenery.Swamp => 1.25f, Scenery.LakeShore => 1.7f, _ => 1.9f }) / q.Density;
            for (float s = 4f; s < length - 4f; s += spacing)
            {
                float side = dice.Next(2) == 0 ? -1f : 1f;
                float d = 1.2f + (MathF.Pow(dice.NextSingle(), 1.9f) * (scenery == Scenery.LakeShore ? 90f : 62f));
                float half = _course.HalfWidthAt(s);
                float pick = dice.NextSingle();
                (string model, float scale) = scenery switch
                {
                    Scenery.Swamp when d < 9f => (pick < 0.44f ? "mangrove_a" : pick < 0.86f ? "mangrove_b" : "reeds", 1f),
                    Scenery.Swamp => (pick < 0.4f ? "tree_a" : pick < 0.6f ? "tree_c" : pick < 0.8f ? "mangrove_a" : "fern", 1f),
                    Scenery.Village when d < 6f => (pick < 0.34f ? "reeds" : pick < 0.56f ? "banana" : pick < 0.78f ? "bamboo" : "fern", 1f),
                    Scenery.Village => (pick < 0.26f ? "palm_a" : pick < 0.42f ? "palm_c" : pick < 0.62f ? "bamboo" : pick < 0.76f ? "banana" : pick < 0.9f ? "tree_c" : "tree_d", 1f),
                    Scenery.LakeShore when d < 8f => (pick < 0.5f ? "reeds" : pick < 0.75f ? "rock_a" : "fern", 1f),
                    Scenery.LakeShore => (pick < 0.35f ? "tree_c" : pick < 0.65f ? "tree_d" : pick < 0.8f ? "palm_b" : "tree_a", 1f),
                    _ when d < 5f => (pick < 0.36f ? "fern" : pick < 0.5f ? "banana" : pick < 0.68f ? "rock_c" : pick < 0.82f ? "reeds" : "tree_c", 0.95f),
                    _ => (pick < 0.32f ? "tree_a" : pick < 0.56f ? "tree_b" : pick < 0.72f ? "tree_c" : pick < 0.84f ? "tree_d" : pick < 0.92f ? "palm_b" : "fern", 1f),
                };
                Vector3 at = Safe(s, side * (half + d + (model.StartsWith("tree", StringComparison.Ordinal) ? 2.5f : 0f)));
                if (float.IsNaN(at.X))
                {
                    continue;
                }

                into.Add(model, at - new Vector3(0f, 0.12f, 0f), dice.NextSingle() * MathF.Tau, scale * (0.8f + (dice.NextSingle() * 0.45f)), model.StartsWith("rock", StringComparison.Ordinal) ? PropKind.Solid : PropKind.Plant);
            }

            // The forest behind, in pieces big enough that a few hundred metres of it cost little.
            (float near, float step) = scenery switch { Scenery.Jungle => (11f, 11f), Scenery.Swamp => (10f, 12f), Scenery.LakeShore => (58f, 19f), _ => (19f, 15f) };
            for (int row = 0; row < (scenery == Scenery.Jungle ? 2 : 1); row++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    for (float s = 8f; s < length - 8f; s += step * (1f + (0.3f * dice.NextSingle())))
                    {
                        Vector3 at = Safe(s, side * (_course.HalfWidthAt(s) + near + (row * 21f) + (dice.NextSingle() * 7f)));
                        if (!float.IsNaN(at.X))
                        {
                            into.Add(dice.Next(2) == 0 ? "jungle_a" : "jungle_b", at - new Vector3(0f, 1f, 0f), HeadingOf(_course.TangentAt(s)) + (side * MathF.PI / 2f) + ((dice.NextSingle() - 0.5f) * 0.5f), 0.9f + (dice.NextSingle() * 0.35f), PropKind.Plant);
                        }
                    }
                }
            }

            // Boulders the river has washed out of its banks, half in the water.
            if (scenery is Scenery.Jungle or Scenery.Village or Scenery.LakeShore)
            {
                float every = scenery switch { Scenery.Jungle => 3.4f, Scenery.Village => 4.5f, _ => 9f };
                for (int side = -1; side <= 1; side += 2)
                {
                    for (float s = 6f; s < length - 6f; s += every * (0.4f + (1.4f * dice.NextSingle())) / MathF.Sqrt(q.Density))
                    {
                        float size = 0.7f + (MathF.Pow(dice.NextSingle(), 2.2f) * (scenery == Scenery.LakeShore ? 1.4f : 2.4f));
                        Vector3 at = Safe(s, side * (_course.HalfWidthAt(s) + (size * 0.55f) + (dice.NextSingle() * 1.6f)));
                        if (!float.IsNaN(at.X))
                        {
                            string model = dice.Next(4) switch { 0 => "rock_a", 1 => "rock_b", 2 => "rock_c", _ => "rock_d" };
                            into.Add(model, at with { Y = MathF.Min(at.Y, _course.LevelAt(s) + 0.6f) - (size * 0.2f) }, dice.NextSingle() * MathF.Tau, size);
                        }
                    }
                }
            }

            // Undergrowth where the bank meets the grass.
            for (int side = -1; side <= 1; side += 2)
            {
                for (float s = 5f; s < length - 5f; s += (scenery switch { Scenery.LakeShore => 5f, Scenery.Jungle => 1.7f, _ => 2f }) / q.Density * (0.6f + (0.8f * dice.NextSingle())))
                {
                    float d = 1.5f + (dice.NextSingle() * dice.NextSingle() * 11f);
                    Vector3 at = Safe(s, side * (_course.HalfWidthAt(s) + d));
                    if (!float.IsNaN(at.X))
                    {
                        into.Add(dice.Next(2) == 0 ? "bush_a" : "bush_b", at - new Vector3(0f, 0.15f, 0f), dice.NextSingle() * MathF.Tau, 0.75f + (dice.NextSingle() * 0.75f), PropKind.Plant);
                    }
                }
            }

            if (_course.Shape.Bank == BankKind.Gorge)
            {
                for (float s = 40f; s < length - 40f; s += 38f + (dice.NextSingle() * 30f))
                {
                    float side = dice.Next(2) == 0 ? -1f : 1f;
                    Vector3 at = Safe(s, side * (_course.HalfWidthAt(s) + 13f + (dice.NextSingle() * 5f)));
                    if (!float.IsNaN(at.X))
                    {
                        // Cliff models face -y in Blender, which is +z here: turn them to the river.
                        into.Add("cliff_dark", at with { Y = _course.LevelAt(s) - 1.5f }, HeadingOf(_course.TangentAt(s)) + (side * MathF.PI / 2f), 0.62f + (dice.NextSingle() * 0.3f), PropKind.Overgrown, stretch: new Vector3(0.8f, 1.1f, 0.7f));
                    }
                }
            }

            if (scenery is Scenery.Village or Scenery.Swamp or Scenery.LakeShore)
            {
                for (float s = 90f; s < length - 90f; s += 70f + (dice.NextSingle() * 90f))
                {
                    float side = dice.Next(2) == 0 ? -1f : 1f;
                    float d = scenery == Scenery.Swamp ? 4.5f : 9f + (dice.NextSingle() * 12f);
                    Vector3 at = Safe(s, side * (_course.HalfWidthAt(s) + d));
                    if (!float.IsNaN(at.X))
                    {
                        into.Add(dice.Next(3) == 0 ? "house_d" : dice.Next(2) == 0 ? "stilt_a" : "stilt_b", at, HeadingOf(_course.TangentAt(s)) + (side * MathF.PI / 2f), 0.95f);
                    }
                }
            }
        }

        void Streets(Scatter into, Random dice, Quality q)
        {
            bool port = _run.Arena.Scenery == Scenery.PortTown;
            float edge = _course.Shape.Bank == BankKind.Canal ? 5.6f : 5.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                float s = 6f;
                while (s < length - 8f)
                {
                    float pick = dice.NextSingle();
                    string model = port
                        ? pick < 0.36f ? "ruko_a" : pick < 0.6f ? "ruko_b" : pick < 0.8f ? "house_e" : "house_d"
                        : pick < 0.2f ? "ruko_a" : pick < 0.4f ? "ruko_b" : pick < 0.56f ? "house_a" : pick < 0.72f ? "house_b" : pick < 0.86f ? "house_c" : "house_e";
                    float room = model.StartsWith("ruko", StringComparison.Ordinal) ? 6.4f : 7.4f;
                    Vector3 at = Safe(s, side * (_course.HalfWidthAt(s) + edge + (dice.NextSingle() * 1.4f)));
                    if (!float.IsNaN(at.X))
                    {
                        into.Add(model, at - new Vector3(0f, 0.25f, 0f), HeadingOf(_course.TangentAt(s)) + (side * MathF.PI / 2f) + ((dice.NextSingle() - 0.5f) * 0.06f), 0.96f + (dice.NextSingle() * 0.12f));
                        if (dice.NextSingle() < 0.35f * q.Density)
                        {
                            Vector3 behind = Safe(s, side * (_course.HalfWidthAt(s) + edge + 15f));
                            if (!float.IsNaN(behind.X))
                            {
                                into.Add(dice.Next(3) == 0 ? "tower_a" : "house_c", behind, HeadingOf(_course.TangentAt(s)), 0.9f);
                            }
                        }
                    }

                    s += room + (dice.NextSingle() * 1.6f);
                }

                for (float at = 14f; at < length - 14f; at += (16f + (dice.NextSingle() * 22f)) / q.Density)
                {
                    float pick = dice.NextSingle();
                    string model = pick < 0.2f ? "angkot" : pick < 0.38f ? "motorbike" : pick < 0.5f ? "warung" : pick < 0.62f ? "bakso" : pick < 0.76f ? "crate" : pick < 0.88f ? "drum" : "tree_d";
                    Vector3 spot = Safe(at, side * (_course.HalfWidthAt(at) + 1.9f));
                    if (!float.IsNaN(spot.X) && model != "warung")
                    {
                        into.Add(model, spot, HeadingOf(_course.TangentAt(at)) + (dice.Next(2) * MathF.PI), model == "tree_d" ? 0.6f : 1f, model == "tree_d" ? PropKind.Plant : PropKind.Solid);
                    }
                }
            }
        }

        void Future(Scatter into, Random dice, Quality q)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (float s = 10f; s < length - 10f; s += 13f + (dice.NextSingle() * 12f))
                {
                    float pick = dice.NextSingle();
                    float d = pick < 0.45f ? 24f + (dice.NextSingle() * 14f) : 5.2f;
                    Vector3 at = Safe(s, side * (_course.HalfWidthAt(s) + d));
                    if (!float.IsNaN(at.X))
                    {
                        string model = pick < 0.22f ? "future_a" : pick < 0.45f ? "future_b" : pick < 0.75f ? "palm_c" : "tree_d";
                        into.Add(model, at, dice.NextSingle() * 0.3f, pick < 0.45f ? 0.8f + (dice.NextSingle() * 0.4f) : 0.8f, pick < 0.45f ? PropKind.Solid : PropKind.Plant);
                    }
                }
            }
        }

        void Villages(Scatter into)
        {
            int index = 0;
            foreach (Pickup village in _run.Pickups.Where(p => p.Kind == PickupKind.Village))
            {
                float side = MathF.Sign(village.L);
                float half = _course.HalfWidthAt(village.S);
                float toRiver = HeadingOf(_course.TangentAt(village.S)) + (side * MathF.PI / 2f);
                Vector3 dock = _course.ToWorld(village.S, side * (half - 0.6f)) with { Y = _course.LevelAt(village.S) - 0.12f };
                into.Add("landing", dock, toRiver);
                bool papua = _run.Arena.Music == MusicTheme.Papua;
                for (int i = 0; i < (papua ? 4 : 1); i++)
                {
                    float s = village.S + (papua ? (i - 1.5f) * 8.5f : 0f);
                    float back = papua ? 9f + ((i % 2) * 6f) : 11f;
                    Vector3 at = Safe(s, side * (half + back));
                    if (!float.IsNaN(at.X))
                    {
                        into.Add(papua ? "honai" : "betang", at, toRiver, 1f);
                    }
                }

                for (int i = 0; i < 4; i++)
                {
                    bool female = (i + index) % 2 == 0;
                    Avatar person = Person(Looks.Villager((index * 7) + i, female), false, false, true);
                    float s = village.S + ((i - 1.5f) * 1.35f);
                    Vector3 at = i < 3 ? dock + new Vector3(MathF.Cos(toRiver) * ((i - 1f) * 1.5f), 0.65f, -MathF.Sin(toRiver) * ((i - 1f) * 1.5f)) : OnGround(s + 3f, side * (half + 4f));
                    _villagers.Add((person, at, toRiver + ((i - 1f) * 0.25f), village.S));
                }

                index++;
            }
        }

        void Bridges(Scatter into)
        {
            if (_run.Lake is not null)
            {
                return;
            }

            bool city = _run.Arena.Scenery is Scenery.City or Scenery.FloodedCity or Scenery.PortTown or Scenery.FutureCity;
            for (float s = length * 0.3f; s < length - 120f; s += length * 0.27f)
            {
                float at = s;
                while (_course.Drops.Any(d => MathF.Abs(d.At - at) < 26f) || _course.Islands.Any(i => MathF.Abs(i.S - at) < i.HalfLength + 8f))
                {
                    at += 9f;
                }

                float half = _course.HalfWidthAt(at);
                float reach = half + (city ? 5f : 7f);
                float span = city ? 15f : 17f;
                into.Add(city ? "bridge_road" : "bridge_hanging", _course.CenterAt(at) + new Vector3(0f, city ? -0.4f : 0.9f, 0f), HeadingOf(_course.TangentAt(at)), 1f, stretch: new Vector3(reach / span, 1f, 1f));
            }
        }
    }

    /// <summary>A spot on the ground, or NaN when a bend of the river already uses it.</summary>
    private Vector3 Safe(float s, float l)
    {
        Vector3 at = _course.ToWorld(s, l);
        RiverSpot spot = _course.LocateAnywhere(at.X, at.Z);
        return MathF.Abs(spot.L) < spot.HalfWidth + 1f || spot.S < 1f || spot.S > _course.Length - 1f
            ? new Vector3(float.NaN)
            : at with { Y = _course.GroundAt(spot.S, spot.L) - Sunk(spot) };
    }

    /// <summary>On a steep wall the downhill side of a trunk would hang in the air.</summary>
    private float Sunk(RiverSpot spot) =>
        Math.Clamp((MathF.Abs(_course.GroundAt(spot.S, spot.L + 1f) - _course.GroundAt(spot.S, spot.L - 1f)) - 0.5f) * 0.45f, 0f, 1.6f);

    private Boat Launch(RiverCraft craft, PlayerLook look, bool lite, int crew)
    {
        Node hull = CraftNode(craft.Spec, look);
        int seats = craft.Spec.Class == CraftClass.Raft ? craft.Spec.Seats : 1;
        Avatar[] people = new Avatar[seats];
        Node?[] paddles = new Node?[seats];
        for (int i = 0; i < seats; i++)
        {
            PlayerLook wearing = i == 0 ? look : Looks.Athlete(crew + i, (i + crew) % 2 == 0) with { Vest = look.Vest, Helmet = look.Helmet };
            people[i] = Person(wearing, craft.Spec.Id is not ("sup" or "tube" or "canoe"), craft.Spec.Id is not "tube", lite || i > 0);
            paddles[i] = craft.Spec.Id switch
            {
                "tube" or "bodyboard" or "riverboard" or "riversurf" or "urbanboard" => null,
                "kayak" or "riverkayak" => Models.Place("paddle_double"),
                _ => Models.Place("paddle_single"),
            };
        }

        return new Boat { Craft = craft, Hull = hull, Crew = people, Paddles = paddles };
    }

    private Node Float(Floater floater)
    {
        string model = floater.Model;
        Node node = Models.Place(model);
        if (floater.Manned)
        {
            Avatar pilot = Person(Looks.Villager(floater.Model.Length + (int)floater.S, false), false, model == "jetski", true, node);
            Body body = pilot.Body;
            Pose pose = model switch
            {
                "jetski" => Poses.Astride(body),
                "fishingboat" => Poses.Stand(body, 0.6f, 0f),
                "bambooraft" => Poses.Stand(body, 0.3f, 1f),
                _ => Poses.Passenger(body, 0f),
            };
            pilot.Node.Position = model switch
            {
                "fishingboat" => new Vector3(0f, 1.02f, -0.6f),
                "bambooraft" => new Vector3(0f, 0.13f, -1.5f),
                _ => Vector3.Zero,
            };
            pilot.Ease(pose, 1f, 1f);
        }

        return node;
    }

    private (Pickup, Node, Avatar?) Show(Pickup pickup)
    {
        switch (pickup.Kind)
        {
            case PickupKind.Gate:
            {
                Node gate = Scene.CreateNode(name: "gate");
                for (int side = -1; side <= 1; side += 2)
                {
                    Node buoy = Models.Place("buoy", new Vector3(side * pickup.Reach, 0f, 0f), scale: 1.15f, parent: gate);
                    buoy.CastShadow = false;
                }

                return (pickup, gate, null);
            }

            case PickupKind.Token:
                return (pickup, Models.Place("token"), null);
            case PickupKind.Trash:
                return (pickup, Models.Place((pickup.Variant % 3) switch { 0 => "bottle", 1 => "bag", _ => "crate" }, scale: 1.35f), null);
            case PickupKind.Badge:
                return (pickup, Models.Place("badge", scale: 1.2f), null);
            case PickupKind.Animal:
            {
                // They sit on a log at the edge and watch the boats go by.
                Node perch = Models.Place("log", scale: 1.25f);
                // Orangutans live on Borneo and Sumatra only; hornbills on every large island, Papua included.
                string animal = pickup.Variant == 1 || _run.Arena.Id is not ("kapuas" or "asahan") ? "hornbill" : "orangutan";
                Models.Place(animal, new Vector3(0f, animal == "hornbill" ? 0.42f : 0.16f, 0f), -MathF.PI / 2f, animal == "hornbill" ? 0.8f : 0.95f, parent: perch);
                return (pickup, perch, null);
            }

            case PickupKind.Village:
                return (pickup, Scene.CreateNode(name: "village"), null);
            default:
            {
                Node at = Scene.CreateNode(name: "person");
                Avatar person = Person(Looks.Athlete((int)pickup.S + 90, pickup.Variant % 2 == 0), false, pickup.Kind == PickupKind.Crew, true, at);
                return (pickup, at, person);
            }
        }
    }

    // ------------------------------------------------------------ following

    /// <summary>Height of the water where something floats, wakes included.</summary>
    private Vector3 Afloat(float s, float l) => _course.ToWorld(s, l) with { Y = _course.HeightAt(s, l) };

    protected override void Follow(float dt, float simulated)
    {
        RiverCraft craft = _run.Craft;
        Vector3 focus = craft.Position;
        _river?.Update(simulated, focus);
        if (_lake is not null)
        {
            _lake.Interaction.Update(simulated);
            _lake.Update(0f, Rig.Eye, focus);
        }

        Follow(_player, dt, simulated, true);
        foreach (Boat boat in _rivals)
        {
            bool near = Vector3.DistanceSquared(boat.Craft.Position, focus) < 130f * 130f;
            Show(boat, near);
            if (near)
            {
                Follow(boat, dt, simulated, false);
            }
        }

        float reach = 125f;
        foreach ((Floater floater, Node node) in _floaters)
        {
            bool near = MathF.Abs(floater.S - craft.Spot.S) < reach;
            node.Visible = near;
            if (!near)
            {
                continue;
            }

            Vector3 at = Afloat(floater.S, floater.L);
            float heading = HeadingOf(_course.TangentAt(floater.S)) + floater.Angle;
            float bob = MathF.Sin((Clock * 1.7f) + floater.S) * 0.05f;
            node.SetTransform(at + new Vector3(0f, bob - Sunk(floater.Model), 0f), Quaternion.CreateFromYawPitchRoll(heading, bob * 0.8f, bob), Vector3.One);
            if (floater.Engine != 0f && simulated > 0f)
            {
                Wake(at, node.Rotation, MathF.Abs(floater.Engine), floater.Radius, simulated);
            }
        }

        foreach ((Pickup pickup, Node node, Avatar? person) in _pickups)
        {
            Move(pickup, node, person, dt, reach);
        }

        foreach ((Crocodile crocodile, Node node) in _crocodiles)
        {
            bool near = MathF.Abs(crocodile.S - craft.Spot.S) < 90f;
            node.Visible = near;
            if (near)
            {
                Vector3 at = Afloat(crocodile.S, crocodile.L);
                // Only the eyes and the back show until it has made up its mind.
                float deep = crocodile.Hunting ? 0.02f : 0.10f;
                node.SetTransform(at - new Vector3(0f, deep, 0f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, crocodile.Angle), new Vector3(1.25f));
            }
        }

        foreach ((Avatar person, Vector3 at, float heading, float s) in _villagers)
        {
            bool near = MathF.Abs(s - craft.Spot.S) < 95f;
            person.Node.Visible = near;
            if (near)
            {
                float wave = Maths.Saturate((55f - MathF.Abs(s - craft.Spot.S)) / 20f);
                person.Node.SetTransform(at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading), person.Node.Scale);
                person.Ease(Poses.Stand(person.Body, wave, Clock + heading), 5f, dt);
            }
        }

        foreach ((Node bird, float s, float phase) in _birds)
        {
            float a = (Clock * 0.3f) + phase;
            Vector3 center = _course.CenterAt(s);
            Vector3 at = center + new Vector3(MathF.Cos(a) * 24f, 11f + (MathF.Sin(a * 1.4f) * 2.5f), MathF.Sin(a) * 24f);
            bird.SetTransform(at, Quaternion.CreateFromYawPitchRoll(-a, 0f, 0.3f), new Vector3(0.9f));
        }

        if (_ghost is not null && Options.Ghost!.At(_run.Time) is { } sample)
        {
            _ghost.Visible = Vector3.DistanceSquared(sample.Position, focus) > 4f;
            _ghost.SetTransform(sample.Position, Quaternion.CreateFromAxisAngle(Vector3.UnitY, sample.Heading), Vector3.One);
        }

        Rope(craft);
        Rescued(dt);
        if (simulated > 0f)
        {
            Whitewater(simulated, craft);
            if (_surge is not null)
            {
                Surge(simulated);
            }
        }
    }

    private static float Sunk(string model) => model switch
    {
        "car_a" or "car_b" or "angkot" => 0.62f,
        "motorbike" => 0.35f,
        "bakso" => 0.45f,
        "drum" => 0.28f,
        "crate" => 0.2f,
        "fishingboat" => 0.36f,
        "log" => 0.12f,
        "tyre" => 0.05f,
        _ => 0.04f,
    };

    private void Move(Pickup pickup, Node node, Avatar? person, float dt, float reach)
    {
        bool near = MathF.Abs(pickup.S - _run.Craft.Spot.S) < reach;
        bool gone = pickup.Taken && pickup.Kind is not (PickupKind.Gate or PickupKind.Village or PickupKind.Animal);
        node.Visible = near && !gone;
        if (!near || gone)
        {
            return;
        }

        Vector3 at = Afloat(pickup.S, pickup.L);
        float heading = HeadingOf(_course.TangentAt(pickup.S));
        switch (pickup.Kind)
        {
            case PickupKind.Token:
                node.SetTransform(at + new Vector3(0f, 0.75f + (MathF.Sin((Clock * 2.4f) + pickup.S) * 0.10f), 0f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, (Clock * 2.2f) + pickup.S), Vector3.One);
                break;
            case PickupKind.Badge:
                node.SetTransform(at + new Vector3(0f, 1f + (MathF.Sin(Clock * 1.8f) * 0.12f), 0f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, Clock * 1.5f), new Vector3(1.2f));
                break;
            case PickupKind.Gate:
                node.SetTransform(at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading), Vector3.One);
                if ((pickup.Taken || pickup.Missed) && node.Tag == 0)
                {
                    node.Tag = 1;
                    _gateDone ??= Models.Painted(new Dictionary<string, Vector3> { ["orange"] = new(40, 170, 90), ["red"] = new(40, 170, 90), ["yellow"] = new(220, 236, 220) });
                    if (pickup.Taken)
                    {
                        foreach (Node buoy in ModelLibrary.MeshNodes(node))
                        {
                            buoy.AttachMesh(buoy.Geometry!, _gateDone);
                        }
                    }
                }

                break;
            case PickupKind.Animal:
                node.SetTransform(at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading + (pickup.L > 0f ? MathF.PI : 0f)), new Vector3(1.25f));
                break;
            case PickupKind.Trash:
                node.SetTransform(at + new Vector3(0f, MathF.Sin((Clock * 2f) + pickup.S) * 0.05f, 0f), Quaternion.CreateFromYawPitchRoll(pickup.S, MathF.Sin(Clock + pickup.S) * 0.3f, 0.3f), new Vector3(1.35f));
                break;
            case PickupKind.Person or PickupKind.Crew:
            {
                Vector3 boat = _run.Craft.Position - at;
                node.SetTransform(at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(boat.X, boat.Z)), Vector3.One);
                person!.Ease(Poses.Calling(person.Body, Clock + pickup.S), 8f, dt);
                break;
            }
        }
    }

    private static void Show(Boat boat, bool visible)
    {
        boat.Hull.Visible = visible;
        for (int i = 0; i < boat.Crew.Length; i++)
        {
            boat.Crew[i].Node.Visible = visible;
            if (boat.Paddles[i] is { } paddle)
            {
                paddle.Visible = visible;
            }
        }
    }

    private void Follow(Boat boat, float dt, float simulated, bool player)
    {
        RiverCraft craft = boat.Craft;
        Quaternion turn = craft.Orientation;
        if (craft.Capsized)
        {
            // Upside down, until somebody rolls it back.
            float over = Maths.SmoothStep(0f, 0.5f, craft.CapsizedFor);
            turn *= Quaternion.CreateFromAxisAngle(Vector3.UnitZ, over * MathF.PI * 0.92f);
        }

        boat.Hull.SetTransform(craft.Position, turn, Vector3.One);
        boat.Lean = Maths.Approach(boat.Lean, Math.Clamp((craft.Roll * -1.2f) + (craft.YawRate * -0.18f), -0.6f, 0.6f), 6f, dt);
        float steer = Math.Clamp(-craft.YawRate * 0.6f, -1f, 1f);
        float effort = Maths.Saturate(craft.Paddling);
        int aboard = craft.Spec.Class == CraftClass.Raft ? Math.Clamp(craft.Crew, 1, boat.Crew.Length) : 1;
        for (int i = 0; i < boat.Crew.Length; i++)
        {
            Avatar person = boat.Crew[i];
            person.Node.Visible = i < aboard;
            if (boat.Paddles[i] is { } hidden)
            {
                hidden.Visible = i < aboard && !craft.Capsized;
            }

            if (i >= aboard)
            {
                continue;
            }

            if (craft.Capsized)
            {
                // Beside the boat, holding on.
                Vector3 side = Vector3.Transform(new Vector3(0.9f + (i * 0.15f), 0f, 0.8f - (i * 0.7f)), Quaternion.CreateFromAxisAngle(Vector3.UnitY, craft.Heading));
                person.Node.SetTransform(craft.Position + side, Quaternion.CreateFromAxisAngle(Vector3.UnitY, craft.Heading - 1.5f), person.Node.Scale);
                person.Ease(Poses.Calling(person.Body, Clock + i), 5f, dt);
                continue;
            }

            (Pose pose, Vector3 at, Quaternion shaft) = PoseIn(craft, person.Body, i, steer, effort, boat.Lean);
            if (Run.Phase == RunPhase.Finished && player)
            {
                pose = Poses.Cheer(pose, person.Body, 1f, Clock + (i * 0.4f));
            }

            person.Node.SetTransform(craft.Position, turn, person.Node.Scale);
            person.Ease(pose, craft.Airborne ? 6f : 13f, dt);
            if (boat.Paddles[i] is { } paddle)
            {
                paddle.SetTransform(craft.Position + Vector3.Transform(at, turn), turn * shaft, Vector3.One);
            }
        }

        if (simulated > 0f && !craft.Airborne)
        {
            Wake(craft.Position, turn, craft.Speed, craft.Spec.Beam * 0.6f, simulated);
            float push = craft.Speed - (_course.Shape.Current * 0.6f);
            boat.Wake += simulated * MathF.Max(push, 0f) * (player ? 5f : 2f);
            while (boat.Wake >= 1f)
            {
                boat.Wake--;
                float side = Spray.Jitter() > 0f ? 1f : -1f;
                Vector3 bow = craft.Position + Vector3.Transform(new Vector3(side * craft.Spec.Beam * 0.45f, 0.05f, craft.Spec.Length * (0.15f + (Spray.Chance() * 0.28f))), turn);
                Vector3 fling = (craft.Velocity * 0.75f) + Vector3.Transform(new Vector3(side * (0.8f + Spray.Chance()), 0f, 0f), turn) + new Vector3(0f, 0.7f + (Spray.Chance() * push * 0.28f), 0f);
                bool sheet = Spray.Chance() < 0.25f;
                Spray.Emit(sheet ? SprayKind.Sheet : SprayKind.Drop, bow, fling, sheet ? 0.28f : 0.04f, 0.5f, 1.8f, stretch: sheet ? 0f : 0.02f);
            }
        }
    }

    private (Pose Pose, Vector3 Paddle, Quaternion Turn) PoseIn(RiverCraft craft, in Body body, int seat, float steer, float effort, float lean)
    {
        float stroke = craft.StrokePhase;
        switch (craft.Spec.Id)
        {
            case "raft" or "rescueraft":
            {
                float side = seat % 2 == 0 ? 1f : -1f;
                float along = seat < 2 ? -0.62f : 0.66f;
                (Pose pose, Vector3 at, Quaternion turn) = Poses.SingleBlade(body, stroke + (seat * 0.03f), effort, side, 0.44f, craft.Spec.Beam * 0.37f, 1.5f, lean);
                return (Shift(pose, along), at + new Vector3(0f, 0f, along), turn);
            }

            case "canoe":
                return Poses.SingleBlade(body, stroke, effort, steer > 0.15f ? 1f : -1f, 0.34f, 0f, 1.5f, lean);
            case "sup":
            {
                (Pose pose, Vector3 at, Quaternion turn) = Poses.SingleBlade(body, stroke, effort, steer > 0.15f ? 1f : -1f, 0f, 0f, 1.9f, lean);
                Vector3 deck = new(0f, 0.12f, 0f);
                return (Raise(pose, deck.Y), at + deck, turn);
            }

            case "tube":
                return (Poses.Tube(body, steer, Clock), default, Quaternion.Identity);
            case "bodyboard" or "riverboard":
                return (Poses.Prone(body, 0f, effort, true, Clock), default, Quaternion.Identity);
            case "riversurf" or "urbanboard":
                return (Raise(Poses.Surf(body, steer, 0.35f, 0f, Clock), 0.06f), default, Quaternion.Identity);
            default:
                return Poses.Kayak(body, stroke, effort, steer, lean);
        }
    }

    private static Pose Shift(Pose pose, float along)
    {
        Vector3 by = new(0f, 0f, along);
        pose.Hips += by;
        pose.HandL += by;
        pose.HandR += by;
        pose.FootL += by;
        pose.FootR += by;
        return pose;
    }

    private static Pose Raise(Pose pose, float height)
    {
        Vector3 by = new(0f, height, 0f);
        pose.Hips += by;
        pose.HandL += by;
        pose.HandR += by;
        pose.FootL += by;
        pose.FootR += by;
        return pose;
    }

    private void Wake(Vector3 at, Quaternion turn, float speed, float radius, float dt)
    {
        WaterInteraction water = _river?.Interaction ?? _lake!.Interaction;
        Vector3 back = at - (Vector3.Transform(Vector3.UnitZ, turn) * radius);
        water.Push(at.X, at.Z, radius * 1.3f, -speed * 0.55f * dt * 6f);
        if (speed > 2.2f)
        {
            water.AddFoam(back.X, back.Z, radius * 0.7f, speed * 0.30f * dt);
        }
    }

    private void Rope(RiverCraft craft)
    {
        Pickup? target = _run.RopeTarget;
        bool thrown = target is not null && _run.Rope > 0f;
        _rope.Visible = thrown;
        if (!thrown)
        {
            return;
        }

        Vector3 from = craft.Position + new Vector3(0f, 0.7f, 0f);
        Vector3 to = Vector3.Lerp(from, Afloat(target!.S, target.L) + new Vector3(0f, 0.3f, 0f), Maths.Saturate(_run.Rope * 2.2f));
        Vector3 line = to - from;
        float length = MathF.Max(line.Length(), 0.1f);
        BoundsOf("plank", out Vector3 size);
        // The plank's longest side becomes the rope.
        _rope.SetTransform((from + to) / 2f, Actors.Rig.FromTo(Vector3.UnitZ, line / length), new Vector3(0.035f / size.X, 0.035f / MathF.Max(size.Y, 0.01f), length / size.Z));
    }

    private Vector3 _plank;

    private void BoundsOf(string name, out Vector3 size)
    {
        if (_plank == default)
        {
            Node probe = Models.Place(name);
            BoundingBox box = Scene.GetBounds(probe);
            _plank = Vector3.Max(box.Max - box.Min, new Vector3(0.01f));
            probe.Remove();
        }

        size = _plank;
    }

    /// <summary>People who were pulled out ride along, up to as many as fit.</summary>
    private void Rescued(float dt)
    {
        int want = _run.Spec.Class == CraftClass.Raft ? Math.Min(_run.Rescued, 3) : 0;
        while (_rescued.Count < want)
        {
            Avatar person = Person(Looks.Athlete(500 + (_rescued.Count * 3), _rescued.Count % 2 == 0), false, true, true);
            _rescued.Add(person);
        }

        for (int i = 0; i < _rescued.Count; i++)
        {
            Avatar person = _rescued[i];
            Quaternion turn = _run.Craft.Orientation;
            person.Node.Visible = !_run.Craft.Capsized;
            person.Node.SetTransform(_run.Craft.Position + Vector3.Transform(new Vector3(((i % 2) - 0.5f) * 0.5f, 0.05f, 0.1f - (i * 0.5f)), turn), turn, person.Node.Scale);
            person.Ease(Poses.Passenger(person.Body, Clock + (i * 2f)), 6f, dt);
        }
    }

    /// <summary>Spray where the river itself is white.</summary>
    private void Whitewater(float dt, RiverCraft craft)
    {
        if (_river is null)
        {
            return;
        }

        _mistDebt += dt * Spray.Capacity * 0.26f;
        while (_mistDebt >= 1f)
        {
            _mistDebt--;
            float s = craft.Spot.S - 14f + (MathF.Pow(Spray.Chance(), 1.3f) * 78f);
            if (s < 2f || s > _course.Length - 2f)
            {
                continue;
            }

            float across = Spray.Jitter() * 0.94f;
            FlowCell cell = _course.Sample(s, across);
            if (cell.Foam < 0.35f + (Spray.Chance() * 0.6f))
            {
                continue;
            }

            float half = _course.HalfWidthAt(s);
            Vector3 at = Afloat(s, across * half);
            Vector2 tangent = _course.TangentAt(s);
            Vector3 flow = new(tangent.X * cell.Speed, 0f, tangent.Y * cell.Speed);
            float power = Maths.Saturate(cell.Foam);
            float pick = Spray.Chance();
            if (pick < 0.55f)
            {
                Spray.Emit(SprayKind.Drop, at, (flow * 0.6f) + new Vector3(Spray.Jitter() * 1.2f, 1.2f + (Spray.Chance() * 3.2f * power), Spray.Jitter() * 1.2f), 0.04f + (Spray.Chance() * 0.05f), 0.7f, stretch: 0.03f);
            }
            else if (pick < 0.88f)
            {
                Spray.Emit(SprayKind.Sheet, at + new Vector3(0f, 0.1f, 0f), (flow * 0.7f) + new Vector3(Spray.Jitter() * 0.5f, 0.9f + (Spray.Chance() * 1.5f * power), Spray.Jitter() * 0.5f), 0.45f + (0.5f * power), 0.7f, 1.9f, 6f);
            }
            else
            {
                Spray.Emit(SprayKind.Mist, at + new Vector3(0f, 0.5f, 0f), (flow * 0.25f) + new Vector3(0f, 0.6f, 0f), 1.5f + power, 1.9f, 1.9f, 0.1f, 0.6f);
            }
        }

        foreach (Drop drop in _course.Drops)
        {
            if (MathF.Abs(drop.At - craft.Spot.S - 18f) < 60f && Spray.Chance() < dt * 34f)
            {
                float s = drop.At + drop.Run + 1f;
                Vector3 foot = Afloat(s, Spray.Jitter() * _course.HalfWidthAt(s) * 0.9f);
                Spray.Emit(SprayKind.Mist, foot + new Vector3(0f, 0.6f, 0f), new Vector3(Spray.Jitter() * 0.6f, 1.5f + (drop.Height * 0.5f), Spray.Jitter() * 0.6f), 1.8f + drop.Height, 2.2f, 2f, 0.4f, 0.5f);
            }
        }
    }

    /// <summary>The front of a flood: a wall of broken water across the whole street.</summary>
    private void Surge(float dt)
    {
        float s = _run.Surge;
        if (s < 1f || s > _course.Length || _run.Craft.Spot.S - s > 120f)
        {
            return;
        }

        float half = _course.HalfWidthAt(s);
        int count = Math.Max(1, (int)(dt * Spray.Capacity * 0.5f));
        for (int i = 0; i < count; i++)
        {
            Vector3 at = Afloat(MathF.Max(s - (Spray.Chance() * 7f), 1f), Spray.Jitter() * half);
            Vector2 tangent = _course.TangentAt(s);
            Vector3 flow = new(tangent.X * 5f, 0f, tangent.Y * 5f);
            Spray.Emit(Spray.Chance() < 0.7f ? SprayKind.Sheet : SprayKind.Mist, at + new Vector3(0f, Spray.Chance() * 1.3f, 0f), flow + new Vector3(Spray.Jitter(), 1.6f + (Spray.Chance() * 2.6f), Spray.Jitter()), 1.1f + Spray.Chance(), 0.9f, 1.8f, 6f);
        }

        (_river?.Interaction ?? _lake!.Interaction).AddFoam(_course.CenterAt(s).X, _course.CenterAt(s).Z, half, dt * 6f);
    }

    protected override void React(in GameEvent item)
    {
        base.React(item);
        if (item.Kind == EventKind.Stroke && Spray.Chance() < 0.7f)
        {
            Spray.Splash(item.Position, 0.12f, _run.Craft.Velocity * 0.4f);
        }
        else if (item.Kind == EventKind.Finish)
        {
            _over = true;
        }
    }

    // --------------------------------------------------------------- camera

    protected override View Frame(CameraMode mode)
    {
        RiverCraft craft = _run.Craft;
        Vector2 tangent = _course.TangentAt(craft.Spot.S + 8f);
        Vector3 down = new(tangent.X, 0f, tangent.Y);
        Vector3 nose = new(MathF.Sin(craft.Heading), 0f, MathF.Cos(craft.Heading));
        float follow = _run.Lake is null ? 0.45f : 0.85f;
        Vector3 wanted = (down * (1f - follow)) + (nose * follow);
        wanted = wanted.LengthSquared() > 0.05f ? Vector3.Normalize(wanted) : down;
        _heading = Vector3.Normalize(Vector3.Lerp(_heading, wanted, 0.06f) + new Vector3(1e-5f, 0f, 0f));
        Vector3 at = craft.Position;
        float big = craft.Spec.Class == CraftClass.Raft ? 1.38f : 1f;
        if (mode == CameraMode.FirstPerson)
        {
            Vector3 head = at + Vector3.Transform(new Vector3(0f, craft.Spec.Class == CraftClass.StandUp ? 1.85f : 1.12f, craft.Spec.Class == CraftClass.Raft ? -0.55f : 0f), craft.Orientation);
            return new View(head, head + (nose * 5f) - new Vector3(0f, 0.9f, 0f), 80f, 24f);
        }

        if (_over && mode == CameraMode.Chase)
        {
            // The finish is worth a look back.
            return Clear(new View(at + (_heading * 5.5f * big) + new Vector3(0f, 1.9f, 0f) + (new Vector3(_heading.Z, 0f, -_heading.X) * 2.4f), at + new Vector3(0f, 0.7f, 0f), 52f, 1.8f));
        }

        (float back, float up, float ahead, float fov) = mode switch
        {
            CameraMode.Close => (4.4f, 1.75f, 3.2f, 66f),
            CameraMode.Drone => (15f, 12.5f, 9f, 56f),
            _ => (6.4f, 2.7f, 3.4f, 62f),
        };
        // A drop ahead is looked into, not over.
        float fall = _course.LevelAt(craft.Spot.S) - _course.LevelAt(MathF.Min(craft.Spot.S + 11f, _course.Length));
        Vector3 eye = at - (_heading * back * big) + new Vector3(0f, (up * big) + (fall * 0.35f), 0f);
        Vector3 target = at + (_heading * ahead) + new Vector3(0f, 0.7f - (fall * 0.4f), 0f);
        return Clear(new View(eye, target, fov + Math.Clamp((craft.Speed - 5f) * 1.4f, 0f, 12f) + (craft.BoostPower * 5f), 6.5f));
    }

    /// <summary>Keeps a view above the ground and the water.</summary>
    private View Clear(View view)
    {
        Vector3 eye = view.Eye;
        RiverSpot spot = _course.Locate(eye.X, eye.Z, _run.Craft.Spot.S);
        float floor = MathF.Max(_course.GroundAt(spot.S, spot.L), spot.Level);
        return view with { Eye = eye with { Y = MathF.Max(eye.Y, floor + 0.95f) } };
    }

    protected override View Cinematic(int cut)
    {
        RiverCraft craft = _run.Craft;
        Vector3 at = craft.Position;
        Vector2 tangent = _course.TangentAt(craft.Spot.S);
        Vector3 down = new(tangent.X, 0f, tangent.Y);
        Vector3 right = new(-down.Z, 0f, down.X);
        View view = (cut % 5) switch
        {
            0 => new View(at + (down * 7.5f) + (right * 2.6f) + new Vector3(0f, 1.2f, 0f), at + new Vector3(0f, 0.7f, 0f), 46f, 6f),
            1 => new View(at + (right * 6.4f) + (down * 1.5f) + new Vector3(0f, 1.1f, 0f), at + new Vector3(0f, 0.6f, 0f), 50f, 7f),
            2 => new View(at - (down * 9f) + new Vector3(0f, 11f, 0f), at + (down * 5f), 50f, 4f),
            3 => new View(at - (down * 4.4f) - (right * 1.8f) + new Vector3(0f, 1.0f, 0f), at + (down * 3f) + new Vector3(0f, 0.6f, 0f), 68f, 8f),
            _ => new View(at + (down * 19f) - (right * 4f) + new Vector3(0f, 2.8f, 0f), at + new Vector3(0f, 0.6f, 0f), 27f, 5f),
        };
        return Clear(view);
    }
}
