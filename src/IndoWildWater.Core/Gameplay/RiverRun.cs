using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Water;
using ThreeNet.Effects;

namespace IndoWildWater.Core.Gameplay;

/// <summary>Something adrift: a log, a drum, somebody's car.</summary>
public sealed class Floater
{
    public required string Model { get; init; }

    public required float Radius { get; init; }

    /// <summary>In kilograms, roughly. It decides who moves in a collision.</summary>
    public required float Mass { get; init; }

    public float S { get; set; }

    public float L { get; set; }

    public float Angle { get; set; }

    public float Spin { get; set; }

    /// <summary>Speed across the river from the last knock.</summary>
    public float Drift { get; set; }

    /// <summary>Speed along the river on top of the current's.</summary>
    public float Slip { get; set; }

    /// <summary>Speed of its own engine or paddle, negative upstream. Rubbish has none.</summary>
    public float Engine { get; init; }

    /// <summary>Somebody is steering it, so it keeps its bow straight and gets out of the way.</summary>
    public bool Manned { get; init; }

    /// <summary>Tells its drift apart from the others'.</summary>
    internal int Number { get; init; }

    internal bool Counted { get; set; }

    internal float Rest { get; set; }
}

public enum PickupKind
{
    Gate,
    Token,
    Trash,
    Person,
    Crew,

    /// <summary>A hidden Nusantara badge, off the obvious line.</summary>
    Badge,

    /// <summary>An animal to photograph.</summary>
    Animal,

    /// <summary>The landing of a riverside village.</summary>
    Village,
}

/// <summary>Something worth steering for.</summary>
public sealed class Pickup
{
    public required PickupKind Kind { get; init; }

    public float S { get; set; }

    public float L { get; set; }

    /// <summary>How close is close enough, in metres.</summary>
    public float Reach { get; init; } = 1.6f;

    /// <summary>Which model, which badge, which animal.</summary>
    public int Variant { get; init; }

    public bool Taken { get; set; }

    /// <summary>Went by without being taken.</summary>
    public bool Missed { get; set; }
}

/// <summary>A crocodile. It would rather be left alone.</summary>
public sealed class Crocodile
{
    public float S { get; set; }

    public float L { get; set; }

    public float Home { get; init; }

    public float HomeL { get; init; }

    public float Angle { get; set; }

    public bool Hunting { get; set; }

    public float Rest { get; set; }
}

/// <summary>A rival boat and who is in it.</summary>
public sealed class Rival
{
    public required string Name { get; init; }

    public required RiverCraft Craft { get; init; }

    public required AiPilot Pilot { get; init; }

    /// <summary>Picks clothes and boat colours.</summary>
    public int Look { get; init; }

    public bool Female { get; init; }

    public float? FinishTime { get; internal set; }

    internal int NextGate { get; set; }
}

/// <summary>A descent: from the put in to the finish, with everything that gets in the way.</summary>
public sealed class RiverRun : Run
{
    /// <summary>Distance from the end at which the finish line stands.</summary>
    public const float FinishMargin = 34f;

    private static readonly string[] Names = ["Asep", "Ujang", "Rini", "Togar", "Siska", "Yohanes", "Dayat", "Mira"];

    private readonly Random _random;
    private readonly List<Vector3> _avoid = [];
    private readonly float _start;
    private int _nextGate;
    private float _airSpin;
    private bool _wasAirborne;
    private float _rapidHits;
    private int _rapid = -1;
    private int _island = -1;
    private bool _islandRisky;
    private float _rope;
    private float _surge = -90f;
    private int _checkpoint;

    public RiverRun(RunSetup setup)
        : base(setup)
    {
        RiverShape shape = Arena.River ?? throw new ArgumentException($"{Arena.Id} is not a river.", nameof(setup));
        _random = new Random(Seed + 31);
        Lake = shape.Bank == BankKind.Lake
            ? OceanWaves.FromWind(new Vector2(0.4f, 1f), 0.14f, 16f, new Vector2(1f, 0.4f), 4.5f, Seed)
            : null;
        Course = new RiverCourse(shape, Seed, Lake);
        Craft = new RiverCraft(Course, Spec, Stats, setup.Handling, Events) { SkillEase = (setup.Skills.Balance + setup.Skills.Stamina) * 0.5f };
        _start = shape.Bank == BankKind.Lake ? 20f : 24f;
        Craft.Place(_start, 0f);

        Rivals = MakeRivals();
        Floaters = MakeFloaters();
        Pickups = MakePickups();
        Crocodiles = MakeCrocodiles();

        float par = Course.Length / (shape.Bank == BankKind.Lake ? 3.1f : shape.Current + 3.2f);
        TimeLeft = setup.Mode switch
        {
            GameMode.TimeAttack => par * 0.5f,
            GameMode.Rescue => par * 1.75f,
            _ => null,
        };
        Par = par;
        HasSurge = setup.Mode is GameMode.Tsunami or GameMode.FloodRush;
    }

    public RiverCourse Course { get; }

    /// <summary>The waves of a lake, or null on a river.</summary>
    public OceanWaves? Lake { get; }

    public RiverCraft Craft { get; }

    public IReadOnlyList<Rival> Rivals { get; }

    public IReadOnlyList<Floater> Floaters { get; }

    /// <summary>Gates, tokens, rubbish and people. Crew that falls in is added to it.</summary>
    public List<Pickup> Pickups { get; }

    public IReadOnlyList<Crocodile> Crocodiles { get; }

    /// <summary>A fair time for the course, in seconds.</summary>
    public float Par { get; }

    /// <summary>A wall of water is coming down behind the player.</summary>
    public bool HasSurge { get; }

    /// <summary>Where that wall is, in metres along the course.</summary>
    public float Surge => _surge;

    public float FinishAt => Course.Length - FinishMargin;

    public int Rescued { get; private set; }

    public int Trash { get; private set; }

    public int Tokens { get; private set; }

    public int Photos { get; private set; }

    public List<int> Badges { get; } = [];

    /// <summary>People that can still be saved, for the counter on the screen.</summary>
    public int PeopleTotal { get; private set; }

    public int TrashTotal { get; private set; }

    /// <summary>The rope is in the air, 0..1, and where it is going.</summary>
    public float Rope => _rope;

    public Pickup? RopeTarget { get; private set; }

    /// <summary>The next gate, or null after the last.</summary>
    public Pickup? NextGate { get; private set; }

    public override Vector3 PlayerPosition => Craft.Position;

    public override Quaternion PlayerOrientation => Craft.Orientation;

    public override float PlayerSpeed => Craft.Speed;

    public override float Progress => Maths.Saturate((Craft.Spot.S - _start) / (FinishAt - _start));

    public override float Intensity
    {
        get
        {
            float water = Course.PowerAt(Craft.Spot.S);
            float chase = HasSurge ? Maths.Saturate(1f - ((Craft.Spot.S - _surge) / 80f)) : 0f;
            float clock = TimeLeft is < 12f ? 0.8f : 0f;
            float race = Rivals.Count > 0 ? 0.25f : 0f;
            return Maths.Saturate(MathF.Max(MathF.Max(0.15f + race + (water * 0.6f), chase), clock) + ((Score.Multiplier - 1) * 0.04f));
        }
    }

    public override IReadOnlyList<Standing> Standings => Rivals.Count == 0
        ? []
        : [.. Rivals.Select(r => new Standing(r.Name, Order(r.Craft.Spot.S, r.FinishTime), false))
            .Append(new Standing("", Order(Craft.Spot.S, Phase == RunPhase.Finished ? Time : null), true))
            .OrderByDescending(s => s.Value)];

    /// <summary>Finished boats rank by time, the others by how far they have come.</summary>
    private static float Order(float s, float? time) => time is { } t ? 100000f - t : s;

    protected override void Advance(float dt)
    {
        Course.Clock = (float)(Clock % 3600.0);
        Lake?.Advance(dt);
        MoveFloaters(dt);
    }

    protected override void Idle(float dt)
    {
        Craft.Step(dt, new PlayerInput { Drive = Phase == RunPhase.Countdown ? Hold(Craft) : 0f });
        foreach (Rival rival in Rivals)
        {
            rival.Craft.Step(dt, Phase == RunPhase.Countdown
                ? new PlayerInput { Drive = Hold(rival.Craft) }
                : rival.Pilot.Drive(dt, rival.Craft, GateFor(rival)));
        }

        // The start is held: back paddle against the current.
        float Hold(RiverCraft craft)
        {
            Vector2 tangent = craft.Spot.Tangent;
            float along = (craft.Velocity.X * tangent.X) + (craft.Velocity.Z * tangent.Y);
            craft.Push(new Vector3(-tangent.X * along, 0f, -tangent.Y * along) * MathF.Min(dt * 6f, 1f));
            return 0f;
        }
    }

    protected override void Play(float dt, in PlayerInput input)
    {
        Craft.BoostPower = Maths.Approach(Craft.BoostPower, Boosting ? 1f : 0f, 8f, dt);
        int events = Events.Items.Count;
        Craft.Step(dt, input);
        foreach (Rival rival in Rivals)
        {
            StepRival(dt, rival);
        }

        CollideFloaters(dt);
        CollideRivals();
        StepCrocodiles(dt);
        StepPickups(dt, input);
        StepSurge(dt);
        Judge(dt, events);
        Score.Step(dt, hold: Craft.Airborne);

        if (Craft.Spot.S >= FinishAt)
        {
            if (Setup.Mode == GameMode.Rescue && Rescued * 2 < PeopleTotal)
            {
                Fail("fail.people");
            }
            else
            {
                Finish();
            }
        }
        else if (Craft.Durability <= 0f)
        {
            Fail("fail.wreck");
        }
        else if (TimeLeft <= 0f)
        {
            Fail("fail.time");
        }
    }

    // ------------------------------------------------------------- the run

    private void StepRival(float dt, Rival rival)
    {
        if (rival.FinishTime is null && rival.Craft.Spot.S >= FinishAt)
        {
            rival.FinishTime = Time;
        }

        // Out of sight a rival is worth a line of arithmetic, not a physics step.
        float gap = rival.Craft.Spot.S - Craft.Spot.S;
        PlayerInput input = rival.Pilot.Drive(dt, rival.Craft, GateFor(rival), MathF.Abs(gap) < 60f ? _avoid : null);
        // A light rubber band: a race that is over at the first bend is no race.
        rival.Craft.BoostPower = Math.Clamp((-gap - 18f) / 90f, 0f, 0.55f);
        input.Drive *= gap > 45f ? 0.72f : 1f;
        rival.Craft.Step(dt, input);
    }

    private Vector2? GateFor(Rival rival)
    {
        if (Course.Shape.Bank != BankKind.Lake)
        {
            return null;
        }

        int index = rival.NextGate;
        List<Pickup> gates = [.. Pickups.Where(p => p.Kind == PickupKind.Gate)];
        while (index < gates.Count && gates[index].S < rival.Craft.Spot.S)
        {
            index++;
        }

        rival.NextGate = index;
        return index < gates.Count ? new Vector2(gates[index].S, gates[index].L) : null;
    }

    private void MoveFloaters(float dt)
    {
        float player = Craft?.Spot.S ?? 0f;
        _avoid.Clear();
        if (Floaters is null)
        {
            return;
        }

        foreach (Floater floater in Floaters)
        {
            float gap = floater.S - player;
            if (gap < -45f || (floater.Engine != 0f && gap > 230f))
            {
                // Behind the player it has no audience: send it round again.
                floater.S = player + 110f + (_random.NextSingle() * 90f);
                floater.L = ((_random.NextSingle() * 2f) - 1f) * Course.HalfWidthAt(floater.S) * 0.75f;
                floater.Counted = false;
                floater.Slip = floater.Drift = 0f;
            }

            if (gap > 150f || floater.S > Course.Length - 8f)
            {
                continue;
            }

            float half = Course.HalfWidthAt(floater.S);
            float speed = Course.Sample(floater.S, floater.L / half).Speed;
            floater.S += ((speed * 0.55f) + floater.Slip + floater.Engine) * dt;
            floater.L += floater.Drift * dt;
            floater.Slip *= MathF.Exp(-dt * 1.1f);
            floater.Drift *= MathF.Exp(-dt * 1.1f);
            floater.Drift += Maths.Noise((float)Clock * 0.3f, floater.L * 0.1f, floater.Number) * 0.15f * dt;
            if (floater.Manned)
            {
                // Hold a lane, weave a little, come back to it after a knock.
                float lane = floater.Radius + (half * 0.42f * MathF.Sin((float)(Clock * 0.23) + floater.Mass));
                floater.Drift += Math.Clamp(lane - floater.L, -1f, 1f) * 0.9f * dt;
                floater.Spin *= MathF.Exp(-dt * 2f);
                float bow = (floater.Engine < 0f ? MathF.PI : 0f) - MathF.Atan2(floater.Drift, MathF.Max(MathF.Abs(floater.Engine), 1f));
                floater.Angle += Maths.Wrap(bow - floater.Angle) * MathF.Min(dt * 2f, 1f);
            }

            floater.Angle += floater.Spin * dt;
            floater.Rest = MathF.Max(0f, floater.Rest - dt);
            float limit = half - floater.Radius;
            if (MathF.Abs(floater.L) > limit)
            {
                floater.L = MathF.CopySign(limit, floater.L);
                floater.Drift = -floater.Drift * 0.4f;
            }

            if (gap is > -6f and < 70f)
            {
                _avoid.Add(new Vector3(floater.S, floater.L, floater.Radius));
            }
        }
    }

    private void CollideFloaters(float dt)
    {
        foreach (Floater floater in Floaters)
        {
            float gap = floater.S - Craft.Spot.S;
            if (MathF.Abs(gap) > 7f)
            {
                continue;
            }

            Vector3 at = Course.ToWorld(floater.S, floater.L);
            float reach = MathF.Max((Craft.Spec.Length - Craft.Spec.Beam) * 0.5f, 0f);
            // Closest point of the hull's spine to the thing.
            Vector3 offset = at - Craft.Position;
            float along = Math.Clamp(Vector3.Dot(offset, Craft.Forward), -reach, reach);
            Vector3 toward = offset - (Craft.Forward * along);
            float distance = MathF.Max(new Vector2(toward.X, toward.Z).Length(), 1e-3f);
            float overlap = floater.Radius + (Craft.Spec.Beam * 0.5f) - distance;
            if (overlap > 0f && !Craft.Airborne)
            {
                Vector3 n = new Vector3(toward.X, 0f, toward.Z) / distance;
                Vector2 flow = Course.VelocityAt(Course.Locate(at.X, at.Z, floater.S)) * 0.55f;
                float closing = Vector3.Dot(Craft.Velocity - new Vector3(flow.X, 0f, flow.Y), n);
                float share = floater.Mass / (floater.Mass + 260f);
                Craft.Push(-n * (MathF.Max(closing, 0f) * 1.25f * share));
                Vector2 tangent = Craft.Spot.Tangent, right = Craft.Spot.Right;
                float kick = MathF.Max(closing, 0f) * 1.2f * (1f - share);
                floater.Slip += ((n.X * tangent.X) + (n.Z * tangent.Y)) * kick;
                floater.Drift += ((n.X * right.X) + (n.Z * right.Y)) * kick;
                floater.S += ((n.X * tangent.X) + (n.Z * tangent.Y)) * overlap;
                floater.L += ((n.X * right.X) + (n.Z * right.Y)) * overlap;
                floater.Spin += (_random.NextSingle() - 0.5f) * closing;
                floater.Counted = true;
                if (closing > 1.4f && floater.Rest <= 0f)
                {
                    floater.Rest = 0.8f;
                    if (Setup.Mode == GameMode.GarbageSurf && floater.Mass < 80f)
                    {
                        // Here the rubbish is the ramp.
                        Craft.Push(new Vector3(0f, 2.6f + (closing * 0.25f), 0f));
                        Reward(TrickBook.Boof, 0.8f, at);
                    }
                    else
                    {
                        Craft.Damage((closing - 1.2f) * 0.022f * (0.4f + share));
                    }

                    Events.Add(new GameEvent(EventKind.Hit, at, Maths.Saturate(closing * (0.4f + share) / 6f)));
                }
            }
            else if (!floater.Counted && gap < -1f && distance < floater.Radius + (Craft.Spec.Beam * 0.5f) + 0.9f && Craft.Speed > 3.6f)
            {
                floater.Counted = true;
                if (Setup.Mode != GameMode.Tsunami)
                {
                    Reward(TrickBook.NearMiss, 1f, at);
                }

                Events.Add(new GameEvent(EventKind.Near, at, 0.7f));
            }
        }

        _ = dt;
    }

    private void CollideRivals()
    {
        foreach (Rival rival in Rivals)
        {
            Bump(Craft, rival.Craft);
        }

        for (int i = 0; i < Rivals.Count; i++)
        {
            for (int j = i + 1; j < Rivals.Count; j++)
            {
                Bump(Rivals[i].Craft, Rivals[j].Craft);
            }
        }

        static void Bump(RiverCraft a, RiverCraft b)
        {
            Vector3 gap = b.Position - a.Position;
            float reach = (a.Spec.Beam + b.Spec.Beam + ((a.Spec.Length + b.Spec.Length) * 0.25f)) * 0.5f;
            float distance = new Vector2(gap.X, gap.Z).Length();
            if (distance < reach && distance > 1e-3f)
            {
                Vector3 n = new Vector3(gap.X, 0f, gap.Z) / distance;
                float push = ((reach - distance) * 1.6f) + (MathF.Max(0f, Vector3.Dot(a.Velocity - b.Velocity, n)) * 0.4f);
                a.Push(-n * push * 0.5f);
                b.Push(n * push * 0.5f);
            }
        }
    }

    private void StepCrocodiles(float dt)
    {
        foreach (Crocodile croc in Crocodiles)
        {
            float ds = Craft.Spot.S - croc.S, dl = Craft.Spot.L - croc.L;
            float distance = MathF.Sqrt((ds * ds) + (dl * dl));
            croc.Rest = MathF.Max(0f, croc.Rest - dt);
            bool close = distance < 15f && croc.Rest <= 0f && MathF.Abs(croc.S - croc.Home) < 30f;
            if (close && !croc.Hunting)
            {
                Events.Add(new GameEvent(EventKind.Warning, Course.ToWorld(croc.S, croc.L), 1f, 0, "event.croc"));
            }

            croc.Hunting = close;
            (float toS, float toL) = close ? (ds, dl) : (croc.Home - croc.S, croc.HomeL - croc.L);
            float length = MathF.Max(MathF.Sqrt((toS * toS) + (toL * toL)), 0.01f);
            float speed = close ? 2.9f : 0.8f * Maths.Saturate(length / 3f);
            croc.S += toS / length * speed * dt;
            croc.L += toL / length * speed * dt;
            Vector2 tangent = Course.TangentAt(croc.S);
            float heading = MathF.Atan2((tangent.X * toS) - (tangent.Y * toL), (tangent.Y * toS) + (tangent.X * toL));
            croc.Angle += Maths.Wrap(heading - croc.Angle) * MathF.Min(dt * 3f, 1f);

            if (close && distance < 1.9f + (Craft.Spec.Beam * 0.5f))
            {
                croc.Rest = 9f;
                Vector3 at = Course.ToWorld(croc.S, croc.L);
                Vector3 away = Craft.Position - at;
                Craft.Push(Vector3.Normalize(away with { Y = 0f } + new Vector3(0.01f, 0f, 0f)) * 3.4f, 1.6f);
                Craft.Damage(0.11f);
                Score.Break();
                Events.Add(new GameEvent(EventKind.Hit, at, 1f, 0, "event.bite"));
            }
        }
    }

    /// <summary>Somebody in the water is close enough for the rope.</summary>
    public bool CanThrowRope => _rope <= 0f && !Craft.Capsized && WithinRope() is not null;

    private Pickup? WithinRope()
    {
        Pickup? person = null;
        float nearest = 8f + (Setup.Skills.Rescue * 3f);
        Vector2 here = new(Craft.Spot.S, Craft.Spot.L);
        foreach (Pickup item in Pickups)
        {
            if (!item.Taken && item.Kind is PickupKind.Person or PickupKind.Crew)
            {
                float distance = Vector2.Distance(new Vector2(item.S, item.L), here);
                if (distance < nearest)
                {
                    nearest = distance;
                    person = item;
                }
            }
        }

        return person;
    }

    private void StepPickups(float dt, in PlayerInput input)
    {
        NextGate = null;
        float s = Craft.Spot.S, l = Craft.Spot.L;
        if (_rope > 0f)
        {
            _rope = MathF.Max(0f, _rope - (dt * 1.3f));
            if (RopeTarget is { } target)
            {
                // Hand over hand towards the boat.
                target.S = Maths.Approach(target.S, s, 3.4f, dt);
                target.L = Maths.Approach(target.L, l, 3.4f, dt);
                if (_rope <= 0f || target.Taken)
                {
                    RopeTarget = null;
                    _rope = 0f;
                }
            }
        }
        else if (input.ActionPressed && !Craft.Capsized)
        {
            Pickup? person = WithinRope();
            if (person is not null)
            {
                RopeTarget = person;
                _rope = 1f;
            }
        }

        for (int i = Pickups.Count - 1; i >= 0; i--)
        {
            Pickup item = Pickups[i];
            if (item.Taken)
            {
                continue;
            }

            if (item.Kind is PickupKind.Trash or PickupKind.Crew or PickupKind.Person && item != RopeTarget)
            {
                float speed = Course.Sample(item.S, item.L / Course.HalfWidthAt(item.S)).Speed;
                float drift = item.Kind == PickupKind.Person ? 0f : item.Kind == PickupKind.Crew ? 0.75f : 0.35f;
                if (MathF.Abs(item.S - s) < 130f && item.S < FinishAt - 6f)
                {
                    item.S += speed * drift * dt;
                }
            }

            float ds = item.S - s, dl = item.L - l;
            if (item.Kind == PickupKind.Gate)
            {
                if (ds > 0f)
                {
                    NextGate = NextGate is null || NextGate.S > item.S ? item : NextGate;
                }
                else if (!item.Missed)
                {
                    PassGate(item, dl);
                }

                continue;
            }

            float reach = item.Reach + (Craft.Spec.Beam * 0.5f);
            if (MathF.Abs(ds) < reach + (Craft.Spec.Length * 0.35f) && MathF.Abs(dl) < reach)
            {
                Take(item);
            }
        }
    }

    private void PassGate(Pickup gate, float dl)
    {
        Vector3 at = Course.ToWorld(gate.S, gate.L);
        if (MathF.Abs(dl) < gate.Reach)
        {
            gate.Taken = true;
            _checkpoint++;
            Score.Award(100);
            Score.Charge(0.08f);
            Craft.Repair(0.02f);
            if (TimeLeft is { } left && Setup.Mode == GameMode.TimeAttack)
            {
                TimeLeft = left + (Par * 0.62f / MathF.Max(_nextGate, 1));
            }

            Events.Add(new GameEvent(EventKind.Gate, at, 1f, 100, null));
        }
        else
        {
            gate.Missed = true;
            Events.Add(new GameEvent(EventKind.Warning, at, 0.3f, 0, "event.gatemissed"));
        }
    }

    private void Take(Pickup item)
    {
        Vector3 at = Course.ToWorld(item.S, item.L);
        item.Taken = true;
        switch (item.Kind)
        {
            case PickupKind.Token:
                Tokens++;
                Score.Award(50);
                Score.Charge(0.04f);
                Events.Add(new GameEvent(EventKind.Token, at, 1f, 50));
                break;
            case PickupKind.Trash:
                Trash++;
                Score.Award(80);
                Score.Charge(0.05f);
                Events.Add(new GameEvent(EventKind.Trash, at, 1f, 80));
                break;
            case PickupKind.Person:
                Rescued++;
                Score.Award(1000);
                Events.Add(new GameEvent(EventKind.Rescue, at, 1f, 1000, "event.rescued"));
                break;
            case PickupKind.Crew:
                Craft.Board();
                Events.Add(new GameEvent(EventKind.CrewBack, at, 1f, 150, "event.crewback"));
                Score.Award(150);
                break;
            case PickupKind.Badge:
                Badges.Add(item.Variant);
                Score.Award(1500);
                Events.Add(new GameEvent(EventKind.Pickup, at, 1f, 1500, "event.badge"));
                break;
            case PickupKind.Village:
                // They have mended boats on this river for longer than there have been races.
                Craft.Repair(0.35f);
                if (Craft.Crew < Craft.Spec.Seats)
                {
                    Craft.Board();
                }

                Score.Award(400);
                Score.Charge(0.25f);
                Events.Add(new GameEvent(EventKind.Pickup, at, 1f, 400, "event.village"));
                break;
            case PickupKind.Animal:
                Photos++;
                Score.Award(600);
                Events.Add(new GameEvent(EventKind.Photo, at, 1f, 600, "event.photo"));
                break;
        }
    }

    private void StepSurge(float dt)
    {
        if (!HasSurge)
        {
            return;
        }

        // It gives a head start, then keeps a steady pace that a clean run just beats.
        float head = Setup.Mode == GameMode.Tsunami ? 16f : 9f;
        if (Time < head)
        {
            return;
        }

        float pace = Course.Length / Par * (Setup.Mode == GameMode.Tsunami ? 0.98f : 0.92f);
        float gap = Craft.Spot.S - _surge;
        // It never vanishes behind somebody fast, and it does not take back a metre from somebody slow.
        pace *= gap > 120f ? 1.45f : 1f;
        float before = gap;
        _surge += pace * dt;
        if (before > 30f && Craft.Spot.S - _surge <= 30f)
        {
            Events.Add(new GameEvent(EventKind.Warning, Craft.Position, 1f, 0, "event.surge"));
        }

        if (_surge > Craft.Spot.S)
        {
            Fail("fail.surge");
        }
    }

    /// <summary>Tricks, rapids run clean and brave lines.</summary>
    private void Judge(float dt, int from)
    {
        bool quiet = Setup.Mode == GameMode.Tsunami;
        IReadOnlyList<GameEvent> items = Events.Items;
        int count = items.Count;
        for (int i = from; i < count; i++)
        {
            GameEvent item = items[i];
            switch (item.Kind)
            {
                case EventKind.CrewLost:
                    Pickups.Add(new Pickup { Kind = PickupKind.Crew, S = Craft.Spot.S + 2f, L = Craft.Spot.L * 0.8f, Reach = 1.9f });
                    Score.Break();
                    break;
                case EventKind.Hit when item.Strength > 0.25f:
                    _rapidHits += item.Strength;
                    break;
                case EventKind.Capsize:
                    _rapidHits += 2f;
                    Score.Break();
                    break;
                case EventKind.Recover when item.Strength >= 1f && !quiet:
                    Reward(TrickBook.HipSnap, 1f, item.Position);
                    break;
            }
        }

        if (Craft.Airborne)
        {
            _airSpin = Craft.AirSpin;
        }
        else if (_wasAirborne && !Craft.Capsized && !quiet)
        {
            if (MathF.Abs(_airSpin) > 5f)
            {
                Reward(TrickBook.Spin360, 1f, Craft.Position);
            }
            else if (Craft.AirTime > 0.85f)
            {
                Reward(TrickBook.BigAir, Math.Clamp(Craft.AirTime, 0.7f, 1.5f), Craft.Position);
            }
            else if (Craft.AirTime > 0.34f)
            {
                Reward(TrickBook.Boof, Math.Clamp(Craft.AirTime * 1.6f, 0.6f, 1.2f), Craft.Position);
            }
        }

        _wasAirborne = Craft.Airborne;
        float s = Craft.Spot.S;
        int rapid = -1;
        for (int i = 0; i < Course.Rapids.Count; i++)
        {
            if (s >= Course.Rapids[i].Start && s <= Course.Rapids[i].End)
            {
                rapid = i;
            }
        }

        if (rapid != _rapid)
        {
            if (_rapid >= 0 && rapid != _rapid && _rapidHits < 0.3f && !quiet && s > Course.Rapids[_rapid].End)
            {
                Reward(TrickBook.CleanRapid, 0.7f + (Course.Rapids[_rapid].Power * 0.7f), Craft.Position);
            }

            _rapidHits = 0f;
            _rapid = rapid;
        }

        for (int i = 0; i < Course.Islands.Count; i++)
        {
            Island island = Course.Islands[i];
            if (MathF.Abs(s - island.S) < 4f)
            {
                _island = i;
                _islandRisky = MathF.Sign(Craft.Spot.L - island.L) == island.RiskySide;
            }
            else if (_island == i && s > island.S + island.HalfLength)
            {
                _island = -1;
                if (_islandRisky && !quiet && Course.Shape.Bank != BankKind.Swamp)
                {
                    Reward(TrickBook.RiskyLine, 1f, Craft.Position);
                }
            }
        }

        _ = dt;
    }

    // --------------------------------------------------------- setting it up

    private List<Rival> MakeRivals()
    {
        int count = Setup.Mode switch { GameMode.RiverRace => 5, GameMode.FloodRush => 3, _ => 0 };
        List<Rival> rivals = [];
        string[] names = [.. Names.OrderBy(_ => _random.Next())];
        string[] boats = Spec.Class == CraftClass.Raft ? ["raft", "raft", "rescueraft"] : ["kayak", "riverkayak", Spec.Id];
        float half = Course.HalfWidthAt(_start);
        for (int i = 0; i < count; i++)
        {
            CraftSpec spec = CraftCatalog.Get(boats[i % boats.Length]);
            RiverCraft craft = new(Course, spec, spec.Stats, Handling.Arcade);
            // Two abreast behind the player, then the next pair; each with a line of its own to follow.
            float side = i % 2 == 0 ? -1f : 1f;
            float lane = side * MathF.Min(half * 0.58f, 5.5f);
            float row = (i / 2 * (spec.Length + 2.5f)) + (i % 2 * 1.6f);
            craft.Place(MathF.Max(_start - 1.5f - row, 2f), lane + 0.01f);
            float skill = Math.Clamp(Setup.RivalSkill + ((i - (count / 2)) * 0.07f), 0.15f, 1f);
            rivals.Add(new Rival
            {
                Name = names[i],
                Craft = craft,
                Pilot = new AiPilot(Course, skill, side * (i < 2 ? 1.5f : 0.75f)),
                Look = _random.Next(1000),
                Female = names[i] is "Rini" or "Siska" or "Mira",
            });
        }

        return rivals;
    }

    private List<Floater> MakeFloaters()
    {
        List<Floater> floaters = [];
        if (Setup.Mode is not (GameMode.Tsunami or GameMode.Rescue))
        {
            for (int i = 0; i < Arena.Traffic.Count; i++)
            {
                string boat = Arena.Traffic[i];
                (float radius, float mass, float engine) = boat switch
                {
                    "jetski" => (0.9f, 330f, i % 2 == 0 ? 6.5f : -5.5f),
                    "fishingboat" => (1.2f, 700f, -1.1f),
                    "bambooraft" => (1.5f, 480f, 0.4f),
                    _ => (0.8f, 230f, -0.7f),
                };
                float s = 120f + (i * 55f);
                floaters.Add(new Floater { Model = boat, Radius = radius, Mass = mass, Engine = engine, Manned = true, S = s, L = Course.HalfWidthAt(s) * 0.3f * (i % 2 == 0 ? 1f : -1f) });
            }
        }

        if (Arena.Debris.Count == 0 || Arena.DebrisDensity <= 0f)
        {
            return floaters;
        }

        // Only the stretch around the player is populated; it moves along with them.
        float density = Arena.DebrisDensity * (Setup.Mode == GameMode.GarbageSurf ? 1.7f : 1f);
        int count = Math.Clamp((int)MathF.Round(density * 2.1f), 1, 14);
        for (int i = 0; i < count; i++)
        {
            string model = Arena.Debris[_random.Next(Arena.Debris.Count)];
            (float radius, float mass) = model switch
            {
                "car_a" or "car_b" => (1.45f, 900f),
                "angkot" => (1.55f, 1200f),
                "bakso" => (0.85f, 110f),
                "motorbike" => (0.65f, 105f),
                "log" => (0.8f, 260f),
                "mattress" => (0.8f, 40f),
                "drum" => (0.42f, 28f),
                "crate" => (0.45f, 22f),
                "plank" => (0.5f, 12f),
                _ => (0.4f, 10f),
            };
            float s = 80f + (i * 170f / count) + (_random.NextSingle() * 14f);
            floaters.Add(new Floater
            {
                Number = i,
                Model = model,
                Radius = radius,
                Mass = mass,
                S = s,
                L = ((_random.NextSingle() * 2f) - 1f) * Course.HalfWidthAt(s) * 0.72f,
                Angle = _random.NextSingle() * MathF.Tau,
                Spin = (_random.NextSingle() - 0.5f) * 0.5f,
            });
        }

        return floaters;
    }

    private List<Pickup> MakePickups()
    {
        List<Pickup> items = [];
        bool lake = Course.Shape.Bank == BankKind.Lake;
        float finish = FinishAt;

        bool gates = Setup.Mode is GameMode.TimeAttack or GameMode.RiverRace or GameMode.FreeRaft or GameMode.FloodRush || lake;
        if (gates)
        {
            float spacing = lake ? 62f : 105f;
            float side = 1f;
            for (float s = 95f; s < finish - 25f; s += spacing)
            {
                float half = Course.HalfWidthAt(s);
                float l = lake
                    ? side * (9f + (_random.NextSingle() * 13f))
                    : Clear(s, ((_random.NextSingle() * 2f) - 1f) * half * 0.45f);
                items.Add(new Pickup { Kind = PickupKind.Gate, S = s, L = l, Reach = lake ? 5.5f : 3.4f });
                side = -side;
            }

            _nextGate = items.Count;
        }

        for (float s = 70f; s < finish; s += 46f + (_random.NextSingle() * 30f))
        {
            // Tokens come in strings that show a line worth taking.
            float l = Clear(s, ((_random.NextSingle() * 2f) - 1f) * MathF.Min(Course.HalfWidthAt(s) * 0.55f, 24f));
            for (int i = 0; i < 3; i++)
            {
                items.Add(new Pickup { Kind = PickupKind.Token, S = s + (i * 4f), L = Clear(s + (i * 4f), l), Reach = 1.1f });
            }
        }

        if (Setup.Mode is GameMode.CleanRiver or GameMode.GarbageSurf)
        {
            for (float s = 45f; s < finish - 15f; s += 7f + (_random.NextSingle() * 8f))
            {
                float l = ((_random.NextSingle() * 2f) - 1f) * Course.HalfWidthAt(s) * 0.7f;
                items.Add(new Pickup { Kind = PickupKind.Trash, S = s, L = Clear(s, l), Reach = 1.0f, Variant = _random.Next(3) });
                TrashTotal++;
            }
        }

        if (Setup.Mode is GameMode.Rescue or GameMode.Tsunami)
        {
            int people = Setup.Mode == GameMode.Rescue ? 8 : 5;
            for (int i = 0; i < people; i++)
            {
                float s = 90f + ((finish - 150f) * (i + (_random.NextSingle() * 0.6f)) / people);
                float edge = Course.HalfWidthAt(s) * (0.45f + (_random.NextSingle() * 0.35f));
                items.Add(new Pickup { Kind = PickupKind.Person, S = s, L = Clear(s, edge * (_random.Next(2) == 0 ? -1f : 1f)), Reach = 1.9f, Variant = _random.Next(100) });
            }

            PeopleTotal = people;
        }

        if (Setup.Mode == GameMode.Expedition)
        {
            for (int i = 0; i < 5; i++)
            {
                float s = 110f + ((finish - 170f) * i / 4.6f);
                float l = Course.HalfWidthAt(s) * 0.62f * (i % 2 == 0 ? 1f : -1f);
                items.Add(new Pickup { Kind = PickupKind.Animal, S = s, L = l, Reach = 4.2f, Variant = i % 3 });
            }
        }

        for (int i = 0; i < Arena.Villages; i++)
        {
            float s = Course.Length * (i + 0.8f) / (Arena.Villages + 0.7f);
            float half = Course.HalfWidthAt(s);
            items.Add(new Pickup { Kind = PickupKind.Village, S = s, L = (half - 2.6f) * (i % 2 == 0 ? 1f : -1f), Reach = 2.8f, Variant = i });
        }

        // One badge per course, on the side of an island nobody has to take.
        if (Setup.Seed == 0 && Setup.Mode != GameMode.Tsunami)
        {
            float s, l;
            if (Course.Islands.Count > 0)
            {
                Island island = Course.Islands[^1];
                s = island.S;
                l = island.L + (island.RiskySide * (island.HalfWidth + ((Course.HalfWidthAt(s) - island.HalfWidth) * 0.42f)));
            }
            else
            {
                s = finish * 0.63f;
                l = Course.HalfWidthAt(s) * 0.72f;
            }

            items.Add(new Pickup { Kind = PickupKind.Badge, S = s, L = l, Reach = 1.5f, Variant = BadgeOf(Arena.Id) });
        }

        return items;

        float Clear(float s, float l)
        {
            float half = Course.HalfWidthAt(s);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                bool free = MathF.Abs(l) < half - 1.4f;
                foreach (Rock rock in Course.RocksNear(s))
                {
                    free &= MathF.Abs(rock.S - s) > rock.Radius + 2f || MathF.Abs(rock.L - l) > rock.Radius + 1.5f;
                }

                foreach (Island island in Course.Islands)
                {
                    free &= island.Distance(s, l) > 1.3f;
                }

                if (free)
                {
                    return l;
                }

                l = ((_random.NextSingle() * 2f) - 1f) * half * 0.7f;
            }

            return l;
        }
    }

    /// <summary>Every river arena hides the badge with its own number.</summary>
    public static int BadgeOf(string arena)
    {
        int index = 0;
        foreach (ArenaDefinition definition in ArenaCatalog.All)
        {
            if (definition.Id == arena)
            {
                return index;
            }

            index++;
        }

        return -1;
    }

    private List<Crocodile> MakeCrocodiles()
    {
        List<Crocodile> crocodiles = [];
        if (!Arena.Crocodiles)
        {
            return crocodiles;
        }

        for (float s = 170f; s < FinishAt - 60f; s += 150f + (_random.NextSingle() * 70f))
        {
            float l = Course.HalfWidthAt(s) * 0.72f * (_random.Next(2) == 0 ? -1f : 1f);
            crocodiles.Add(new Crocodile { S = s, L = l, Home = s, HomeL = l, Angle = _random.NextSingle() * MathF.Tau });
        }

        return crocodiles;
    }

    public override RunResult Result()
    {
        int place = 0;
        IReadOnlyList<Standing> standings = Standings;
        for (int i = 0; i < standings.Count; i++)
        {
            place = standings[i].IsPlayer ? i + 1 : place;
        }

        bool done = Phase == RunPhase.Finished;
        float share = Setup.Mode switch
        {
            GameMode.RiverRace or GameMode.FloodRush => place switch { 1 => 1f, 2 => 0.7f, 3 => 0.4f, _ => 0.1f },
            GameMode.Rescue or GameMode.Tsunami => PeopleTotal > 0 ? Rescued / (float)PeopleTotal * 1.15f : 1f,
            GameMode.CleanRiver => TrashTotal > 0 ? Trash / (float)TrashTotal * 1.6f : 1f,
            GameMode.GarbageSurf => Score.Total / 14000f,
            GameMode.Expedition => ((Photos / 5f) * 0.7f) + (Badges.Count > 0 ? 0.35f : 0f) + (Craft.Durability * 0.1f),
            _ => Maths.Saturate(1.5f - (Time / Par * 0.62f)),
        };
        Medal medal = !done ? Medal.None : share >= 0.9f ? Medal.Gold : share >= 0.6f ? Medal.Silver : share >= 0.3f ? Medal.Bronze : Medal.None;
        int score = Setup.Mode == GameMode.Tsunami ? Rescued * 1000 : Score.Total;
        return new RunResult
        {
            Setup = Setup,
            Completed = done,
            Medal = medal,
            Score = score,
            BestCombo = Score.BestCombo,
            Tricks = Score.Tricks,
            Time = Time,
            Place = place,
            Rescued = Rescued,
            Trash = Trash,
            Tokens = Tokens,
            Badges = [.. Badges],
            Photos = Photos,
            EcoPoints = Trash * 5,
            Experience = done ? (score / 45) + ((int)medal * 110) + (Rescued * 40) + (Badges.Count * 150) + 40 : score / 90,
            Reason = FailReason,
        };
    }
}
