using ThreeNet.Effects;

namespace IndoWildWater.Core.Water;

/// <summary>How a spot breaks.</summary>
public sealed record SurfShape
{
    /// <summary>Height of a set wave, in metres.</summary>
    public float Height { get; init; } = 3f;

    /// <summary>How much waves of a set differ, 0..1.</summary>
    public float Variation { get; init; } = 0.15f;

    /// <summary>Speed of the wave towards the shore, in metres per second.</summary>
    public float Speed { get; init; } = 6.4f;

    /// <summary>Speed of the break along the crest, in metres per second.</summary>
    public float Peel { get; init; } = 7.2f;

    /// <summary>Metres of crest between unbroken and collapsed. Long is a mellow wave with a long barrel.</summary>
    public float Section { get; init; } = 17f;

    /// <summary>Seconds a wave can be ridden before it closes out.</summary>
    public float RideTime { get; init; } = 42f;

    public float SwellHeight { get; init; } = 0.8f;

    public float SwellLength { get; init; } = 62f;

    public float Wind { get; init; } = 5f;

    /// <summary>Depth over the reef, in metres. Shallow hurts.</summary>
    public float Reef { get; init; } = 2.4f;
}

public enum WaveState
{
    /// <summary>Between sets.</summary>
    Lull,

    /// <summary>Standing up, not breaking yet.</summary>
    Building,

    /// <summary>Peeling.</summary>
    Peeling,

    /// <summary>The whole line comes down at once.</summary>
    ClosingOut,
}

/// <summary>
/// A stretch of coast that sends one wave after another. It owns the
/// <see cref="BreakingWave"/> and moves it; the rider and the renderer read it.
/// </summary>
public sealed class SurfBreak
{
    /// <summary>Where along z a wave stands up. The beach is towards +z.</summary>
    public const float TakeOffZ = 0f;

    private readonly Random _random;
    private readonly int _seed;
    private float _clock;
    private float _target;

    public SurfBreak(SurfShape shape, OceanWaves sea, int seed)
    {
        Shape = shape;
        Sea = sea;
        _seed = seed;
        _random = new Random(seed);
        Wave = new BreakingWave
        {
            NominalHeight = shape.Height,
            PhaseLength = shape.Section,
            Peel = 1f,
            Sea = sea,
        };
        Next(4f);
    }

    public SurfShape Shape { get; }

    public OceanWaves Sea { get; }

    public BreakingWave Wave { get; }

    public WaveState State { get; private set; }

    /// <summary>Which wave of the session this is, from 1.</summary>
    public int Number { get; private set; }

    /// <summary>Seconds in the current state.</summary>
    public float StateTime => _clock;

    /// <summary>Speed of the break along the crest right now.</summary>
    public float PeelSpeed { get; private set; }

    /// <summary>Seconds until the wave of the current lull stands up.</summary>
    public float Wait { get; private set; }

    /// <summary>Makes the break calm and starts the countdown to the next wave.</summary>
    public void Next(float wait)
    {
        State = WaveState.Lull;
        _clock = 0f;
        Wait = wait;
        Number++;
        _target = Shape.Height * (1f + (Shape.Variation * ((_random.NextSingle() * 2f) - 1f)));
        Wave.Height = 0.05f;
        Wave.CrestZ = TakeOffZ;
        Wave.BreakX = -9f;
        PeelSpeed = 0f;
    }

    /// <summary>Advances the wave. <paramref name="focusX"/> is what the drawn window follows.</summary>
    public void Step(float dt, float focusX)
    {
        _clock += dt;
        switch (State)
        {
            case WaveState.Lull:
                Wait -= dt;
                Wave.Height = 0.05f;
                Wave.CrestZ = TakeOffZ - (Shape.Speed * 5f);
                if (Wait <= 0f)
                {
                    State = WaveState.Building;
                    _clock = 0f;
                }

                break;

            case WaveState.Building:
            {
                const float rise = 5f;
                float t = Maths.SmoothStep(0f, 1f, _clock / rise);
                Wave.Height = Maths.Lerp(0.05f, _target, t);
                Wave.CrestZ += Shape.Speed * dt;
                // The break starts well behind the peak and catches up with it.
                Wave.BreakX = Maths.Lerp(-Shape.Section * 1.1f, 0f, Maths.Saturate((_clock - 2.6f) / 2.6f));
                PeelSpeed = Shape.Peel * Maths.Saturate((_clock - 3.2f) / 2f);
                if (_clock >= rise + 0.2f)
                {
                    State = WaveState.Peeling;
                    _clock = 0f;
                }

                break;
            }

            case WaveState.Peeling:
            {
                // Sections: the break speeds up and slows down along the reef.
                float section = Maths.Noise((Wave.BreakX * 0.021f) + (Number * 7.3f), _seed);
                PeelSpeed = Shape.Peel * (1f + (0.24f * section));
                Wave.PhaseLength = Shape.Section * (1f - (0.18f * section));
                Wave.BreakX += PeelSpeed * dt;
                Wave.CrestZ += Shape.Speed * dt;
                float age = Maths.Saturate(_clock / Shape.RideTime);
                Wave.Height = _target * (1f - (0.22f * age * age));
                if (_clock >= Shape.RideTime)
                {
                    State = WaveState.ClosingOut;
                    _clock = 0f;
                }

                break;
            }

            default:
                Wave.BreakX += Shape.Peel * 3.2f * dt;
                Wave.CrestZ += Shape.Speed * dt;
                Wave.Height = MathF.Max(Wave.Height - (dt * Shape.Height * 0.16f), 0.1f);
                break;
        }

        Wave.WindowMin = focusX - 66f;
        Wave.WindowMax = focusX + 80f;
    }
}
