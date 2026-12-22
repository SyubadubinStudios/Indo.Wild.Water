using System.Numerics;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Water;

namespace IndoWildWater.Core.Gameplay;

/// <summary>
/// Steers a boat down a course the way a person does: look ahead, pick the gap,
/// aim for it. Rivals use it, and so do the tests that check a course can be run.
/// </summary>
public sealed class AiPilot
{
    private readonly RiverCourse _course;
    private readonly float _bias;
    private float _target;
    private float _think;
    private float _stuck;
    private float _free;

    /// <param name="course">The course to run.</param>
    /// <param name="skill">0..1: how far ahead it looks and how hard it paddles.</param>
    /// <param name="bias">Which side it prefers, so a field of rivals does not form a queue.</param>
    public AiPilot(RiverCourse course, float skill, float bias = 0f)
    {
        _course = course;
        Skill = skill;
        _bias = bias;
    }

    public float Skill { get; set; }

    /// <summary>Where across the river it is heading, in metres.</summary>
    public float Target => _target;

    /// <summary>Decides what to do now.</summary>
    /// <param name="dt">Seconds since the last call.</param>
    /// <param name="craft">The boat it paddles.</param>
    /// <param name="gate">The next gate to go through, or null.</param>
    /// <param name="avoid">Extra things to stay clear of, in river coordinates with a radius in z.</param>
    public PlayerInput Drive(float dt, RiverCraft craft, Vector2? gate = null, IReadOnlyList<Vector3>? avoid = null)
    {
        if (gate is { } middle)
        {
            // Everybody wants the middle of the gate, and nobody wants to sit in somebody else's lap.
            gate = middle with { Y = middle.Y + Math.Clamp(_bias * 1.3f, -1.9f, 1.9f) };
        }

        _think -= dt;
        if (_think <= 0f)
        {
            _think = Maths.Lerp(0.55f, 0.18f, Skill);
            Choose(craft, gate, avoid);
        }

        // Pinned against a rock: back off, swing round it, try the other side.
        _stuck = craft.Speed < 0.7f ? _stuck + dt : 0f;
        if (_stuck > 1.6f)
        {
            _stuck = 0f;
            _free = 1.7f;
            _target = -_target;
            _think = 2.5f;
        }

        if (_free > 0f)
        {
            _free -= dt;
            return new PlayerInput { Drive = -1f, Steer = MathF.Sign(_target - craft.Spot.L) * -0.7f, ActionPressed = craft.Capsized };
        }

        float ahead = Maths.Lerp(6f, 10f, Skill) + (craft.Speed * 0.7f);
        float s = MathF.Min(craft.Spot.S + ahead, _course.Length);
        float l = _target;
        if (gate is { } g && g.X > craft.Spot.S && g.X - craft.Spot.S < ahead)
        {
            s = g.X + 3f;
            l = g.Y;
        }

        Vector3 aim = _course.ToWorld(s, l) - craft.Position;
        // Lead with the course over ground, because the water carries the boat sideways.
        Vector3 velocity = craft.Velocity;
        float heading = MathF.Atan2(aim.X - (velocity.X * 0.35f), aim.Z - (velocity.Z * 0.35f));
        if (velocity.Length() * 0.35f > new Vector2(aim.X, aim.Z).Length())
        {
            heading = MathF.Atan2(aim.X, aim.Z);
        }

        float error = Maths.Wrap(heading - craft.Heading);
        float steer = Math.Clamp((-error * 2.2f) + (craft.YawRate * 0.55f), -1f, 1f);
        bool rough = _course.PowerAt(craft.Spot.S) > 0.55f;
        return new PlayerInput
        {
            Steer = steer,
            Drive = MathF.Abs(error) > 1.3f ? 0.25f : Maths.Lerp(0.6f, 1f, Skill),
            Brace = craft.Capsized || (rough && MathF.Abs(craft.Roll) > 0.45f),
            Lean = Math.Clamp(-craft.Roll * 1.6f, -1f, 1f),
            ActionPressed = craft.Capsized,
        };
    }

    private void Choose(RiverCraft craft, Vector2? gate, IReadOnlyList<Vector3>? avoid)
    {
        float from = craft.Spot.S;
        float look = Maths.Lerp(14f, 26f, Skill) + craft.Speed;
        float best = float.MaxValue;
        float half = _course.HalfWidthAt(MathF.Min(from + 12f, _course.Length));
        // Eleven lines across the river, and on a lake, where those are far apart, the one through the gate.
        for (int i = -5; i <= (gate is null ? 5 : 6); i++)
        {
            float cost = 0f;
            float share = i > 5 ? Math.Clamp(gate!.Value.Y / half, -0.74f, 0.74f) : i / 5f * 0.74f;
            float l = share * half;
            cost += MathF.Abs(share - (_bias * 0.35f)) * 1.1f;
            cost += MathF.Abs(l - craft.Spot.L) * 0.06f;
            foreach (Rock rock in _course.RocksNear(from + (look * 0.5f)))
            {
                float ahead = rock.S - from;
                if (ahead < 0.5f || ahead > look)
                {
                    continue;
                }

                float gap = MathF.Abs(rock.L - l) - rock.Radius - (craft.Spec.Beam * 0.5f);
                if (gap < 1.3f)
                {
                    cost += (1.3f - gap) * Maths.Lerp(9f, 3f, ahead / look);
                }
            }

            foreach (Island island in _course.Islands)
            {
                float ahead = island.S - island.HalfLength - from;
                bool alongside = from > island.S - island.HalfLength - 32f && from < island.S + island.HalfLength;
                if (alongside && MathF.Abs(l - island.L) < island.HalfWidth + 1.4f)
                {
                    cost += Maths.Lerp(16f, 5f, Maths.Saturate(ahead / 32f));
                }
            }

            if (avoid is not null)
            {
                foreach (Vector3 thing in avoid)
                {
                    float ahead = thing.X - from;
                    if (ahead is > 0f and < 22f)
                    {
                        float gap = MathF.Abs(thing.Y - l) - thing.Z - (craft.Spec.Beam * 0.5f);
                        cost += gap < 0.9f ? (0.9f - gap) * 4f * Skill : 0f;
                    }
                }
            }

            if (gate is { } g && g.X > from)
            {
                cost += MathF.Abs(g.Y - l) * 0.35f;
            }

            if (cost < best)
            {
                best = cost;
                _target = l;
            }
        }
    }
}
