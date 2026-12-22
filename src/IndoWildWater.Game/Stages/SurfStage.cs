using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Water;
using IndoWildWater.Game.Actors;
using IndoWildWater.Game.Rendering;
using ThreeNet;
using ThreeNet.Effects;

namespace IndoWildWater.Game.Stages;

/// <summary>A surf break: open sea, one breaking wave, the coast behind it and whoever lives there.</summary>
public sealed class SurfStage : Stage
{
    private readonly SurfRun _run;
    private readonly OceanSurface _ocean;
    private readonly BreakingWaveSurface _wave;
    private readonly Shoreline _shore;
    private readonly Avatar _player;
    private readonly Node _board;
    private readonly Node? _paddle;
    private readonly List<(SeaCreature Creature, Node Node, Avatar? Rider)> _life = [];
    private readonly List<(Node Node, Vector3 Home, float Phase)> _birds = [];
    private readonly List<(Node Node, Vector3 Home)> _moored = [];
    private readonly float _size;
    private float _lean;
    private float _crouch;
    private float _drag;
    private float _sprayDebt;
    private float _railDebt;
    private float _stroke;

    public SurfStage(SurfRun run, StageOptions options)
        : base(run, options)
    {
        _run = run;
        Quality quality = options.Quality;
        _size = MathF.Sqrt(run.Arena.Surf!.Height / 3f);
        _shore = new Shoreline(run.Arena.Surf, run.Arena.Scenery, run.Seed, 150f);
        Models.WaterLevel = 0f;
        Models.Refresh();

        _ocean = new OceanSurface(Scene, run.Sea, 1500f, quality.OceanSegments, quality.InteractionCells, WaterArt.Detail(Scene, options.Assets, quality.Anisotropy), quality.Lean)
        {
            Style = Water, BottomDepth = 5f + (run.Arena.Surf.Reef * 2f),
        };
        _wave = new BreakingWaveSurface(Scene, _ocean, run.Break.Wave, quality.WaveColumns, quality.WaveSlices) { FaceSpeed = run.Arena.Surf.Speed };

        BuildCoast(quality);
        _board = CraftNode(run.Spec, options.Look);
        _player = Person(options.Look, options.Look.HelmetOnWaves, false, false);
        if (run.Spec.Class == CraftClass.StandUp)
        {
            _paddle = Models.Place("paddle_single");
        }

        foreach (SeaCreature creature in run.Life.Creatures)
        {
            string model = creature.Kind switch
            {
                SeaKind.Shark => "shark",
                SeaKind.Manta => "manta",
                SeaKind.Dolphin => "dolphin",
                SeaKind.Turtle => "turtle",
                SeaKind.Jetski => "jetski",
                _ => _life.Count % 2 == 0 ? "jukung" : "fishingboat",
            };
            PropKind kind = creature.Kind switch
            {
                SeaKind.Manta => PropKind.Wings,
                SeaKind.Shark or SeaKind.Dolphin => PropKind.Fish,
                _ => PropKind.Solid,
            };
            Node node = Models.Place(model, kind: kind);
            Avatar? rider = null;
            if (creature.Kind == SeaKind.Jetski)
            {
                rider = Person(Looks.Athlete(11, false) with { Top = 5, TopAccent = 8 }, false, true, true, node);
                rider.Ease(Poses.Astride(rider.Body), 1f, 1f);
            }

            _life.Add((creature, node, rider));
        }

        for (int i = 0; i < 9; i++)
        {
            Node bird = Models.Place("hornbill", scale: 0.55f, kind: PropKind.Wings, material: Models.Painted(new Dictionary<string, Vector3>
            {
                ["black"] = new(232, 234, 236), ["beak"] = new(230, 160, 60), ["orange"] = new(210, 212, 214),
            }, PropKind.Wings));
            bird.CastShadow = false;
            _birds.Add((bird, new Vector3(Spray.Jitter() * 34f, 13f + (Spray.Chance() * 12f), 26f + (Spray.Jitter() * 24f)), i * 1.7f));
        }
    }

    /// <summary>
    /// The board lies on the wall, but nobody stands square to a wall: the body bends back towards upright,
    /// turning about the length of the board, so the feet stay where they are.
    /// </summary>
    private static Quaternion Ankles(Quaternion board)
    {
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, board), up = Vector3.Transform(Vector3.UnitY, board);
        Vector3 upright = Vector3.UnitY - (forward * forward.Y);
        if (upright.LengthSquared() < 0.05f)
        {
            return board;
        }

        upright = Vector3.Normalize(upright);
        float tilt = MathF.Atan2(Vector3.Dot(Vector3.Cross(up, upright), forward), Vector3.Dot(up, upright));
        float bend = MathF.Sign(tilt) * MathF.Max(0f, MathF.Abs(tilt) - 0.25f) * 0.52f;
        return Quaternion.Normalize(Quaternion.CreateFromAxisAngle(forward, bend) * board);
    }

    /// <summary>Point on the wave the picture is about.</summary>
    private Vector3 Subject => _run.Rider.Position;

    private void BuildCoast(Quality quality)
    {
        GroundLook look = GroundLook.Of(_run.Arena);
        Material ground = Terrain.CreateMaterial(Scene, look, Air, quality, swash: true, woods: _run.Arena.Scenery is Scenery.PalmBeach or Scenery.WildCoast);
        Terrain.BuildCoast(Scene, _shore, ground, look);
        Vector3 middle = _shore.Place((_shore.From + _shore.To) / 2f, 700f);
        // Mountains inland only; out to sea there is nothing but weather.
        float inland = _shore.SeaHeading + MathF.PI;
        Terrain.BuildHorizon(Scene, ground, middle, 900f, _run.Arena.Scenery == Scenery.Fantasy ? 420f : 230f, _run.Seed, angle =>
        {
            Vector2 direction = new(MathF.Cos(angle), MathF.Sin(angle));
            float facing = Vector2.Dot(direction, new Vector2(MathF.Sin(inland), MathF.Cos(inland)));
            return Maths.SmoothStep(-0.25f, 0.45f, facing);
        });

        // A headland far down the line, so there is always somewhere the wave is going.
        Terrain.BuildHorizon(Scene, ground, new Vector3(1650f, 0f, 420f), 380f, _run.Arena.Scenery == Scenery.Fantasy ? 330f : 150f, _run.Seed + 3, angle =>
            Maths.SmoothStep(-0.5f, 0.4f, -MathF.Cos(angle)) * Maths.SmoothStep(-1.15f, -0.2f, MathF.Sin(angle)));

        Scatter scatter = new(Models, 90f);
        Random random = new(_run.Seed + 77);
        float length = _shore.To - _shore.From;
        int plants = (int)(length / 6.5f * quality.Density);
        for (int i = 0; i < plants; i++)
        {
            float along = _shore.From + (random.NextSingle() * length);
            float inlandBy = 22f + (MathF.Pow(random.NextSingle(), 1.7f) * 105f);
            float scale = 0.85f + (random.NextSingle() * 0.4f);
            float turn = random.NextSingle() * MathF.Tau;
            float pick = random.NextSingle();
            switch (_run.Arena.Scenery)
            {
                case Scenery.CliffCoast when inlandBy > 38f:
                    scatter.Add(pick < 0.5f ? "tree_c" : pick < 0.75f ? "palm_c" : "tree_d", _shore.Ground(along, inlandBy) - new Vector3(0f, 0.2f, 0f), turn, scale * 0.8f, PropKind.Plant);
                    break;
                case Scenery.CliffCoast:
                    break;
                case Scenery.WildCoast when pick < 0.4f:
                    scatter.Add(pick < 0.2f ? "rock_b" : "rock_d", _shore.Ground(along, inlandBy * 0.6f), turn, scale * (1f + (random.NextSingle() * 2.6f)));
                    break;
                case Scenery.Fantasy when pick < 0.35f:
                    scatter.Add("rock_d", _shore.Ground(along, inlandBy), turn, scale * (3f + (random.NextSingle() * 6f)), stretch: new Vector3(0.7f, 1.9f, 0.7f));
                    break;
                default:
                    if (inlandBy > 46f && pick < 0.34f)
                    {
                        scatter.Add(pick < 0.17f ? "jungle_a" : "jungle_b", _shore.Ground(along, inlandBy) - new Vector3(0f, 0.8f, 0f), _shore.SeaHeading + ((random.NextSingle() - 0.5f) * 0.5f), scale, PropKind.Plant);
                        break;
                    }

                    string model = inlandBy < 60f && pick < 0.78f ? (pick < 0.3f ? "palm_a" : pick < 0.55f ? "palm_b" : "palm_c") : pick < 0.5f ? "tree_a" : pick < 0.8f ? "tree_d" : "tree_b";
                    scatter.Add(model, _shore.Ground(along, inlandBy) - new Vector3(0f, 0.15f, 0f), turn, scale, PropKind.Plant);
                    break;
            }
        }

        if (_run.Arena.Scenery == Scenery.CliffCoast)
        {
            for (float along = _shore.From; along < _shore.To; along += 30f)
            {
                Vector3 at = _shore.Place(along, 25f + (random.NextSingle() * 5f)) with { Y = -1f };
                scatter.Add("cliff", at, _shore.SeaHeading + ((random.NextSingle() - 0.5f) * 0.3f), 1f, PropKind.Overgrown, stretch: new Vector3(1.08f, 1.25f + (random.NextSingle() * 0.35f), 1.1f));
            }

            // A temple on the edge, where one stands in life.
            Vector3 temple = _shore.Ground(230f, 62f);
            scatter.Add("meru", temple, _shore.SeaHeading, 1.3f);
            scatter.Add("candi_bentar", _shore.Ground(212f, 58f), _shore.SeaHeading + 1.4f, 1.1f);
        }

        // Reef and rocks where the swell first feels the bottom.
        int rocks = (int)(length / 26f * quality.Density);
        for (int i = 0; i < rocks; i++)
        {
            float along = _shore.From + (random.NextSingle() * length);
            string model = _run.Arena.Scenery == Scenery.CliffCoast ? "rock_lime" : random.NextSingle() < 0.5f ? "rock_a" : "rock_c";
            scatter.Add(model, _shore.Place(along, -3f + (random.NextSingle() * 9f)) with { Y = -0.3f }, random.NextSingle() * MathF.Tau, 0.7f + (random.NextSingle() * 1.9f));
        }

        // Life on the sand: warungs, boats pulled up, and the judges when there is a contest.
        for (float along = -140f; along < _shore.To - 160f; along += 85f + (random.NextSingle() * 60f))
        {
            scatter.Add("warung", _shore.Ground(along, 16f), _shore.SeaHeading + ((random.NextSingle() - 0.5f) * 0.4f));
            for (int b = 0; b < 3; b++)
            {
                scatter.Add("jukung", _shore.Ground(along + 12f + (b * 4.6f), 8.5f) + new Vector3(0f, 0.15f, 0f), _shore.SeaHeading + ((random.NextSingle() - 0.5f) * 0.3f));
            }
        }

        scatter.Add("stage", _shore.Ground(70f, 11f), _shore.SeaHeading, 1.25f);
        if (_run.Arena.Scenery is Scenery.WildCoast or Scenery.PalmBeach)
        {
            scatter.Add("lighthouse", _shore.Ground(330f, 46f), 0f, 1.2f);
        }

        scatter.Build(
            model => model is "cliff" or "lighthouse" or "meru" or "candi_bentar" ? float.PositiveInfinity : MathF.Max(quality.DrawDistance * 1.7f, 330f),
            _ => false);

        for (int i = 0; i < 3; i++)
        {
            Vector3 home = _shore.Place(40f + (i * 95f), -34f - (i * 9f));
            Node boat = Models.Place(i == 1 ? "fishingboat" : "jukung", home, i * 0.8f);
            _moored.Add((boat, home));
        }
    }

    protected override void Follow(float dt, float simulated)
    {
        SurfBreak surf = _run.Break;
        bool standing = surf.State != WaveState.Lull && surf.Wave.Height > 0.25f;
        if (_wave.Visible != standing)
        {
            _wave.SetVisible(standing);
        }

        _wave.Update();
        _ocean.Interaction.Update(simulated);
        _ocean.Floor = WaterArt.Floor(_run.Arena.Surf!, surf.Wave.CrestZ);
        _ocean.Update(0f, Rig.Eye, Subject);

        SurfRider rider = _run.Rider;
        _board.SetTransform(rider.Position + new Vector3(0f, 0.02f, 0f), rider.Orientation, Vector3.One);
        PosePlayer(dt, rider);
        Breaking(simulated, surf);
        Rail(simulated, rider);

        foreach ((SeaCreature creature, Node node, _) in _life)
        {
            Vector3 at = creature.Position;
            node.SetTransform(at, Quaternion.CreateFromYawPitchRoll(creature.Heading, creature.Pitch, 0f), Vector3.One);
            if (creature.Kind == SeaKind.Dolphin && simulated > 0f)
            {
                float t = creature.Phase - MathF.Floor(creature.Phase);
                if (t is < 0.03f or (> 0.40f and < 0.43f))
                {
                    Spray.Splash(at with { Y = at.Y + 0.6f }, 0.28f);
                }
            }
            else if (creature.Kind is SeaKind.Shark && simulated > 0f && Spray.Chance() < simulated * 12f)
            {
                _ocean.Interaction.AddFoam(at.X, at.Z, 0.5f, 0.25f);
            }
            else if (creature.Kind == SeaKind.Jetski && simulated > 0f && Spray.Chance() < simulated * 40f)
            {
                Vector3 back = Vector3.Transform(-Vector3.UnitZ, node.Rotation);
                Spray.Emit(SprayKind.Sheet, at + (back * 1.7f), (back * 3f) + new Vector3(Spray.Jitter(), 2.4f + Spray.Chance(), Spray.Jitter()), 0.5f, 0.7f, 2f);
            }
        }

        foreach ((Node bird, Vector3 home, float phase) in _birds)
        {
            float a = (Clock * 0.23f) + phase;
            Vector3 at = new Vector3(Subject.X + 20f, 0f, Subject.Z) + home + new Vector3(MathF.Cos(a) * 17f, MathF.Sin(a * 1.7f) * 2.2f, MathF.Sin(a) * 17f);
            bird.SetTransform(at, Quaternion.CreateFromYawPitchRoll(-a, 0f, 0.35f), new Vector3(0.55f));
        }

        foreach ((Node boat, Vector3 home) in _moored)
        {
            float y = _run.Sea.HeightAt(home.X, home.Z);
            Vector3 up = _run.Sea.NormalAt(home.X, home.Z);
            boat.Position = home with { Y = y - 0.12f };
            boat.Rotation = Rig_FromUp(up) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, home.X);
        }
    }

    private static Quaternion Rig_FromUp(Vector3 up) => Actors.Rig.FromTo(Vector3.UnitY, up);

    private void PosePlayer(float dt, SurfRider rider)
    {
        Body body = _player.Body;
        _lean = Maths.Approach(_lean, Math.Clamp(rider.Turn * 0.34f, -1f, 1f), 7f, dt);
        float low = rider.InBarrel ? 1f : Math.Clamp((MathF.Abs(rider.Turn) * 0.16f) + (rider.BoostPower * 0.4f) + 0.22f, 0f, 0.85f);
        _crouch = Maths.Approach(_crouch, low, 5f, dt);
        _drag = Maths.Approach(_drag, rider.InBarrel ? 1f : 0f, 3f, dt);
        Quaternion stance = rider.State == RideState.Riding ? Ankles(rider.Orientation) : rider.Orientation;
        _player.Node.SetTransform(_board.Position + Vector3.Transform(new Vector3(0f, 0.05f, 0f), rider.Orientation), stance, _player.Node.Scale);
        bool prone = _run.Spec.Class == CraftClass.Prone;
        _stroke += dt * 0.95f;
        Pose pose;
        float rate = 9f;
        switch (rider.State)
        {
            case RideState.Paddling:
                pose = Poses.Prone(body, _stroke * 1.35f, 1f, prone, Clock);
                break;
            case RideState.Riding when _paddle is not null:
            {
                (pose, Vector3 at, Quaternion turn) = Poses.SingleBlade(body, _stroke * 0.7f, 0.35f + (0.4f * MathF.Abs(_lean)), _lean >= 0f ? -1f : 1f, 0f, 0f, 2f, _lean);
                _paddle.SetTransform(_player.Node.Position + Vector3.Transform(at, rider.Orientation), rider.Orientation * turn, Vector3.One);
                break;
            }

            case RideState.Riding:
                pose = prone ? Poses.Prone(body, 0f, 0f, true, Clock) : Poses.Surf(body, _lean, _crouch, _drag, Clock);
                rate = 11f;
                break;
            case RideState.Airborne:
                pose = prone ? Poses.Prone(body, 0f, 0f, true, Clock * 2f) : Poses.Air(body, MathF.Sin(Maths.Saturate(rider.AirTime * 1.1f) * MathF.PI), Clock);
                break;
            case RideState.Wipeout:
                pose = Poses.Tumble(body, Clock);
                break;
            default:
                // Sitting out the back, looking for the next one.
                pose = Poses.Prone(body, _stroke * 0.45f, 0.45f, prone, Clock);
                rate = 4f;
                break;
        }

        if (_paddle is not null)
        {
            _paddle.Visible = rider.State == RideState.Riding;
        }

        if (Run.Phase == RunPhase.Finished && rider.State is not (RideState.Riding or RideState.Airborne or RideState.Wipeout))
        {
            pose = Poses.Cheer(Poses.Passenger(body, Clock), body, 1f, Clock);
        }

        _player.Ease(pose, rate, dt);
    }

    /// <summary>The white part of the wave: spindrift off the crest, the lip landing, the boil behind.</summary>
    private void Breaking(float dt, SurfBreak surf)
    {
        if (dt <= 0f || surf.Wave.Height < 0.6f || surf.State is WaveState.Lull)
        {
            return;
        }

        BreakingWave wave = surf.Wave;
        float height = wave.Height;
        float push = MathF.Sqrt(height);
        _sprayDebt += dt * Spray.Capacity * 0.62f;
        while (_sprayDebt >= 1f)
        {
            _sprayDebt--;
            // A third to the wind off the crest, most of the rest to where the lip comes down.
            float lot = Spray.Chance();
            float phase = lot < 0.34f ? -1.3f + (Spray.Chance() * 1.75f) : lot < 0.78f ? 0.45f + (Spray.Chance() * 0.8f) : 1.25f + (Spray.Chance() * 1.8f);
            float x = wave.BreakX - (phase * wave.PhaseLength / MathF.Max(wave.Peel, 0.2f));
            if (x < wave.WindowMin || x > wave.WindowMax || MathF.Abs(x - Subject.X) > 62f)
            {
                continue;
            }

            Vector3 run = new(0f, 0f, surf.Shape.Speed);
            if (phase < 0.45f)
            {
                Vector3 crest = wave.PointAt(x, BreakingWave.CrestIndex + (Spray.Chance() * 2.4f));
                // The offshore wind holds the wave up and tears the top off it, back over the shoulder.
                float wind = 0.7f + Air.Wind;
                float steep = Maths.SmoothStep(-1.4f, 0.1f, phase);
                Vector3 blown = (run * 0.55f) + new Vector3(Spray.Jitter() * 0.6f, (1.1f + (Spray.Chance() * 1.5f)) * steep * push * 0.7f, -2.6f * wind);
                float kind = Spray.Chance();
                if (kind < 0.42f)
                {
                    Spray.Emit(SprayKind.Mist, crest, blown, (0.8f + (Spray.Chance() * 0.5f)) * push * steep, 1.5f, 2.8f, 0.9f, 0.6f);
                }
                else if (kind < 0.74f)
                {
                    Spray.Emit(SprayKind.Fan, crest, blown * 1.15f, (0.9f + (Spray.Chance() * 0.6f)) * push * steep, 0.95f, 2.1f, 2.2f, 0.4f);
                }
                else
                {
                    Spray.Emit(SprayKind.Drop, crest, blown + new Vector3(0f, 1.2f, 0f), 0.04f + (Spray.Chance() * 0.04f), 0.9f, stretch: 0.03f);
                }
            }
            else if (phase < 1.25f)
            {
                // Where the curtain hits the flat it throws water higher than the wave.
                Vector3 lip = wave.PointAt(x, BreakingWave.LipIndex + (Spray.Chance() * 0.8f));
                float landed = Maths.SmoothStep(0.45f, 0.95f, phase);
                if (landed < Spray.Chance())
                {
                    Spray.Emit(SprayKind.Drop, lip, run + new Vector3(Spray.Jitter() * 0.8f, -0.6f, 1.4f + Spray.Chance()), 0.06f + (Spray.Chance() * 0.06f), 0.6f, stretch: 0.03f);
                    continue;
                }

                Spray.Emit(Spray.Chance() < 0.8f ? SprayKind.Sheet : SprayKind.Mist, lip with { Y = MathF.Max(lip.Y - 0.2f, 0.1f) },
                    (run * 0.92f) + new Vector3(Spray.Jitter() * 1.6f, (1.8f + (Spray.Chance() * 3.2f)) * push * 0.75f, 0.6f + (Spray.Jitter() * 1.8f)),
                    (0.8f + (Spray.Chance() * 0.8f)) * push, 0.8f + (Spray.Chance() * 0.5f), 1.9f, 7.5f);
            }
            else
            {
                Vector3 boil = wave.PointAt(x, 5.5f + (Spray.Chance() * 6f));
                Spray.Emit(Spray.Chance() < 0.55f ? SprayKind.Sheet : SprayKind.Mist, boil, (run * 0.85f) + new Vector3(Spray.Jitter(), (1.2f + (Spray.Chance() * 1.6f)) * push * 0.6f, Spray.Jitter()),
                    (0.55f + (Spray.Chance() * 0.6f)) * push, 0.9f + (Spray.Chance() * 0.5f), 2f, 5.5f);
            }
        }
    }

    /// <summary>What the board throws: a fan off the rail in a turn, a wake on the flat.</summary>
    private void Rail(float dt, SurfRider rider)
    {
        if (dt <= 0f)
        {
            return;
        }

        if (rider.State is RideState.Waiting or RideState.Paddling or RideState.KickedOut)
        {
            _ocean.Interaction.Push(rider.Position.X, rider.Position.Z, 0.7f, -0.5f * dt * 10f);
            return;
        }

        if (rider.State != RideState.Riding)
        {
            return;
        }

        float bite = MathF.Abs(rider.Turn) * rider.Speed;
        _railDebt += dt * ((bite * 3.2f) + (rider.Speed * 1.4f));
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, rider.Orientation);
        Vector3 left = Vector3.Transform(Vector3.UnitX, rider.Orientation);
        Vector3 up = Vector3.Transform(Vector3.UnitY, rider.Orientation);
        // The fan goes to the outside of the turn.
        float side = rider.Turn > 0f ? 1f : -1f;
        float power = Math.Clamp(bite / 24f, 0f, 1.6f);
        while (_railDebt >= 1f)
        {
            _railDebt--;
            Vector3 tail = rider.Position - (forward * (0.5f + (Spray.Chance() * 0.5f))) + (left * side * 0.2f);
            Vector3 fling = (forward * rider.Speed * 0.45f) + (left * side * (1f + (power * 4.4f * Spray.Chance()))) + (up * (0.8f + (power * 3.4f * Spray.Chance()))) + new Vector3(0f, 0f, _run.Break.Shape.Speed * 0.5f);
            if (power > 0.25f && Spray.Chance() < 0.5f)
            {
                Spray.Emit(SprayKind.Sheet, tail, fling, 0.30f + (power * 0.4f), 0.55f + (Spray.Chance() * 0.3f), 2.6f, 8f);
            }
            else
            {
                Spray.Emit(SprayKind.Drop, tail, fling * (0.7f + (Spray.Chance() * 0.6f)), 0.035f + (Spray.Chance() * 0.05f), 0.6f, stretch: 0.04f);
            }
        }
    }

    protected override View Frame(CameraMode mode) => Riding(mode) with { Anchor = new Vector3(_run.Rider.Position.X, 0f, _run.Break.Wave.CrestZ) };

    private View Riding(CameraMode mode)
    {
        SurfRider rider = _run.Rider;
        Vector3 at = rider.Position;
        float k = MathF.Max(_size, 0.85f);
        BreakingWave wave = _run.Break.Wave;
        if (mode == CameraMode.FirstPerson && rider.State is RideState.Riding or RideState.Airborne && mode == CameraMode.FirstPerson)
        {
            Vector3 forward = Vector3.Transform(Vector3.UnitZ, rider.Orientation);
            Vector3 head = at + (Vector3.Transform(Vector3.UnitY, rider.Orientation) * 1.5f);
            return new View(head, head + (forward * 6f) - new Vector3(0f, 0.8f, 0f), 84f, 22f);
        }

        if (rider.State is RideState.Waiting or RideState.Paddling)
        {
            // From the shore side, with the set coming in behind the surfer.
            float rise = rider.State == RideState.Paddling ? 1f : 0f;
            View wait = new(at + new Vector3(-4.6f - (rise * 1.6f), 1.5f + (rise * 0.9f), 6.6f + (rise * k * 1.6f)), at + new Vector3(1.2f, 0.7f + (rise * 0.6f), -4f), 60f, 2.6f);
            return Lift(wait, 0.9f);
        }

        if (rider.State == RideState.Wipeout)
        {
            return Lift(new View(at + new Vector3(-4f, 3.6f, 9f), at + new Vector3(0f, 0.4f, 0f), 58f, 2.2f), 1.2f);
        }

        if (mode is CameraMode.Chase or CameraMode.Close && rider.State == RideState.Riding && Covered(rider, wave))
        {
            // From inside, looking out: the picture everybody paddles out for. The deeper the
            // rider sits, the less room there is behind, so the closer the camera comes.
            float back = Math.Clamp((0.88f - rider.Phase) * wave.PhaseLength, 0.7f, 2.9f);
            Vector3 floor = wave.PointAt(rider.Along - back, 12.6f);
            Vector3 roof = wave.PointAt(rider.Along - back, BreakingWave.CeilingIndex);
            return new View(Vector3.Lerp(floor, roof, 0.46f) + new Vector3(0f, 0f, 0.3f * k), at + new Vector3(4f, 0.85f, 0.25f), 78f, 11f);
        }

        float pull = mode switch { CameraMode.Close => 0.68f, CameraMode.Drone => 2.7f, _ => 1f };
        float drop = MathF.Max(at.Y, 0f);
        Vector3 offset = mode == CameraMode.Drone
            ? new Vector3(-9f, 11f, 15f) * k
            : new Vector3(-5.6f, 1.35f, 5.0f + (0.8f * k)) * k * pull;
        Vector3 eye = at + offset;
        eye.Y = MathF.Max(eye.Y - (drop * 0.55f), 1.0f);
        Vector3 target = at + new Vector3(2.6f + (rider.Speed * 0.16f), 0.75f, -0.5f * k);
        return Lift(new View(eye, target, 60f + Math.Clamp((rider.Speed - 7f) * 1.3f, 0f, 12f) + (rider.BoostPower * 5f), rider.State == RideState.Airborne ? 4f : 6.5f), 0.7f);
    }

    /// <summary>Is the curtain of the lip between the rider and the beach?</summary>
    private static bool Covered(SurfRider rider, BreakingWave wave)
    {
        if (rider.InBarrel)
        {
            return true;
        }

        if (rider.Phase is < 0.38f or > 1.02f)
        {
            return false;
        }

        Vector3 lip = wave.PointAt(rider.Along - 1f, BreakingWave.LipIndex);
        return rider.Position.Z < lip.Z - 0.1f && lip.Y < rider.Position.Y + 1.3f;
    }

    /// <summary>Keeps a view out of the water.</summary>
    private View Lift(View view, float clearance)
    {
        Vector3 eye = view.Eye;
        BreakingWave wave = _run.Break.Wave;
        float surface = _run.Break.State == WaveState.Lull ? _run.Sea.HeightAt(eye.X, eye.Z) : wave.PointAt(eye.X, wave.IndexUnder(eye.X, eye.Z)).Y;
        return view with { Eye = eye with { Y = MathF.Max(eye.Y, surface + clearance) } };
    }

    protected override View Cinematic(int cut)
    {
        SurfRider rider = _run.Rider;
        Vector3 at = rider.Position;
        float k = MathF.Max(_size, 0.9f);
        View view = (cut % 5) switch
        {
            0 => new View(at + new Vector3(9f * k, 1.1f, 3.2f * k), at + new Vector3(-1f, 0.7f, 0f), 44f, 7f),
            1 => new View(at + new Vector3(-3f, 1.0f, 12f * k), at + new Vector3(1f, 0.8f * k, -1f), 40f, 7f),
            2 => new View(at + new Vector3(4f, 13f * k, 17f * k), at, 46f, 4f),
            3 => new View(at + new Vector3(-6.5f, 0.8f, 4.4f * k), at + new Vector3(3f, 1f, -1f), 66f, 8f),
            _ => new View(at + new Vector3(26f, 3.2f, 21f * k), at + new Vector3(0f, 1.1f, 0f), 26f, 5f),
        };
        return Lift(view, 0.6f) with { Anchor = new Vector3(at.X, 0f, _run.Break.Wave.CrestZ) };
    }

    protected override void React(in GameEvent item)
    {
        base.React(item);
        if (item.Kind == EventKind.BarrelExit && item.Strength > 0.2f)
        {
            // The spit: air trapped in the tube comes out with the rider.
            Vector3 from = item.Position + new Vector3(-3f, 0.9f, 0.2f);
            for (int i = 0; i < 46; i++)
            {
                Spray.Emit(i % 3 == 0 ? SprayKind.Mist : SprayKind.Sheet, from, new Vector3(9f + (Spray.Chance() * 9f), 0.4f + Spray.Jitter(), 6f + (Spray.Jitter() * 1.6f)), 0.6f * _size, 0.8f + (Spray.Chance() * 0.5f), 3f, 1.5f, 1.2f);
            }
        }
    }
}
