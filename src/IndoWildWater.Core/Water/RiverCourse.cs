using System.Numerics;
using ThreeNet.Effects;

namespace IndoWildWater.Core.Water;

/// <summary>What stands beside the water, which decides the shape of the banks.</summary>
public enum BankKind
{
    /// <summary>Steep rock walls.</summary>
    Gorge,

    /// <summary>Soft banks and rice terraces.</summary>
    Valley,

    /// <summary>Concrete walls straight into the water.</summary>
    Canal,

    /// <summary>A street under water, building fronts at its edge.</summary>
    Street,

    /// <summary>Mud a hand above the water.</summary>
    Swamp,

    /// <summary>Open water with the shore far away.</summary>
    Lake,

    /// <summary>White terraces of a planned city.</summary>
    Terrace,
}

/// <summary>The numbers a course is grown from. Same numbers and same seed, same river.</summary>
public sealed record RiverShape
{
    public BankKind Bank { get; init; }

    public float Length { get; init; } = 1100f;

    public float HalfWidth { get; init; } = 8f;

    /// <summary>How much the width changes along the way, 0..1.</summary>
    public float WidthVariation { get; init; } = 0.25f;

    /// <summary>Fall in metres per metre outside the rapids.</summary>
    public float Slope { get; init; } = 0.006f;

    /// <summary>Speed of the quiet stretches, in metres per second.</summary>
    public float Current { get; init; } = 2.4f;

    /// <summary>How hard the course turns, 0..1.</summary>
    public float Bend { get; init; } = 0.6f;

    public int Rapids { get; init; } = 5;

    /// <summary>Violence of the rapids, 0..1.</summary>
    public float RapidPower { get; init; } = 0.6f;

    public int Drops { get; init; } = 2;

    public float DropHeight { get; init; } = 1.6f;

    /// <summary>Rocks per hundred metres of rapid.</summary>
    public float Rocks { get; init; } = 7f;

    /// <summary>Islands that split the river into a safe and a risky side.</summary>
    public int Islands { get; init; } = 2;

    /// <summary>Wave height of the quiet stretches, in metres.</summary>
    public float Chop { get; init; } = 0.06f;

    public float Depth { get; init; } = 2.2f;
}

/// <summary>A stretch of broken water.</summary>
public readonly record struct Rapid(float Start, float End, float Power)
{
    public float Length => End - Start;
}

/// <summary>A step in the river bed.</summary>
public readonly record struct Drop(float At, float Height, float Run);

/// <summary>A boulder in the current, in river coordinates.</summary>
public readonly record struct Rock(float S, float L, float Radius, int Variant);

/// <summary>An island that divides the river.</summary>
/// <param name="S">Distance along the river of its middle.</param>
/// <param name="L">Offset from the centre line.</param>
/// <param name="HalfLength">Half its length.</param>
/// <param name="HalfWidth">Half its width.</param>
/// <param name="RiskySide">-1 when the left channel is the fast one, 1 when it is the right.</param>
public readonly record struct Island(float S, float L, float HalfLength, float HalfWidth, int RiskySide)
{
    /// <summary>Below 1 is on the island.</summary>
    public float Distance(float s, float l)
    {
        float a = (s - S) / HalfLength;
        float b = (l - L) / HalfWidth;
        return MathF.Sqrt((a * a) + (b * b));
    }
}

/// <summary>A place on the river: how far down it, how far to the right, and which way it runs there.</summary>
public readonly record struct RiverSpot(float S, float L, float HalfWidth, Vector2 Tangent, float Level)
{
    /// <summary>To the right, looking downstream.</summary>
    public Vector2 Right => new(-Tangent.Y, Tangent.X);

    /// <summary>-1 on the left bank, 1 on the right.</summary>
    public float Across => L / MathF.Max(HalfWidth, 0.1f);
}

/// <summary>
/// A course grown from a <see cref="RiverShape"/>: its line, its water and its banks.
/// Physics, rivals, scenery and the water surface all read this one object.
/// </summary>
public sealed class RiverCourse
{
    /// <summary>Distance between two cross sections, in metres.</summary>
    public const float Spacing = 2f;

    private const int Columns = FlowSurface.FlowColumns;

    private readonly Vector3[] _center;
    private readonly Vector2[] _tangent;
    private readonly float[] _halfWidth;
    private readonly float[] _curvature;
    private readonly float[] _power;
    private readonly FlowCell[] _cells;
    private readonly List<Rock>[] _rockRows;
    private readonly OceanWaves? _waves;

    public RiverCourse(RiverShape shape, int seed, OceanWaves? waves = null)
    {
        Shape = shape ?? throw new ArgumentNullException(nameof(shape));
        Seed = seed;
        _waves = waves;
        Rows = Math.Max((int)(shape.Length / Spacing), 32);
        _center = new Vector3[Rows];
        _tangent = new Vector2[Rows];
        _halfWidth = new float[Rows];
        _curvature = new float[Rows];
        _power = new float[Rows];
        _cells = new FlowCell[Rows * Columns];
        _rockRows = new List<Rock>[(Rows / 8) + 1];
        for (int i = 0; i < _rockRows.Length; i++)
        {
            _rockRows[i] = [];
        }

        Random random = new(seed);
        Rapids = PlaceRapids(random);
        Drops = PlaceDrops(random);
        Islands = PlaceIslands(random);
        TraceLine(random);
        Rocks = PlaceRocks(random);
        foreach (Rock rock in Rocks)
        {
            _rockRows[Math.Clamp((int)(rock.S / Spacing) / 8, 0, _rockRows.Length - 1)].Add(rock);
        }

        Parallel.For(0, Rows, row =>
        {
            for (int column = 0; column < Columns; column++)
            {
                _cells[(row * Columns) + column] = Flow(row, ((column / (float)(Columns - 1)) * 2f) - 1f);
            }
        });
    }

    public RiverShape Shape { get; }

    public int Seed { get; }

    public int Rows { get; }

    public float Length => (Rows - 1) * Spacing;

    public IReadOnlyList<Rapid> Rapids { get; }

    public IReadOnlyList<Drop> Drops { get; }

    public IReadOnlyList<Rock> Rocks { get; }

    public IReadOnlyList<Island> Islands { get; }

    /// <summary>Seconds the water has been running. The renderer's clock is copied in, so both agree.</summary>
    public float Clock { get; set; }

    /// <summary>The open water waves of a lake, or null on a river.</summary>
    public OceanWaves? Waves => _waves;

    // ------------------------------------------------------------- the line

    public Vector3 CenterAt(float s) => Between(_center, s, Vector3.Lerp);

    public Vector2 TangentAt(float s) => Vector2.Normalize(Between(_tangent, s, Vector2.Lerp));

    public float HalfWidthAt(float s) => Between(_halfWidth, s, Maths.Lerp);

    public float CurvatureAt(float s) => Between(_curvature, s, Maths.Lerp);

    /// <summary>How violent the water is there, 0..1.</summary>
    public float PowerAt(float s) => Between(_power, s, Maths.Lerp);

    public float LevelAt(float s) => CenterAt(s).Y;

    /// <summary>World position of river coordinates, on the water's rest level.</summary>
    public Vector3 ToWorld(float s, float l)
    {
        Vector3 center = CenterAt(s);
        Vector2 tangent = TangentAt(s);
        return new Vector3(center.X - (tangent.Y * l), center.Y, center.Z + (tangent.X * l));
    }

    /// <summary>
    /// Finds river coordinates of a world position. Pass the last known distance:
    /// the search looks around it, so it costs the same on a long river as on a short one.
    /// </summary>
    public RiverSpot Locate(float x, float z, float hint)
    {
        int middle = Math.Clamp((int)(hint / Spacing), 0, Rows - 1);
        int from = Math.Max(middle - 12, 0), to = Math.Min(middle + 12, Rows - 1);
        int best = middle;
        float nearest = float.MaxValue;
        Vector2 point = new(x, z);
        for (int i = from; i <= to; i++)
        {
            float distance = Vector2.DistanceSquared(point, new Vector2(_center[i].X, _center[i].Z));
            if (distance < nearest)
            {
                nearest = distance;
                best = i;
            }
        }

        Vector2 offset = point - new Vector2(_center[best].X, _center[best].Z);
        // On a bend the rows fan out, so a step along the outside is a smaller step in s.
        float along = Vector2.Dot(offset, _tangent[best]);
        float lateral = Vector2.Dot(offset, new Vector2(-_tangent[best].Y, _tangent[best].X));
        along /= MathF.Max(1f - (_curvature[best] * lateral), 0.3f);
        float s = Math.Clamp((best * Spacing) + along, 0f, Length);
        Vector3 center = CenterAt(s);
        Vector2 tangent = TangentAt(s);
        float l = Vector2.Dot(point - new Vector2(center.X, center.Z), new Vector2(-tangent.Y, tangent.X));
        return new RiverSpot(s, l, HalfWidthAt(s), tangent, center.Y);
    }

    /// <summary>Finds a position with no idea where it is. Slow; for the first call only.</summary>
    public RiverSpot LocateAnywhere(float x, float z)
    {
        int best = 0;
        float nearest = float.MaxValue;
        for (int i = 0; i < Rows; i++)
        {
            float distance = Vector2.DistanceSquared(new Vector2(x, z), new Vector2(_center[i].X, _center[i].Z));
            if (distance < nearest)
            {
                nearest = distance;
                best = i;
            }
        }

        return Locate(x, z, best * Spacing);
    }

    // ------------------------------------------------------------ the water

    /// <summary>The flow map cell for a row, as the renderer wants it.</summary>
    public FlowCell Cell(int row, float across)
    {
        int column = (int)MathF.Round(((across + 1f) * 0.5f) * (Columns - 1));
        return _cells[(Math.Clamp(row, 0, Rows - 1) * Columns) + Math.Clamp(column, 0, Columns - 1)];
    }

    /// <summary>The water at a spot, interpolated exactly as the shader does it.</summary>
    public FlowCell Sample(float s, float across)
    {
        float v = Math.Clamp(s / Spacing, 0f, Rows - 1.001f);
        float u = Math.Clamp((across * 0.5f) + 0.5f, 0f, 1f) * (Columns - 1.001f);
        int y = (int)v, x = (int)u;
        float fx = u - x, fy = v - y;
        FlowCell a = _cells[(y * Columns) + x], b = _cells[(y * Columns) + x + 1];
        FlowCell c = _cells[((y + 1) * Columns) + x], d = _cells[((y + 1) * Columns) + x + 1];
        return new FlowCell(
            Blend(a.Foam, b.Foam, c.Foam, d.Foam),
            Blend(a.Speed, b.Speed, c.Speed, d.Speed),
            Blend(a.Waves, b.Waves, c.Waves, d.Waves),
            Blend(a.Depth, b.Depth, c.Depth, d.Depth));

        float Blend(float p, float q, float r, float t) => Maths.Lerp(Maths.Lerp(p, q, fx), Maths.Lerp(r, t, fx), fy);
    }

    /// <summary>Height of the water at river coordinates, waves included.</summary>
    public float HeightAt(float s, float l)
    {
        float level = LevelAt(s);
        if (_waves is not null)
        {
            Vector3 world = ToWorld(s, l);
            return level + _waves.HeightAt(world.X, world.Z);
        }

        float half = HalfWidthAt(s);
        float waves = Sample(s, l / half).Waves;
        return level + (FlowSurface.Ripple(l, s, Clock).X * waves);
    }

    /// <summary>Velocity of the water, in world axes on the xz plane.</summary>
    public Vector2 VelocityAt(in RiverSpot spot)
    {
        if (Shape.Bank == BankKind.Lake)
        {
            return Vector2.Zero;
        }

        float speed = Sample(spot.S, spot.Across).Speed;
        // Bends throw the water outwards, rocks part it.
        float lateral = -CurvatureAt(spot.S) * speed * speed * 0.9f;
        foreach (Rock rock in RocksNear(spot.S))
        {
            float ds = spot.S - rock.S, dl = spot.L - rock.L;
            float reach = rock.Radius * 2.2f;
            if (ds > -reach * 1.3f && ds < rock.Radius && MathF.Abs(dl) < reach)
            {
                lateral += MathF.CopySign(speed * 0.45f * (1f - (MathF.Abs(dl) / reach)), dl);
            }
        }

        foreach (Island island in Islands)
        {
            float ahead = island.S - island.HalfLength - spot.S;
            float dl = spot.L - island.L;
            if (ahead is > 0f and < 16f && MathF.Abs(dl) < island.HalfWidth * 1.6f)
            {
                lateral += MathF.CopySign(speed * 0.35f * (1f - (ahead / 16f)), dl);
            }
        }

        return (spot.Tangent * speed) + (spot.Right * Math.Clamp(lateral, -3f, 3f));
    }

    /// <summary>The rocks within about twenty metres of a distance along the river.</summary>
    public IEnumerable<Rock> RocksNear(float s)
    {
        int bucket = Math.Clamp((int)(s / Spacing) / 8, 0, _rockRows.Length - 1);
        for (int i = Math.Max(bucket - 1, 0); i <= Math.Min(bucket + 1, _rockRows.Length - 1); i++)
        {
            foreach (Rock rock in _rockRows[i])
            {
                yield return rock;
            }
        }
    }

    // ------------------------------------------------------------ the banks

    /// <summary>Height of the ground at river coordinates, under water or beside it.</summary>
    public float GroundAt(float s, float l)
    {
        float level = LevelAt(s);
        float half = HalfWidthAt(s);
        float d = MathF.Abs(l) - half;
        float side = MathF.Sign(l);
        float ground;
        if (d < 0f)
        {
            float a = Math.Clamp(l / half, -1f, 1f);
            ground = level - BedDepth(a, s);
            foreach (Island island in Islands)
            {
                float distance = island.Distance(s, l);
                if (distance < 1.5f)
                {
                    float lift = Maths.SmoothStep(1.35f, 0.35f, distance);
                    ground = Maths.Lerp(ground, level + 0.7f + (0.5f * Maths.Noise(s * 0.3f, l * 0.3f, Seed)), lift);
                }
            }

            return ground;
        }

        float rough = Maths.Fractal((s * 0.045f) + (side * 40f), d * 0.06f, Seed);
        switch (Shape.Bank)
        {
            case BankKind.Gorge:
            {
                float wall = Maths.SmoothStep(3f, 26f, d + (rough * 6f)) * (24f + (12f * Maths.Noise(s * 0.012f, side, Seed + 3)));
                return level - 0.3f + (d * 0.32f) + wall + (rough * 1.6f * Maths.Saturate(d / 6f));
            }

            case BankKind.Canal:
            {
                float top = 2.7f;
                return level + (d < 0.35f ? Maths.Lerp(-Shape.Depth, top, d / 0.35f) : top + (MathF.Max(d - 40f, 0f) * 0.05f));
            }

            case BankKind.Street:
                return level + 0.22f - (0.6f * (1f - Maths.Saturate(d / 1.2f))) + (MathF.Max(d - 55f, 0f) * 0.04f);

            case BankKind.Swamp:
                return level - 0.45f + (Maths.Saturate(d / 7f) * 0.95f) + (rough * 0.55f * Maths.Saturate(d / 8f)) + (MathF.Max(d - 60f, 0f) * 0.08f);

            case BankKind.Terrace:
            {
                float step = MathF.Floor(MathF.Max(d - 1f, 0f) / 9f);
                float rise = Maths.SmoothStep(0f, 0.8f, d - 1f - (step * 9f));
                return level + (d < 1f ? Maths.Lerp(-0.5f, 0.6f, d) : 0.6f + (MathF.Min(step + rise, 4f) * 1.3f));
            }

            case BankKind.Lake:
            {
                float hill = Maths.SmoothStep(6f, 90f, d) * (34f + (26f * Maths.Noise(s * 0.006f, side, Seed + 9)));
                return level - 0.8f + (d * 0.12f) + hill + (rough * 3f * Maths.Saturate(d / 20f));
            }

            default:
            {
                // Rice terraces: a slope cut into level steps with a rounded lip.
                float slope = MathF.Max((d - 5f + (rough * 7f)) * 0.30f, 0f);
                float step = MathF.Floor(slope / 1.5f);
                float within = (slope / 1.5f) - step;
                float terrace = (step + Maths.SmoothStep(0.72f, 1f, within)) * 1.5f;
                return level - 0.35f + (Maths.Saturate(d / 4f) * 1.5f) + MathF.Min(terrace, 26f);
            }
        }
    }

    private float BedDepth(float across, float s)
    {
        float round = Shape.Bank is BankKind.Canal or BankKind.Street ? 1f - (0.15f * across * across) : 1f - MathF.Pow(MathF.Abs(across), 2.6f);
        float shallow = 1f - (0.35f * PowerAt(s));
        return MathF.Max(Shape.Depth * round * shallow, 0f) + 0.05f;
    }

    // -------------------------------------------------------------- growing

    private List<Rapid> PlaceRapids(Random random)
    {
        List<Rapid> rapids = [];
        if (Shape.Rapids <= 0)
        {
            return rapids;
        }

        float room = (Shape.Length - 180f) / Shape.Rapids;
        for (int i = 0; i < Shape.Rapids; i++)
        {
            float length = room * (0.42f + (0.28f * random.NextSingle()));
            float start = 110f + (room * i) + ((room - length) * random.NextSingle() * 0.7f);
            // They get worse on the way down, so the finish is the hard part.
            float power = Shape.RapidPower * (0.62f + (0.38f * (i + 1f) / Shape.Rapids)) * (0.9f + (0.2f * random.NextSingle()));
            rapids.Add(new Rapid(start, start + length, Math.Clamp(power, 0.05f, 1f)));
        }

        return rapids;
    }

    private List<Drop> PlaceDrops(Random random)
    {
        List<Drop> drops = [];
        for (int i = 0; i < Shape.Drops; i++)
        {
            float share = (i + 1f) / (Shape.Drops + 1f);
            float at = (Shape.Length * share) + ((random.NextSingle() - 0.5f) * 50f);
            float height = Shape.DropHeight * (0.75f + (0.5f * share));
            drops.Add(new Drop(MathF.Round(at / Spacing) * Spacing, height, 4f));
        }

        return drops;
    }

    private List<Island> PlaceIslands(Random random)
    {
        List<Island> islands = [];
        for (int i = 0; i < Shape.Islands; i++)
        {
            float at = Shape.Length * (i + 0.72f) / (Shape.Islands + 0.6f);
            foreach (Drop drop in Drops)
            {
                if (MathF.Abs(drop.At - at) < 62f)
                {
                    at = drop.At + 66f;
                }
            }

            if (at > Shape.Length - 120f)
            {
                continue;
            }

            int risky = random.Next(2) == 0 ? -1 : 1;
            islands.Add(new Island(at, risky * Shape.HalfWidth * 0.18f, 24f + (random.NextSingle() * 14f), Shape.HalfWidth * 0.34f, risky));
        }

        return islands;
    }

    private void TraceLine(Random random)
    {
        float phase = random.NextSingle() * 100f;
        float heading = 0f;
        Vector3 at = Vector3.Zero;
        // Tight enough to be a river, never so tight that the banks fold over themselves.
        float limit = Maths.Lerp(1f / 320f, 1f / 62f, Shape.Bend);
        for (int row = 0; row < Rows; row++)
        {
            float s = row * Spacing;
            float power = 0f;
            foreach (Rapid rapid in Rapids)
            {
                float fade = MathF.Min(14f, rapid.Length * 0.25f);
                power = MathF.Max(power, rapid.Power * Maths.SmoothStep(rapid.Start, rapid.Start + fade, s) * (1f - Maths.SmoothStep(rapid.End - fade, rapid.End, s)));
            }

            float fall = Shape.Slope + (power * power * 0.030f);
            foreach (Drop drop in Drops)
            {
                float t = (s - drop.At) / drop.Run;
                if (t is >= 0f and < 1f)
                {
                    fall += drop.Height / drop.Run;
                }

                float near = MathF.Abs(s - drop.At);
                if (near < 18f)
                {
                    power = MathF.Max(power, Maths.Lerp(0.7f, 0.2f, near / 18f) * (s > drop.At ? 1f : 0.5f));
                }
            }

            float width = Shape.HalfWidth * (1f + (Shape.WidthVariation * Maths.Fractal(s * 0.011f, phase, Seed)));
            width *= Maths.Lerp(1f, 0.82f, power);
            foreach (Island island in Islands)
            {
                float near = MathF.Abs(s - island.S) / (island.HalfLength * 1.35f);
                if (near < 1f)
                {
                    width += Shape.HalfWidth * 0.48f * Maths.SmoothStep(1f, 0.35f, near);
                }
            }

            _center[row] = at;
            _power[row] = power;
            _halfWidth[row] = width;
            _tangent[row] = new Vector2(MathF.Sin(heading), MathF.Cos(heading));

            float ease = Maths.SmoothStep(30f, 90f, s);
            float curve = Maths.Noise(s * 0.0085f, Seed + 5) + (0.6f * Maths.Noise(s * 0.019f, Seed + 6));
            // Lean back towards the general direction, or a long river could cross itself.
            curve = Math.Clamp(curve - (heading * 0.55f), -1f, 1f) * limit * ease;
            _curvature[row] = curve;
            heading += curve * Spacing;
            at += new Vector3(MathF.Sin(heading) * Spacing, -fall * Spacing, MathF.Cos(heading) * Spacing);
        }

        // Turning towards +x is turning left here, while L grows to the right.
        for (int row = 0; row < Rows; row++)
        {
            _curvature[row] = -_curvature[row];
        }
    }

    private List<Rock> PlaceRocks(Random random)
    {
        List<Rock> rocks = [];
        foreach (Rapid rapid in Rapids)
        {
            int count = (int)MathF.Round(rapid.Length / 100f * Shape.Rocks * (0.5f + rapid.Power));
            for (int i = 0; i < count; i++)
            {
                float s = rapid.Start + (rapid.Length * (i + random.NextSingle()) / count);
                float half = HalfWidthAt(s);
                float radius = 0.55f + (random.NextSingle() * random.NextSingle() * 1.5f);
                float l = ((random.NextSingle() * 2f) - 1f) * (half - 0.4f);
                if (IsFree(s, l, radius, half))
                {
                    rocks.Add(new Rock(s, l, radius, random.Next(4)));
                }
            }
        }

        if (Shape.Rocks > 0f)
        {
            // Boulders along the edges, where a line gets punished for cutting the corner.
            for (float s = 30f; s < Length - 30f; s += 9f + (random.NextSingle() * 16f))
            {
                float half = HalfWidthAt(s);
                float radius = 0.7f + (random.NextSingle() * 1.2f);
                // Beside an island the channel is half as wide, and that is narrow enough.
                if (Islands.Any(island => MathF.Abs(island.S - s) < island.HalfLength + 12f))
                {
                    continue;
                }

                rocks.Add(new Rock(s, (half - (radius * 0.25f)) * (random.Next(2) == 0 ? -1f : 1f), radius, random.Next(4)));
            }
        }

        return rocks;

        bool IsFree(float s, float l, float radius, float half)
        {
            foreach (Drop drop in Drops)
            {
                if (s > drop.At - 12f && s < drop.At + 16f)
                {
                    return false;
                }
            }

            foreach (Island island in Islands)
            {
                if (MathF.Abs(island.S - s) < island.HalfLength + 9f)
                {
                    return false;
                }
            }

            // A raft must always fit through somewhere: rocks close together share one side.
            foreach (Rock other in rocks)
            {
                if (MathF.Abs(other.S - s) < 9f && MathF.Abs(other.L - l) < other.Radius + radius + 3.2f && MathF.Abs(other.L - l) > 0.8f)
                {
                    return false;
                }
            }

            return MathF.Abs(l) + radius < half + 1f;
        }
    }

    /// <summary>What the water does at one cell of the flow map.</summary>
    private FlowCell Flow(int row, float across)
    {
        float s = row * Spacing;
        float half = _halfWidth[row];
        float l = across * half;
        float power = _power[row];
        float edge = MathF.Abs(across);
        float depth = BedDepth(across, s);
        float squeeze = Shape.HalfWidth / MathF.Max(half, 1f);
        float speed = Shape.Current * squeeze * (1f + (1.15f * power)) * (1f - (0.72f * edge * edge * edge));
        float noise = Maths.Fractal(s * 0.16f, l * 0.35f, Seed + 21);
        float foam = MathF.Pow(power, 1.35f) * (0.62f + (0.75f * noise));
        float waves = Shape.Chop + (power * 0.52f * (1f - (0.55f * edge)));

        foreach (Drop drop in Drops)
        {
            float past = s - drop.At;
            if (past is > -10f and < 26f)
            {
                speed += past < 4f ? 2.2f * Maths.SmoothStep(-10f, 2f, past) : 2.2f * (1f - Maths.SmoothStep(4f, 26f, past));
                float boil = Maths.SmoothStep(0f, 4f, past) * (1f - Maths.SmoothStep(8f, 24f, past));
                foam += boil * (0.75f + (0.3f * noise));
                waves += boil * 0.22f * drop.Height;
            }
        }

        foreach (Rock rock in RocksNear(s))
        {
            float ds = s - rock.S, dl = l - rock.L;
            if (ds > 0f && ds < rock.Radius * 11f)
            {
                float wide = rock.Radius * (0.9f + (ds * 0.10f));
                float inside = Maths.Saturate(1f - (MathF.Abs(dl) / (wide * 1.5f)));
                float fade = 1f - (ds / (rock.Radius * 11f));
                speed *= 1f - (0.78f * inside * fade);
                foam += (0.25f + (0.75f * power)) * fade * Maths.SmoothStep(0f, 0.5f, inside) * (0.8f + (0.5f * noise));
            }
            else if (ds <= 0f && ds > -rock.Radius * 2.2f && MathF.Abs(dl) < rock.Radius * 1.6f)
            {
                foam += 0.42f * power * (1f + (ds / (rock.Radius * 2.2f)));
            }
        }

        foreach (Island island in Islands)
        {
            float distance = island.Distance(s, l);
            if (distance < 1.6f)
            {
                depth = MathF.Min(depth, Maths.Lerp(-0.6f, depth, Maths.SmoothStep(0.85f, 1.45f, distance)));
                speed *= Maths.SmoothStep(0.8f, 1.4f, distance);
                waves *= Maths.SmoothStep(0.8f, 1.5f, distance);
            }

            if (MathF.Abs(s - island.S) < island.HalfLength && MathF.Sign(l - island.L) == island.RiskySide)
            {
                speed *= 1.35f;
                foam += 0.22f;
                waves += 0.10f;
            }
        }

        if (Shape.Bank == BankKind.Lake)
        {
            speed = 0f;
        }

        return new FlowCell(Maths.Saturate(foam), MathF.Max(speed, 0f), MathF.Max(waves, 0f), depth);
    }

    private T Between<T>(T[] values, float s, Func<T, T, float, T> blend)
    {
        float v = Math.Clamp(s / Spacing, 0f, Rows - 1.001f);
        int i = (int)v;
        return blend(values[i], values[i + 1], v - i);
    }
}
