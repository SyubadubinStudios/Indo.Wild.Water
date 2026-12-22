using System.Numerics;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Water;

namespace IndoWildWater.Core.Craft;

/// <summary>
/// A boat on moving water. The hull is pushed by the current, by its paddles and by
/// the slope of the water it sits on, and thrown by everything it runs into.
/// </summary>
/// <remarks>
/// It moves on the plane with full momentum and floats on springs: four points of
/// the hull sample the water, which gives it heave, pitch and roll. That is cheap
/// enough for a field of rivals and still tips a raft over in a bad hole.
/// </remarks>
public sealed class RiverCraft
{
    private readonly RiverCourse _course;
    private readonly EventQueue? _events;
    private readonly float _halfLength;
    private readonly float _halfBeam;
    private float _strokeClock;
    private float _hitCooldown;
    private float _lastWater;
    private float _airYaw;
    private float _airPeak;

    public RiverCraft(RiverCourse course, CraftSpec spec, CraftStats stats, Handling handling, EventQueue? events = null)
    {
        _course = course;
        _events = events;
        Spec = spec;
        Stats = stats;
        Handling = handling;
        _halfLength = spec.Length * 0.5f;
        _halfBeam = spec.Beam * 0.5f;
        Crew = spec.Seats;
        Place(24f, 0f);
    }

    public CraftSpec Spec { get; }

    public CraftStats Stats { get; }

    public Handling Handling { get; set; }

    public Vector3 Position { get; private set; }

    public Vector3 Velocity { get; private set; }

    /// <summary>0 faces +z; positive turns towards +x.</summary>
    public float Heading { get; private set; }

    public float YawRate { get; private set; }

    public float Pitch { get; private set; }

    public float PitchRate { get; private set; }

    /// <summary>Positive leans to the right.</summary>
    public float Roll { get; private set; }

    public float RollRate { get; private set; }

    public RiverSpot Spot { get; private set; }

    public bool Airborne { get; private set; }

    public float AirTime { get; private set; }

    /// <summary>Full turns made in the current jump, in radians.</summary>
    public float AirSpin => _airYaw;

    public bool Capsized { get; private set; }

    public float CapsizedFor { get; private set; }

    /// <summary>1 is new, 0 sinks.</summary>
    public float Durability { get; private set; } = 1f;

    /// <summary>People still aboard.</summary>
    public int Crew { get; private set; }

    /// <summary>0..1; tired arms paddle worse.</summary>
    public float Stamina { get; private set; } = 1f;

    /// <summary>Where the paddles are in their stroke, 0..1.</summary>
    public float StrokePhase => _strokeClock - MathF.Floor(_strokeClock);

    /// <summary>What the paddles are doing: 1 forward, -1 backwards, 0 resting.</summary>
    public float Paddling { get; private set; }

    /// <summary>Speed over the ground, in metres per second.</summary>
    public float Speed => new Vector2(Velocity.X, Velocity.Z).Length();

    public Vector3 Forward => new(MathF.Sin(Heading), 0f, MathF.Cos(Heading));

    /// <summary>Right hand side of the hull.</summary>
    public Vector3 Side => new(-MathF.Cos(Heading), 0f, MathF.Sin(Heading));

    public Quaternion Orientation => Quaternion.CreateFromYawPitchRoll(Heading, Pitch, Roll);

    /// <summary>Extra push from the adrenaline meter, 0..1.</summary>
    public float BoostPower { get; set; }

    /// <summary>Damping from the player's Balance and Stamina skills, 0..1. Small by design.</summary>
    public float SkillEase { get; set; }

    /// <summary>Puts the boat on the water at a place, pointing downstream and at rest.</summary>
    public void Place(float s, float l)
    {
        Vector2 tangent = _course.TangentAt(s);
        Vector3 at = _course.ToWorld(s, l);
        float water = _course.HeightAt(s, l);
        Position = at with { Y = water };
        Heading = MathF.Atan2(tangent.X, tangent.Y);
        Velocity = Vector3.Zero;
        YawRate = PitchRate = RollRate = Pitch = Roll = 0f;
        Capsized = Airborne = false;
        _lastWater = water;
        Spot = _course.Locate(at.X, at.Z, s);
    }

    public void Repair(float amount) => Durability = MathF.Min(1f, Durability + amount);

    /// <summary>Somebody climbs back in.</summary>
    public void Board() => Crew = Math.Min(Crew + 1, Spec.Seats);

    public void Push(Vector3 velocity, float spin = 0f)
    {
        Velocity += velocity;
        YawRate += spin;
    }

    public void Damage(float amount) =>
        Durability = MathF.Max(0f, Durability - (amount * Maths.Lerp(1.5f, 0.55f, Stats.Durability / 10f)));

    public void Step(float dt, in PlayerInput input)
    {
        _hitCooldown = MathF.Max(0f, _hitCooldown - dt);
        Spot = _course.Locate(Position.X, Position.Z, Spot.S);

        if (Capsized)
        {
            Tumble(dt, input);
        }

        Vector3 forward = Forward, side = Side;
        float water = Water(Vector3.Zero);
        float bow = Water(forward * _halfLength), stern = Water(-forward * _halfLength);
        float right = Water(side * _halfBeam), left = Water(-side * _halfBeam);
        float surface = (water * 0.4f) + ((bow + stern) * 0.3f);
        float surfaceSpeed = Math.Clamp((surface - _lastWater) / MathF.Max(dt, 1e-4f), -12f, 12f);
        _lastWater = surface;

        float draught = Position.Y - surface;
        if (Airborne ? draught > 0f : draught > 0.24f && Velocity.Y > surfaceSpeed + 0.8f)
        {
            Fly(dt, input);
        }
        else
        {
            if (Airborne)
            {
                Touchdown(surfaceSpeed);
            }

            Float(dt, input, surface, surfaceSpeed, bow - stern, right - left);
        }

        Position += Velocity * dt;
        Heading = Maths.Wrap(Heading + (YawRate * dt));
        Pitch += PitchRate * dt;
        Roll += RollRate * dt;
        Collide(dt);

        float effort = MathF.Abs(input.Drive) * (0.035f + (BoostPower * 0.02f));
        float rest = MathF.Abs(input.Drive) < 0.1f ? 0.09f : 0f;
        Stamina = Math.Clamp(Stamina + ((rest - (effort * (1f - (SkillEase * 0.35f)))) * dt), 0.25f, 1f);

        float Water(Vector3 offset)
        {
            RiverSpot at = _course.Locate(Position.X + offset.X, Position.Z + offset.Z, Spot.S);
            return _course.HeightAt(at.S, at.L);
        }
    }

    private void Float(float dt, in PlayerInput input, float surface, float surfaceSpeed, float along, float across)
    {
        Vector3 forward = Forward, side = Side;
        Vector2 current = _course.VelocityAt(Spot);
        Vector3 flow = new(current.X, 0f, current.Y);
        Vector3 relative = Velocity - flow;
        float ahead = Vector3.Dot(relative, forward);
        float sideways = Vector3.Dot(relative, side);
        float strength = Capsized ? 0f : (Crew / (float)Spec.Seats) * Maths.Lerp(0.62f, 1f, Stamina);

        // Paddles bite in strokes, not as a steady motor.
        bool working = MathF.Abs(input.Drive) > 0.08f || MathF.Abs(input.Steer) > 0.15f;
        Paddling = Maths.Approach(Paddling, Capsized ? 0f : working ? (MathF.Abs(input.Drive) > 0.08f ? MathF.Sign(input.Drive) : 0.6f) : 0f, 8f, dt);
        float before = StrokePhase;
        if (working)
        {
            _strokeClock += dt * (Spec.Class == CraftClass.Raft ? 0.95f : 1.25f) * (1f + (BoostPower * 0.5f));
            if (before < 0.25f && StrokePhase >= 0.25f)
            {
                _events?.Add(new GameEvent(EventKind.Stroke, Position + (side * (_strokeClock % 2f > 1f ? _halfBeam : -_halfBeam)) + (forward * 0.4f), 0.4f));
            }
        }

        float bite = 0.62f + (0.55f * MathF.Max(0f, MathF.Sin(StrokePhase * MathF.Tau)));
        float push = Maths.Lerp(2.1f, 4.4f, Stats.Acceleration / 10f);
        float drive = input.Drive * (input.Drive < 0f ? 0.7f : 1f) * push * bite * strength;
        drive += BoostPower * 3.4f;

        float glide = Maths.Lerp(0.52f, 0.26f, Stats.Speed / 10f);
        float drag = (glide * ahead) + (0.055f * ahead * MathF.Abs(ahead));
        float keel = Maths.Lerp(0.9f, 2.7f, Stats.Grip / 10f);
        Vector3 force = (forward * (drive - drag)) - (side * (sideways * keel));

        // The boat slides down the water it sits on.
        force -= forward * (along / Spec.Length * Maths.Gravity * 0.42f);
        force -= side * (across / Spec.Beam * Maths.Gravity * 0.16f);

        float sink = surface - Position.Y;
        float spring = Maths.Lerp(26f, 46f, Stats.Buoyancy / 10f);
        float lift = (sink * spring) - ((Velocity.Y - surfaceSpeed) * 7.5f);
        Velocity += new Vector3(force.X, 0f, force.Z) * dt;
        Velocity = Velocity with { Y = Velocity.Y + (Math.Clamp(lift, Handling == Handling.Arcade ? -7f : -9.4f, 42f) * dt) };

        // Turning: paddles, plus the water pushing on a hull that lies across it.
        float turn = Maths.Lerp(1.35f, 3.3f, Stats.Agility / 10f) * strength;
        float swing = -input.Steer * turn * (0.75f + (0.25f * bite));
        float slip = MathF.Abs(ahead) > 0.5f ? sideways * 0.05f * MathF.Sign(ahead) : 0f;
        YawRate += (swing + slip) * dt * 2.1f;
        YawRate *= MathF.Exp(-dt * (Handling == Handling.Arcade ? 2.2f : 1.7f));

        if (Handling == Handling.Arcade && !Capsized && MathF.Abs(input.Steer) < 0.1f && Speed > 1.2f)
        {
            // Hands off, the bow comes back to where the boat is going.
            float course = MathF.Atan2(Velocity.X, Velocity.Z);
            YawRate += Maths.Wrap(course - Heading) * 0.8f * dt;
        }

        // Trim. Positive pitch puts the bow down, so a rising bow needs a minus.
        float wantPitch = -MathF.Atan2(along, Spec.Length);
        PitchRate += (((wantPitch - Pitch) * 30f) - (PitchRate * 6.5f)) * dt;
        if (Capsized)
        {
            return;
        }

        float calm = Maths.Lerp(0.55f, 1.35f, Stats.Stability / 10f) * (input.Brace ? 1.5f : 1f) * (1f + (SkillEase * 0.2f));
        float upset = Handling == Handling.Arcade ? 0.55f : 1f;
        float wantRoll = (MathF.Atan2(across, Spec.Beam) * 0.75f) - (sideways * 0.085f * upset) - (input.Steer * YawWeight() * 0.10f) - (input.Lean * 0.20f);
        // A hull rolls towards the low side: right up means leaning left.
        RollRate += (((-wantRoll / calm) - Roll) * 22f * dt) - (RollRate * 4.2f * calm * dt);

        float limit = Handling == Handling.Arcade ? 0.98f : 0.72f;
        if (MathF.Abs(Roll) > limit)
        {
            Capsize();
        }

        float YawWeight() => MathF.Min(MathF.Abs(ahead) * 0.25f, 1f);
    }

    private void Fly(float dt, in PlayerInput input)
    {
        if (!Airborne)
        {
            Airborne = true;
            AirTime = 0f;
            _airYaw = 0f;
            _airPeak = Position.Y;
            _events?.Add(new GameEvent(EventKind.Launch, Position, Maths.Saturate(Velocity.Y / 6f)));
        }

        AirTime += dt;
        _airPeak = MathF.Max(_airPeak, Position.Y);
        Velocity = Velocity with { Y = Velocity.Y - (Maths.Gravity * (Handling == Handling.Arcade ? 0.86f : 1f) * dt) };
        float light = Spec.Class == CraftClass.Raft ? 0.35f : 1f;
        YawRate += -input.Steer * 7.5f * light * dt;
        PitchRate += ((input.Lean * 3f * light) - (Pitch * 5f) - (PitchRate * 2f)) * dt;
        RollRate += ((-Roll * 6f) - (RollRate * 2f)) * dt;
        _airYaw += YawRate * dt;
    }

    private void Touchdown(float surfaceSpeed)
    {
        Airborne = false;
        float impact = surfaceSpeed - Velocity.Y;
        float strength = Maths.Saturate(impact / 9f);
        _events?.Add(new GameEvent(EventKind.Land, Position, strength, 0, null));
        // Landing across the direction of travel is how boats end up upside down.
        Vector3 travel = Vector3.Normalize(new Vector3(Velocity.X, 0f, Velocity.Z) + (Forward * 0.01f));
        float crooked = MathF.Abs(Vector3.Dot(travel, Side));
        float shock = impact * crooked * (Handling == Handling.Arcade ? 0.10f : 0.24f) / Maths.Lerp(0.7f, 1.4f, Stats.Stability / 10f);
        RollRate += shock * MathF.CopySign(1f, Vector3.Dot(travel, Side));
        Damage(MathF.Max(0f, impact - 7f) * 0.012f);
        Velocity = Velocity with { Y = Velocity.Y * 0.25f };
    }

    private void Capsize()
    {
        Capsized = true;
        CapsizedFor = 0f;
        Damage(0.04f);
        if (Spec.Class == CraftClass.Raft && Crew > 1)
        {
            Crew--;
            _events?.Add(new GameEvent(EventKind.CrewLost, Position, 1f, 0, "event.crewlost"));
        }

        _events?.Add(new GameEvent(EventKind.Capsize, Position, 1f, 0, "event.capsize"));
    }

    private void Tumble(float dt, in PlayerInput input)
    {
        CapsizedFor += dt;
        float side = MathF.CopySign(1f, Roll);
        float down = side * 2.7f;
        RollRate += (((down - Roll) * 12f) - (RollRate * 5f)) * dt;

        // A kayak rolls up with a hip snap; anything else has to be hauled over.
        float wait = Spec.Class == CraftClass.Kayak ? 0.9f : 2.0f;
        float patience = Handling == Handling.Arcade ? 2.6f : 5.5f;
        bool snap = CapsizedFor > wait && (input.Brace || input.ActionPressed);
        if (snap || CapsizedFor > patience)
        {
            Capsized = false;
            Roll = side * 0.25f;
            RollRate = -side * 1.2f;
            Stamina = MathF.Max(0.25f, Stamina - 0.12f);
            _events?.Add(new GameEvent(EventKind.Recover, Position, snap ? 1f : 0.5f, 0, "event.recover"));
        }
    }

    private void Collide(float dt)
    {
        Vector3 forward = Forward;
        float reach = Math.Max(_halfLength - _halfBeam, 0f);
        float radius = _halfBeam;
        for (int part = -1; part <= 1; part++)
        {
            Vector3 center = Position + (forward * (reach * part));
            RiverSpot at = _course.Locate(center.X, center.Z, Spot.S);
            foreach (Rock rock in _course.RocksNear(at.S))
            {
                if (MathF.Abs(rock.S - at.S) > rock.Radius + radius + 1f)
                {
                    continue;
                }

                Vector3 rockAt = _course.ToWorld(rock.S, rock.L);
                Vector2 gap = new(center.X - rockAt.X, center.Z - rockAt.Z);
                float distance = gap.Length();
                float overlap = (rock.Radius * 0.92f) + radius - distance;
                if (overlap > 0f && Position.Y < rockAt.Y + (rock.Radius * 0.95f))
                {
                    Vector2 normal = distance > 1e-3f ? gap / distance : -at.Tangent;
                    Bounce(normal, overlap, part * reach, 0.35f);
                }
            }

            foreach (Island island in _course.Islands)
            {
                float distance = island.Distance(at.S, at.L);
                if (distance < 1.02f)
                {
                    Vector2 local = new((at.S - island.S) / (island.HalfLength * island.HalfLength), (at.L - island.L) / (island.HalfWidth * island.HalfWidth));
                    Vector2 normal = Vector2.Normalize((at.Tangent * local.X) + (at.Right * local.Y) + new Vector2(1e-5f, 0f));
                    Bounce(normal, (1.02f - distance) * island.HalfWidth, part * reach, 0.15f);
                }
            }

            float wall = at.HalfWidth - 0.25f;
            float over = MathF.Abs(at.L) + (radius * 0.8f) - wall;
            if (over > 0f)
            {
                bool hard = _course.Shape.Bank is BankKind.Canal or BankKind.Street or BankKind.Gorge or BankKind.Terrace;
                Bounce(-at.Right * MathF.Sign(at.L), MathF.Min(over, 1.5f), part * reach, hard ? 0.3f : 0.05f);
            }
        }

        if (Spot.S >= _course.Length - 4f || Spot.S <= 4f)
        {
            Velocity *= MathF.Exp(-dt * 1.5f);
        }
    }

    private void Bounce(Vector2 normal, float overlap, float arm, float restitution)
    {
        Vector3 n = new(normal.X, 0f, normal.Y);
        Position += n * overlap;
        float closing = Vector3.Dot(Velocity, n);
        if (closing >= 0f)
        {
            return;
        }

        Velocity -= n * ((1f + restitution) * closing);
        float lever = Vector3.Dot(Side, n) * arm;
        YawRate = Math.Clamp(YawRate + (lever * closing * 0.22f / _halfLength), -3.2f, 3.2f);
        float shock = -closing;
        if (shock > 1.6f && _hitCooldown <= 0f)
        {
            _hitCooldown = 0.45f;
            float absorb = Maths.Lerp(1.4f, 0.5f, Stats.Impact / 10f);
            Damage((shock - 1.4f) * 0.022f * absorb);
            RollRate += Vector3.Dot(Side, n) * shock * (Handling == Handling.Arcade ? 0.18f : 0.42f);
            _events?.Add(new GameEvent(EventKind.Hit, Position - (n * _halfBeam), Maths.Saturate(shock / 7f)));
        }
    }
}
