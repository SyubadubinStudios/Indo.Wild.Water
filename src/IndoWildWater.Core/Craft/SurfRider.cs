using System.Numerics;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Water;
using ThreeNet.Effects;

namespace IndoWildWater.Core.Craft;

public enum RideState
{
    /// <summary>Sitting outside, waiting for a set.</summary>
    Waiting,

    /// <summary>Paddling to match the wave.</summary>
    Paddling,

    /// <summary>On their feet.</summary>
    Riding,

    Airborne,

    /// <summary>Under water, holding their breath.</summary>
    Wipeout,

    /// <summary>Came off the wave on purpose or because it ran out.</summary>
    KickedOut,
}

/// <summary>
/// A surfer on a <see cref="BreakingWave"/>. On the wave the rider is a point on a
/// curved sheet - how far along the crest, how far down the profile - with a heading
/// and a speed; in the air a body under gravity.
/// </summary>
/// <remarks>
/// Speed comes from two places, as it does in the sea: from height, by dropping down
/// the face, and from the pocket, the steep water just ahead of the break. Outrun the
/// pocket and the shoulder goes flat; fall behind and the lip lands on your head.
/// Trimming in between is stable without steering, which is what makes it playable.
/// </remarks>
public sealed class SurfRider
{
    /// <summary>Mid face, where a rider trims with no input.</summary>
    public const float TrimIndex = 11.9f;

    private readonly SurfBreak _break;
    private readonly EventQueue? _events;
    private float _takeOffClock;
    private float _pumpPhase;
    private float _rail;
    private float _stateClock;
    private float _wobble;
    private Vector3 _airVelocity;
    private Quaternion _airBase = Quaternion.Identity;

    public SurfRider(SurfBreak surf, CraftSpec spec, CraftStats stats, Handling handling, EventQueue? events = null)
    {
        _break = surf;
        Spec = spec;
        Stats = stats;
        Handling = handling;
        _events = events;
        LineUp();
    }

    public CraftSpec Spec { get; }

    public CraftStats Stats { get; }

    public Handling Handling { get; set; }

    public RideState State { get; private set; }

    public Vector3 Position { get; private set; }

    public Vector3 Velocity { get; private set; }

    public Quaternion Orientation { get; private set; } = Quaternion.Identity;

    /// <summary>Position along the crest.</summary>
    public float Along { get; private set; }

    /// <summary>Position on the profile: 5 is the crest, 8 the lip, 14 the trough.</summary>
    public float Index { get; private set; } = TrimIndex;

    /// <summary>Heading on the face: 0 with the break, positive down, negative up.</summary>
    public float Heading { get; private set; }

    /// <summary>Rate of turn, for lean and spray.</summary>
    public float Turn { get; private set; }

    /// <summary>Speed over the water, in metres per second.</summary>
    public float Speed { get; private set; }

    /// <summary>Place in the life of the wave: under 0 ahead of the break, 0.45 in the barrel, over 1 caught.</summary>
    public float Phase => _break.Wave.PhaseAt(Along);

    /// <summary>The lip is over the rider.</summary>
    public bool InBarrel { get; private set; }

    public float BarrelTime { get; private set; }

    public float AirTime { get; private set; }

    /// <summary>Yaw turned in the air, in radians.</summary>
    public float AirSpin { get; private set; }

    /// <summary>Pitch turned in the air, in radians.</summary>
    public float AirFlip { get; private set; }

    /// <summary>0 is steady; at 1 the rider falls.</summary>
    public float Imbalance { get; private set; }

    /// <summary>Seconds spent on this wave.</summary>
    public float RideTime { get; private set; }

    public float BoostPower { get; set; }

    public float SkillEase { get; set; }

    /// <summary>How long the wait for a wave has left, for the HUD.</summary>
    public float StateTime => _stateClock;

    /// <summary>Quality of the last landing, 0..1.</summary>
    public float LandingQuality { get; private set; }

    /// <summary>How far the wave has to come before standing up is right: 0 too early, 1 now.</summary>
    public float TakeOffWindow { get; private set; }

    /// <summary>Back out behind the break, waiting.</summary>
    public void LineUp()
    {
        Set(RideState.Waiting);
        Along = 15f;
        Heading = 0f;
        Speed = 0f;
        Imbalance = 0f;
        InBarrel = false;
        BarrelTime = RideTime = 0f;
        Velocity = Vector3.Zero;
        Position = new Vector3(Along, 0f, SurfBreak.TakeOffZ + 4f);
    }

    public void Step(float dt, in PlayerInput input)
    {
        _stateClock += dt;
        switch (State)
        {
            case RideState.Waiting:
                Wait(dt, input);
                break;
            case RideState.Paddling:
                Paddle(dt, input);
                break;
            case RideState.Riding:
                Ride(dt, input);
                break;
            case RideState.Airborne:
                Fly(dt, input);
                break;
            default:
                Drift(dt);
                break;
        }
    }

    private void Set(RideState state)
    {
        State = state;
        _stateClock = 0f;
    }

    private void Wait(float dt, in PlayerInput input)
    {
        Along = Math.Clamp(Along + (input.Steer * -2f * dt), 6f, 26f);
        float z = SurfBreak.TakeOffZ + 4f;
        float height = _break.Sea.HeightAt(Along, z);
        Position = new Vector3(Along, height, z);
        Vector3 normal = _break.Sea.NormalAt(Along, z);
        Orientation = Orient(new Vector3(0.25f, 0f, 1f), normal, 0f);
        if (_break.State is WaveState.Building or WaveState.Peeling && _break.Wave.CrestZ > z - (_break.Shape.Height * 2.1f))
        {
            _takeOffClock = 0f;
            Set(RideState.Paddling);
            _events?.Add(new GameEvent(EventKind.WaveComing, Position, 1f, 0, "event.paddle"));
        }
    }

    private void Paddle(float dt, in PlayerInput input)
    {
        // The wave lifts the board from the trough to the top third of the face.
        _takeOffClock += dt;
        float effort = Handling == Handling.Arcade ? 1f : Maths.Lerp(0.45f, 1f, Maths.Saturate(input.Drive));
        float ready = _takeOffClock * effort / 1.9f;
        TakeOffWindow = Maths.Saturate(ready);
        Index = Maths.Lerp(14.4f, 10.9f, Maths.SmoothStep(0f, 1f, ready));
        Speed = Maths.Lerp(1f, _break.Shape.Speed * 0.9f, Maths.Saturate(ready));
        WavePoint point = _break.Wave.Evaluate(Along, Index);
        Position = point.Position;
        Orientation = Orient(new Vector3(0.35f, 0f, 1f), Up(point), 0f);
        Velocity = new Vector3(1f, 0f, _break.Shape.Speed);

        bool automatic = Handling == Handling.Arcade && ready > 1.18f;
        if ((input.ActionPressed && ready > 0.55f) || automatic)
        {
            float timing = automatic ? 0.55f : 1f - Maths.Saturate(MathF.Abs(ready - 1f) / 0.5f);
            Speed = _break.Shape.Speed * Maths.Lerp(0.85f, 1.35f, timing);
            Heading = 0.85f;
            Index = MathF.Max(Index, 10.9f);
            Imbalance = 0.35f * (1f - timing);
            RideTime = BarrelTime = 0f;
            Set(RideState.Riding);
            _events?.Add(new GameEvent(EventKind.TakeOff, Position, timing, (int)(timing * 100f), timing > 0.8f ? "event.takeoff.perfect" : "event.takeoff"));
        }
        else if (ready > 1.7f)
        {
            // Too late: the wave has gone through, or over.
            Fall(0.4f);
        }
    }

    private void Ride(float dt, in PlayerInput input)
    {
        BreakingWave wave = _break.Wave;
        RideTime += dt;
        WavePoint point = wave.Evaluate(Along, Index);
        float phase = Phase;
        float metresPerIndex = MathF.Max(point.Down.Length(), 0.12f);
        Vector3 down = point.Down / metresPerIndex;
        float steep = Math.Clamp(-down.Y, -0.2f, 1f);
        float size = MathF.Sqrt(MathF.Max(wave.Height, 0.3f) / 3f);

        // ---- turning
        float agility = Maths.Lerp(2.0f, 4.4f, Stats.Agility / 10f) * Maths.Lerp(0.75f, 1.1f, Maths.Saturate(Speed / 10f));
        float wanted = input.Steer * agility * (input.Brace ? 0.55f : 1f);
        bool hands = MathF.Abs(input.Steer) > 0.12f;
        if (!hands)
        {
            // Trim: aim for the height that keeps pace with the break.
            float error = Index - TrimHeight(phase);
            float aim = Math.Clamp(-error * 0.34f, -0.75f, 0.75f);
            float home = Maths.Wrap(aim - Heading);
            wanted = Math.Clamp(home * 3.6f, -agility, agility) * (Handling == Handling.Arcade ? 1f : 0.55f);
        }

        else if (Handling == Handling.Arcade)
        {
            // A push of the stick is a climb or a drop, not a pirouette. Turning right round
            // is a cutback, and there is only room for one out on the shoulder or with the brake on.
            bool roundhouse = phase < -0.55f || input.Drive < -0.3f || MathF.Abs(Heading) > 1.75f;
            float limit = roundhouse ? 9f : 1.22f;
            if (input.Steer > 0f && Index > 13.1f)
            {
                // The bottom of the face: the drop turns into a bottom turn by itself.
                limit = Maths.Lerp(limit, -0.25f, Maths.SmoothStep(13.1f, 14.1f, Index));
            }

            float room = limit - (Heading * MathF.Sign(input.Steer));
            wanted *= Math.Clamp(room * 2.6f, -0.6f, 1f);
        }

        _rail = Maths.Approach(_rail, wanted, 9f, dt);
        Turn = _rail;
        Heading = Maths.Wrap(Heading + (_rail * dt));
        (float sin, float cos) = MathF.SinCos(Heading);

        // ---- speed
        // Ahead of the pocket the power fades fast, behind it hardly at all: a rider who runs
        // away is slowed, one who is deep in the barrel is pushed out.
        float pocket = phase < -0.10f
            ? MathF.Exp(-MathF.Pow((phase + 0.10f) / 0.34f, 2f))
            : 1f + (0.25f * Maths.SmoothStep(0.1f, 0.6f, phase));
        pocket *= Maths.Lerp(0.45f, 1f, Maths.SmoothStep(14.6f, 12.6f, Index));
        float shoulder = Maths.SmoothStep(-2.4f, -0.5f, phase);
        float top = Maths.Lerp(8.6f, 12.4f, Stats.Speed / 10f) * size * (1f + (BoostPower * 0.32f));
        float power = pocket * 5.4f * size * MathF.Max(cos, 0.15f);
        float slope = Maths.Gravity * steep * sin * 0.62f;
        _pumpPhase += dt * (4f + Speed);
        float pump = input.Drive > 0.1f ? input.Drive * 1.5f * (0.6f + (0.4f * MathF.Sin(_pumpPhase))) * (0.3f + (0.7f * shoulder)) : 0f;
        float stall = input.Drive < -0.1f ? -input.Drive * 6.4f * size : 0f;
        float drag = 0.028f + (0.024f * (1f - (Stats.Speed / 10f)));
        float scrub = MathF.Abs(_rail) * Speed * Maths.Lerp(0.10f, 0.035f, Stats.Grip / 10f);
        float flat = (1f - shoulder) * 2.4f;
        Speed += (power + slope + pump + (BoostPower * 4f) - stall - (drag * Speed * Speed) - scrub - flat - 0.55f) * dt;
        if (Speed > top)
        {
            Speed = Maths.Approach(Speed, top, 1.6f, dt);
        }

        Speed = MathF.Max(Speed, 0.6f);

        // ---- moving over the sheet
        float drawn = _break.Shape.Speed * 0.26f * steep;
        Along += Speed * cos * dt;
        float climb = (Speed * sin * 0.72f) - (drawn * Maths.SmoothStep(8f, 11f, Index)) + (steep * 1.55f);
        Index += climb / metresPerIndex * dt;

        // As high as the wall is still a wall. Past that the wave hangs over, and so would the rider.
        float ceiling = Highest(phase);
        bool hollow = phase > 0.08f;
        if (hollow && Index < ceiling)
        {
            // The roof of the barrel. Fast and glancing it only slaps the rider down.
            float drive = -sin * Speed;
            if (phase < 0.36f && drive > (Handling == Handling.Arcade ? 2.6f : 4f))
            {
                // The lip has only just started to throw: hit it and it throws the rider too.
                Launch(wave.Evaluate(Along, BreakingWave.LipIndex), drive, cos);
                return;
            }

            if (climb < -4.4f && Handling == Handling.Simulation)
            {
                Fall(0.8f);
                return;
            }

            Index = ceiling;
            Heading = Maths.Approach(Heading, 0.25f, 14f, dt);
            Imbalance += dt * 0.6f;
        }

        if (Index > 14.35f)
        {
            Index = 14.35f;
            if (Heading > 0f && Heading < MathF.PI)
            {
                // The flat ahead of the wave is slow going.
                Speed *= MathF.Exp(-dt * 0.7f);
            }
        }

        // ---- leaving the lip
        float lift = -sin * Speed;
        if (!hollow && Index < BreakingWave.CrestIndex + 1.7f)
        {
            float need = Handling == Handling.Arcade ? 2.4f : 3.4f;
            if (lift > need && (input.Action || input.Lean != 0f || Handling == Handling.Arcade || lift > need * 1.6f))
            {
                Launch(point, lift, cos);
                return;
            }

            if (Index < BreakingWave.CrestIndex - 1.2f)
            {
                Set(RideState.KickedOut);
                Velocity = new Vector3(Speed * cos, 0f, _break.Shape.Speed * 0.3f);
                return;
            }
        }

        point = wave.Evaluate(Along, Index);
        Vector3 before = Position;
        Position = point.Position;
        Velocity = dt > 0f ? (Position - before) / dt : Velocity;
        Vector3 along = Vector3.Normalize(point.Along);
        Vector3 fall = Vector3.Normalize(point.Down);
        Vector3 forward = (along * cos) + (fall * sin);
        Orientation = Orient(forward, Up(point), Math.Clamp(-_rail * 0.16f, -0.7f, 0.7f));

        Cover(dt, wave);
        Balance(dt, input, phase);
        if (phase > (Handling == Handling.Arcade ? 1.12f : 1.0f))
        {
            Fall(0.9f);
        }
        else if (_break.State == WaveState.ClosingOut && _break.StateTime > 1.8f)
        {
            Set(RideState.KickedOut);
        }
        else if (Speed < 1.3f && phase < -2.2f)
        {
            Set(RideState.KickedOut);
        }
    }

    /// <summary>
    /// How high on the wall a board still holds. While the lip is only starting to throw that is right under it;
    /// deeper in, the wall leans over from lower and lower down.
    /// </summary>
    private static float Highest(float phase) => phase switch
    {
        < 0.30f => 10.55f,
        < 0.45f => Maths.Lerp(10.55f, 12.0f, (phase - 0.30f) / 0.15f),
        < 0.80f => Maths.Lerp(12.0f, 13.0f, (phase - 0.45f) / 0.35f),
        _ => 13.0f,
    };

    /// <summary>The faster the break is closing in, the lower and faster the line.</summary>
    private static float TrimHeight(float phase) => TrimIndex + Math.Clamp((phase + 0.1f) * 1.7f, -0.9f, 1.1f);

    private void Cover(float dt, BreakingWave wave)
    {
        Vector3 lip = wave.PointAt(Along, BreakingWave.LipIndex);
        bool covered = lip.Z > Position.Z + 0.15f && lip.Y > Position.Y + 0.7f && Phase is > 0.12f and < 1.02f;
        if (covered && !InBarrel)
        {
            BarrelTime = 0f;
            _events?.Add(new GameEvent(EventKind.BarrelEnter, Position, 1f, 0, "event.barrel"));
        }

        if (covered)
        {
            BarrelTime += dt;
        }
        else if (InBarrel)
        {
            _events?.Add(new GameEvent(EventKind.BarrelExit, Position, Maths.Saturate(BarrelTime / 3f)));
        }

        InBarrel = covered;
    }

    private void Balance(float dt, in PlayerInput input, float phase)
    {
        float stability = Maths.Lerp(0.6f, 1.5f, Stats.Stability / 10f) * (1f + (SkillEase * 0.25f));
        _wobble += dt * 1.7f;
        float disturb = (MathF.Abs(_rail) * Speed * 0.0055f) + (InBarrel && !input.Brace ? 0.16f : 0f) + (phase > 0.75f ? 0.35f : 0f);
        float sway = Handling == Handling.Simulation ? MathF.Sin(_wobble) * 0.11f : 0f;
        float ease = 0.42f + (input.Brace ? 0.30f : 0f) + (MathF.Sign(input.Lean) == -MathF.Sign(sway) && input.Lean != 0f ? 0.25f : 0f);
        float rate = ((disturb + MathF.Abs(sway)) / stability) - ease;
        Imbalance = MathF.Max(0f, Imbalance + (rate * (Handling == Handling.Arcade ? 0.55f : 1.1f) * dt));
        if (Imbalance >= 1f)
        {
            Fall(0.6f);
        }
    }

    private void Launch(in WavePoint point, float lift, float cos)
    {
        float pop = (1.6f + (BoostPower * 1.6f)) * Maths.Lerp(0.9f, 1.15f, Stats.Agility / 10f);
        // An aerial is thrown down the line, not straight up: without that the break runs on
        // underneath and the only place left to land is behind the curtain.
        float line = _break.PeelSpeed * (Handling == Handling.Arcade ? 1.08f : 0.86f);
        _airVelocity = new Vector3(MathF.Max(Speed * cos * 0.92f, line), (lift * 0.78f) + pop, _break.Shape.Speed + 1.5f);
        _airBase = Orientation;
        AirTime = AirSpin = AirFlip = 0f;
        Position = point.Position + new Vector3(0f, 0.25f, 0f);
        Set(RideState.Airborne);
        InBarrel = false;
        _events?.Add(new GameEvent(EventKind.Launch, Position, Maths.Saturate(lift / 8f)));
    }

    private void Fly(float dt, in PlayerInput input)
    {
        AirTime += dt;
        float gravity = Maths.Gravity * (Handling == Handling.Arcade ? 0.74f : 0.95f);
        _airVelocity.Y -= gravity * dt;
        Position += _airVelocity * dt;
        Velocity = _airVelocity;
        float control = Handling == Handling.Arcade ? 1f : 0.78f;
        if (MathF.Abs(input.Steer) > 0.12f)
        {
            AirSpin += ((input.Steer * 7.4f) + (AirSpin * 0.4f)) * control * dt;
        }
        else if (Handling == Handling.Arcade)
        {
            // Letting go opens the body up again: the board settles on the nearest half turn.
            AirSpin = Maths.Approach(AirSpin, MathF.Round(AirSpin / MathF.PI) * MathF.PI, 6f, dt);
        }

        AirFlip += input.Lean * 7.8f * control * dt;
        if (input.Lean == 0f && Handling == Handling.Arcade)
        {
            AirFlip = Maths.Approach(AirFlip, MathF.Round(AirFlip / MathF.Tau) * MathF.Tau, 6f, dt);
        }
        float level = Maths.Saturate(AirTime * 1.8f);
        Quaternion flat = Orient(new Vector3(1f, 0f, 0.25f), Vector3.UnitY, 0f);
        Quaternion basis = Quaternion.Slerp(_airBase, flat, level);
        Orientation = Quaternion.Normalize(basis * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -AirSpin) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -AirFlip));

        BreakingWave wave = _break.Wave;
        Along = Position.X;
        float index = wave.IndexUnder(Position.X, Position.Z);
        Vector3 surface = wave.PointAt(Position.X, index);
        if (_airVelocity.Y < 0f && Position.Y <= surface.Y + 0.05f)
        {
            Touchdown(index);
        }
        else if (AirTime > 5f)
        {
            Fall(1f);
        }
    }

    private void Touchdown(float index)
    {
        float spinError = MathF.Abs(Maths.Wrap(AirSpin)) / MathF.PI;
        // Landing switch, half a turn round, is a landing too.
        spinError = MathF.Min(spinError, MathF.Abs(1f - spinError) + 0.12f);
        float flipError = MathF.Abs(Maths.Wrap(AirFlip)) / MathF.PI;
        float phase = Phase;
        float slack = Handling == Handling.Arcade ? 0.42f : 0.26f;
        LandingQuality = Maths.Saturate(1f - (MathF.Max(spinError, flipError) / slack));
        bool safe = spinError < slack && flipError < slack && phase < 0.95f;
        if (!safe)
        {
            _events?.Add(new GameEvent(EventKind.Splash, Position, 1f));
            Fall(1f);
            return;
        }

        Index = Math.Clamp(index, BreakingWave.CrestIndex + 1.8f, 14f);
        if (phase > 0.08f)
        {
            Index = MathF.Max(Index, Highest(_break.Wave.PhaseAt(Along)));
        }

        Speed = MathF.Max(MathF.Abs(_airVelocity.X), 4f) * Maths.Lerp(0.8f, 1.05f, LandingQuality);
        Position = _break.Wave.PointAt(Along, Index);
        Heading = 0.7f;
        Imbalance = MathF.Min(Imbalance + ((1f - LandingQuality) * 0.45f), 0.85f);
        Set(RideState.Riding);
        _events?.Add(new GameEvent(EventKind.Land, Position, LandingQuality));
    }

    private void Fall(float strength)
    {
        if (State == RideState.Wipeout)
        {
            return;
        }

        InBarrel = false;
        _airVelocity = Velocity * 0.4f;
        Set(RideState.Wipeout);
        _events?.Add(new GameEvent(EventKind.Wipeout, Position, strength, 0, "event.wipeout"));
    }

    private void Drift(float dt)
    {
        _airVelocity *= MathF.Exp(-dt * 1.4f);
        Position += _airVelocity * dt;
        BreakingWave wave = _break.Wave;
        float index = wave.IndexUnder(Position.X, Position.Z);
        float surface = wave.PointAt(Position.X, index).Y;
        float depth = State == RideState.Wipeout ? MathF.Sin(Maths.Saturate(_stateClock / 2.2f) * MathF.PI) * 1.1f : 0f;
        Position = Position with { Y = Maths.Approach(Position.Y, surface - depth, 6f, dt) };
        Along = Position.X;
        Speed = Maths.Approach(Speed, 0f, 1.5f, dt);
        if (State == RideState.Wipeout)
        {
            Orientation = Quaternion.Normalize(Orientation * Quaternion.CreateFromYawPitchRoll(dt * 2.2f, dt * 3.4f, dt * 1.7f));
        }
        else
        {
            Orientation = Quaternion.Slerp(Orientation, Orient(new Vector3(0.4f, 0f, 1f), Vector3.UnitY, 0f), 1f - MathF.Exp(-3f * dt));
        }
    }

    /// <summary>The side of the sheet the rider stands on.</summary>
    private static Vector3 Up(in WavePoint point) => point.Normal;

    /// <summary>A rotation whose +z is forward and whose +y leans off the surface.</summary>
    private static Quaternion Orient(Vector3 forward, Vector3 up, float lean)
    {
        // A rider stands between the face and the vertical, not square to a wall.
        up = Vector3.Normalize(Vector3.Lerp(up, Vector3.UnitY, 0.18f));
        forward -= up * Vector3.Dot(forward, up);
        forward = Vector3.Normalize(forward.LengthSquared() > 1e-6f ? forward : Vector3.UnitZ);
        Vector3 left = Vector3.Cross(up, forward);
        Matrix4x4 basis = new(
            left.X, left.Y, left.Z, 0f,
            up.X, up.Y, up.Z, 0f,
            forward.X, forward.Y, forward.Z, 0f,
            0f, 0f, 0f, 1f);
        return Quaternion.Normalize(Quaternion.CreateFromAxisAngle(forward, lean) * Quaternion.CreateFromRotationMatrix(basis));
    }
}
