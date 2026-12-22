using System.Numerics;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Water;

namespace IndoWildWater.Core.Gameplay;

public enum SeaKind
{
    Shark,
    Manta,
    Dolphin,
    Turtle,

    /// <summary>The safety ski that keeps pace with a set and picks people up.</summary>
    Jetski,

    /// <summary>A fisherman's outrigger, anchored in the channel.</summary>
    Jukung,
}

/// <summary>An animal or a boat out at the break.</summary>
public sealed class SeaCreature
{
    public required SeaKind Kind { get; init; }

    public Vector3 Position { get; internal set; }

    /// <summary>0 faces +z, positive turns towards +x.</summary>
    public float Heading { get; internal set; }

    /// <summary>Nose up or down, for a leap.</summary>
    public float Pitch { get; internal set; }

    /// <summary>Where it is in its own rhythm: a wing beat, a leap, a lap.</summary>
    public float Phase { get; internal set; }

    /// <summary>Has already been greeted, dodged or photographed on this wave.</summary>
    public bool Met { get; internal set; }
}

/// <summary>
/// Who else is in the water at a surf break. They keep station with the wave, so there
/// is always something alive in view without a school of fish being simulated.
/// </summary>
public sealed class SeaLife
{
    private readonly SurfBreak _break;
    private readonly List<SeaCreature> _creatures = [];
    private readonly Random _random;
    private float _sharkNear;

    public SeaLife(SurfBreak surf, IReadOnlyList<SeaKind> kinds, int seed)
    {
        _break = surf;
        _random = new Random(seed + 5);
        foreach (SeaKind kind in kinds)
        {
            int count = kind == SeaKind.Dolphin ? 3 : kind == SeaKind.Jukung ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                _creatures.Add(new SeaCreature { Kind = kind, Phase = (i * 0.37f) + _random.NextSingle() });
            }
        }
    }

    public IReadOnlyList<SeaCreature> Creatures => _creatures;

    /// <summary>A shark is circling somebody who is in the water, 0..1.</summary>
    public float Threat => _sharkNear;

    /// <summary>Everybody forgets having met.</summary>
    public void NextWave()
    {
        foreach (SeaCreature creature in _creatures)
        {
            creature.Met = false;
        }
    }

    /// <summary>Moves them all and reports the encounters.</summary>
    public void Step(float dt, float clock, SurfRider rider, ScoreBoard score, EventQueue events)
    {
        bool swimming = rider.State == RideState.Wipeout;
        bool riding = rider.State is RideState.Riding or RideState.Airborne;
        _sharkNear = Maths.Approach(_sharkNear, 0f, 1.2f, dt);
        int index = 0;
        foreach (SeaCreature creature in _creatures)
        {
            index++;
            Vector3 before = creature.Position;
            Vector3 at;
            float crest = _break.Wave.CrestZ;
            float ahead = rider.Along;
            switch (creature.Kind)
            {
                case SeaKind.Shark:
                {
                    // It patrols the flat water in front of the wave, and closes in on a swimmer.
                    creature.Phase += dt * (swimming ? 0.55f : 0.16f);
                    float radius = swimming ? 5.5f : 11f;
                    (float sin, float cos) = MathF.SinCos(creature.Phase * MathF.Tau);
                    Vector3 middle = swimming ? rider.Position : new Vector3(ahead + 24f, 0f, crest + (_break.Shape.Height * 3f) + 14f);
                    at = Glide(before, middle + new Vector3(cos * radius, 0f, sin * radius), 7f, dt) with { Y = 0f };
                    at.Y = _break.Sea.HeightAt(at.X, at.Z) - 0.42f;
                    float gap = Vector3.Distance(at, rider.Position);
                    if (swimming)
                    {
                        _sharkNear = MathF.Max(_sharkNear, Maths.Saturate(1.3f - (gap / 14f)));
                    }

                    if (gap < 9f && !creature.Met && (riding || swimming))
                    {
                        creature.Met = true;
                        events.Add(new GameEvent(EventKind.Warning, at, 1f, 0, "event.shark"));
                        score.Charge(0.12f);
                    }

                    break;
                }

                case SeaKind.Manta:
                    creature.Phase += dt * 0.42f;
                    at = Glide(before, new Vector3(ahead + 13f + (4f * MathF.Sin(clock * 0.21f)), 0f, crest + (_break.Shape.Height * 1.9f) + 5f), 4f, dt);
                    at.Y = _break.Sea.HeightAt(at.X, at.Z) - 0.10f;
                    Meet(creature, at, 7f, 300, "event.manta");
                    break;

                case SeaKind.Turtle:
                    creature.Phase += dt * 0.35f;
                    at = Glide(before, new Vector3(ahead + 9f, 0f, crest + (_break.Shape.Height * 2.4f) + 12f), 1.6f, dt);
                    at.Y = _break.Sea.HeightAt(at.X, at.Z) - 0.06f;
                    Meet(creature, at, 7f, 200, "event.turtle");
                    break;

                case SeaKind.Dolphin:
                {
                    // They ride the pressure in front of the wave, and leap because they can.
                    creature.Phase += dt * 0.45f;
                    float t = creature.Phase - MathF.Floor(creature.Phase);
                    float place = ahead + 12f + (index * 3.1f);
                    at = Glide(before, new Vector3(place, 0f, crest + (_break.Shape.Height * 1.5f) + 3f + (index * 1.4f)), 9f, dt);
                    float leap = t < 0.42f ? MathF.Sin(t / 0.42f * MathF.PI) : 0f;
                    at.Y = Surface(at.X, at.Z) - 0.7f + (leap * 2.5f);
                    creature.Pitch = t < 0.42f ? -MathF.Cos(t / 0.42f * MathF.PI) * 0.8f : 0f;
                    Meet(creature, at, 10f, 250, "event.dolphin");
                    break;
                }

                case SeaKind.Jetski:
                {
                    // Outside the impact zone until it is needed.
                    Vector3 station = swimming && rider.StateTime > 1.1f
                        ? rider.Position + new Vector3(2.2f, 0f, 1.5f)
                        : new Vector3(ahead + 30f, 0f, crest + (_break.Shape.Height * 3f) + 20f + (3f * MathF.Sin(clock * 0.4f)));
                    at = Glide(before, station, 15f, dt);
                    at.Y = Surface(at.X, at.Z);
                    break;
                }

                default:
                    at = new Vector3(70f + (index * 46f), 0f, 250f + (index * 21f));
                    at.Y = Surface(at.X, at.Z);
                    break;
            }

            Vector3 travel = at - before;
            float speed = new Vector2(travel.X, travel.Z).Length() / MathF.Max(dt, 1e-4f);
            if (speed > 0.3f && speed < 60f)
            {
                float want = MathF.Atan2(travel.X, travel.Z);
                creature.Heading = Maths.Wrap(creature.Heading + (Maths.Wrap(want - creature.Heading) * MathF.Min(dt * 4f, 1f)));
            }

            creature.Position = at;

            void Meet(SeaCreature who, Vector3 where, float reach, int points, string text)
            {
                if (riding && !who.Met && Vector3.Distance(where, rider.Position) < reach)
                {
                    foreach (SeaCreature other in _creatures)
                    {
                        other.Met |= other.Kind == who.Kind;
                    }

                    score.Award(points);
                    score.Charge(0.10f);
                    events.Add(new GameEvent(EventKind.Photo, where, 1f, points, text));
                }
            }
        }
    }

    private float Surface(float x, float z) => _break.State == WaveState.Lull
        ? _break.Sea.HeightAt(x, z)
        : _break.Wave.PointAt(x, _break.Wave.IndexUnder(x, z)).Y;

    /// <summary>Swims towards a place without exceeding a speed, or appears there when it is far off.</summary>
    private static Vector3 Glide(Vector3 from, Vector3 to, float speed, float dt)
    {
        Vector2 gap = new(to.X - from.X, to.Z - from.Z);
        float distance = gap.Length();
        if (distance > 70f)
        {
            return to;
        }

        float step = MathF.Min(distance * MathF.Min(dt * 1.8f, 1f), speed * 1.7f * dt);
        return distance < 1e-3f ? to : new Vector3(from.X + (gap.X / distance * step), from.Y, from.Z + (gap.Y / distance * step));
    }
}
