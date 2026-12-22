using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Water;
using ThreeNet;
using ThreeNet.Interop;

namespace IndoWildWater.Game.Rendering;

/// <summary>Colours of the ground of an arena.</summary>
public readonly record struct GroundLook(Vector3 Grass, Vector3 Rock, Vector3 Shore, Vector3 Tint, float TintAmount, float Bare)
{
    public static GroundLook Of(ArenaDefinition arena) => arena.Scenery switch
    {
        Scenery.CliffCoast => new(new(0.075f, 0.105f, 0.032f), new(0.52f, 0.47f, 0.38f), new(0.66f, 0.57f, 0.42f), new(0.20f, 0.17f, 0.08f), 0.5f, 0.1f),
        Scenery.PalmBeach => new(new(0.045f, 0.100f, 0.026f), new(0.20f, 0.18f, 0.15f), new(0.70f, 0.61f, 0.45f), new(0.10f, 0.14f, 0.04f), 0.4f, 0f),
        Scenery.WildCoast => new(new(0.080f, 0.110f, 0.036f), new(0.17f, 0.155f, 0.14f), new(0.42f, 0.36f, 0.28f), new(0.22f, 0.19f, 0.09f), 0.55f, 0.2f),
        Scenery.Fantasy => new(new(0.060f, 0.14f, 0.11f), new(0.20f, 0.13f, 0.27f), new(0.72f, 0.52f, 0.56f), new(0.16f, 0.09f, 0.24f), 0.6f, 0.15f),
        Scenery.Village => new(new(0.075f, 0.140f, 0.026f), new(0.16f, 0.115f, 0.070f), new(0.26f, 0.22f, 0.16f), new(0.155f, 0.185f, 0.045f), 0.55f, 0f),
        Scenery.Swamp => new(new(0.040f, 0.066f, 0.022f), new(0.075f, 0.058f, 0.038f), new(0.060f, 0.048f, 0.030f), new(0.060f, 0.050f, 0.026f), 0.6f, 0f),
        Scenery.City => new(new(0.15f, 0.145f, 0.135f), new(0.25f, 0.245f, 0.23f), new(0.10f, 0.10f, 0.085f), new(0.11f, 0.11f, 0.105f), 0.6f, 0.35f),
        Scenery.FloodedCity => new(new(0.11f, 0.105f, 0.098f), new(0.20f, 0.19f, 0.18f), new(0.12f, 0.10f, 0.075f), new(0.075f, 0.075f, 0.075f), 0.5f, 0.3f),
        Scenery.PortTown => new(new(0.17f, 0.135f, 0.105f), new(0.23f, 0.21f, 0.19f), new(0.13f, 0.12f, 0.095f), new(0.12f, 0.10f, 0.085f), 0.5f, 0.3f),
        Scenery.FutureCity => new(new(0.045f, 0.110f, 0.040f), new(0.42f, 0.44f, 0.46f), new(0.40f, 0.42f, 0.43f), new(0.07f, 0.13f, 0.05f), 0.3f, 0f),
        Scenery.LakeShore => new(new(0.075f, 0.120f, 0.034f), new(0.19f, 0.165f, 0.135f), new(0.33f, 0.29f, 0.22f), new(0.15f, 0.15f, 0.06f), 0.5f, 0f),
        _ => new(new(0.040f, 0.090f, 0.020f), new(0.15f, 0.135f, 0.115f), new(0.20f, 0.17f, 0.125f), new(0.075f, 0.072f, 0.032f), 0.45f, 0.1f),
    };
}

/// <summary>The land around the water, built once from the same functions the simulation uses.</summary>
public static class Terrain
{
    public static Material CreateMaterial(Scene scene, GroundLook look, Atmosphere air, Quality quality, bool swash, bool woods) =>
        scene.CreateMaterial(MaterialOptions.Pbr(Vector4.One, 0f, 0.95f) with
        {
            Shader = scene.CreateShader(Shaders.For(Shaders.Ground, quality.Lean), name: "iww.ground"),
            OcclusionMap = NoiseTexture.Of(scene),
            CullMode = CullMode.None,
            Custom0 = new Vector4(look.Grass, quality.Detail),
            Custom1 = new Vector4(look.Rock, air.Rain * 0.85f),
            Custom2 = new Vector4(look.Shore, (swash ? 1f : 0f) + (woods ? 2f : 0f)),
            Custom3 = new Vector4(look.Tint, look.TintAmount),
        });

    /// <summary>Both banks of a river, in strips that follow it.</summary>
    public static void BuildBanks(Scene scene, RiverCourse course, Material material, GroundLook look)
    {
        float[] steps = course.Shape.Bank switch
        {
            BankKind.Canal => [0f, 0.02f, 0.18f, 0.36f, 1.2f, 3f, 6f, 10f, 16f, 25f, 40f, 65f, 110f, 200f],
            BankKind.Street => [-1.5f, 0f, 0.5f, 1.2f, 3f, 6f, 11f, 18f, 28f, 45f, 75f, 120f, 210f],
            BankKind.Terrace => [-1f, 0f, 0.5f, 1f, 1.4f, 1.8f, 5f, 10f, 10.4f, 10.8f, 15f, 19f, 19.4f, 19.8f, 28f, 28.4f, 28.8f, 40f, 65f, 110f, 200f],
            BankKind.Lake => [-6f, -2f, 0f, 3f, 7f, 12f, 20f, 32f, 48f, 70f, 100f, 150f, 230f, 340f],
            BankKind.Valley => [-1.5f, -0.4f, 0.4f, 1.3f, 2.6f, 4f, 5.6f, 7.4f, 9.2f, 11f, 13f, 15f, 17f, 19f, 21f, 23.5f, 26f, 29f, 32f, 36f, 41f, 48f, 60f, 80f, 120f, 200f],
            _ => [-1.5f, -0.4f, 0.4f, 1.3f, 2.6f, 4.2f, 6f, 8f, 10.5f, 13.5f, 17f, 21f, 26f, 33f, 45f, 65f, 100f, 170f],
        };

        const int stride = 2;
        const int perChunk = 28;
        int rows = (course.Rows - 1) / stride;
        foreach (int side in (ReadOnlySpan<int>)[-1, 1])
        {
            Vertex[,] grid = new Vertex[rows + 1, steps.Length];
            Parallel.For(0, rows + 1, r =>
            {
                float s = r * stride * RiverCourse.Spacing;
                float half = course.HalfWidthAt(s);
                for (int c = 0; c < steps.Length; c++)
                {
                    Vector3 flat = course.ToWorld(s, side * (half + steps[c]));
                    // Where two bends reach the same spot, the nearer one decides how high it is.
                    RiverSpot spot = steps[c] < 6f ? course.Locate(flat.X, flat.Z, s) : course.LocateAnywhere(flat.X, flat.Z);
                    float ground = course.GroundAt(spot.S, spot.L);
                    grid[r, c] = new Vertex(flat with { Y = ground }, Vector3.UnitY, new Vector2(ground - spot.Level, look.Bare));
                }
            });
            Emit(scene, material, grid, perChunk, side < 0, "bank");
        }
    }

    /// <summary>The islands, each a small mound of its own.</summary>
    public static void BuildIslands(Scene scene, RiverCourse course, Material material, GroundLook look)
    {
        foreach (Island island in course.Islands)
        {
            const int along = 22, across = 12;
            Vertex[,] grid = new Vertex[along + 1, across + 1];
            for (int r = 0; r <= along; r++)
            {
                float s = island.S + (((r / (float)along * 2f) - 1f) * (island.HalfLength + 3f));
                for (int c = 0; c <= across; c++)
                {
                    float l = island.L + (((c / (float)across * 2f) - 1f) * (island.HalfWidth + 3f));
                    float ground = course.GroundAt(s, l);
                    grid[r, c] = new Vertex(course.ToWorld(s, l) with { Y = ground }, Vector3.UnitY, new Vector2(ground - course.LevelAt(s), look.Bare));
                }
            }

            Emit(scene, material, grid, along, false, "island");
        }
    }

    private static float Unit(float noise) => Maths.Saturate(0.5f + (0.5f * noise));

    /// <summary>Height of the coast at a distance inland of the waterline.</summary>
    public static float CoastHeight(Scenery scenery, float inland, float along, int seed)
    {
        if (inland < 0f)
        {
            return MathF.Max(inland * 0.075f, -9f) - 0.05f;
        }

        float beach = Maths.SmoothStep(0f, 26f, inland) * 2.3f;
        float hills = Maths.SmoothStep(30f, 190f, inland) * (10f + (26f * Unit(Maths.Noise(along * 0.0055f, 3f, seed))));
        float rough = Maths.Fractal(along * 0.03f, inland * 0.04f, seed) * 3f * Maths.Saturate((inland - 18f) / 30f);
        return scenery switch
        {
            // The plateau of the Bukit stands straight up behind a strip of sand.
            Scenery.CliffCoast => beach + (Maths.SmoothStep(20f, 34f, inland + (rough * 2f)) * (30f + (9f * Maths.Noise(along * 0.011f, seed)))) + rough,
            Scenery.WildCoast => beach + (hills * 1.5f) + (rough * 1.6f),
            Scenery.Fantasy => beach + (Maths.SmoothStep(35f, 110f, inland) * 46f * MathF.Pow(Unit(Maths.Noise(along * 0.012f, 1f, seed)), 2f)) + rough,
            _ => beach + hills + rough,
        };
    }

    /// <summary>A coast that keeps its distance from a wave peeling along <paramref name="shore"/>.</summary>
    public static void BuildCoast(Scene scene, Shoreline shore, Material material, GroundLook look)
    {
        float[] steps = [-130f, -80f, -45f, -25f, -14f, -8f, -4f, -1.5f, 0f, 1.5f, 3.5f, 6f, 9f, 13f, 18f, 23f, 27f, 31f, 36f, 44f, 56f, 75f, 105f, 160f, 250f, 420f];
        const float spacing = 9f;
        int rows = (int)((shore.To - shore.From) / spacing);
        Vertex[,] grid = new Vertex[rows + 1, steps.Length];
        Parallel.For(0, rows + 1, r =>
        {
            float along = shore.From + (r * spacing);
            for (int c = 0; c < steps.Length; c++)
            {
                float height = CoastHeight(shore.Scenery, steps[c], along, shore.Seed);
                grid[r, c] = new Vertex(shore.Place(along, steps[c]) with { Y = height }, Vector3.UnitY, new Vector2(height, look.Bare));
            }
        });
        Emit(scene, material, grid, 24, false, "coast");
    }

    /// <summary>Mountains on the horizon. Too far to need more than a silhouette and a slope.</summary>
    public static void BuildHorizon(Scene scene, Material material, Vector3 center, float radius, float height, int seed, Func<float, float>? mask = null)
    {
        const int around = 112;
        float[] rings = [1f, 1.10f, 1.22f, 1.36f, 1.55f];
        float[] rise = [0f, 0.42f, 0.86f, 1f, 0.6f];
        Vertex[,] grid = new Vertex[around + 1, rings.Length];
        for (int r = 0; r <= around; r++)
        {
            float a = r % around / (float)around * MathF.Tau;
            (float sin, float cos) = MathF.SinCos(a);
            float ridge = (0.25f + (0.75f * Unit(Maths.Fractal(cos * 3.1f, sin * 3.1f, seed) * 1.4f))) * height * (mask?.Invoke(a) ?? 1f);
            for (int c = 0; c < rings.Length; c++)
            {
                float jag = 1f + (0.25f * Maths.Noise((cos * 14f) + (c * 3f), sin * 14f, seed + 7));
                float y = center.Y - 6f + (ridge * rise[c] * jag);
                Vector3 p = new(center.X + (cos * radius * rings[c]), y, center.Z + (sin * radius * rings[c]));
                grid[r, c] = new Vertex(p, Vector3.UnitY, new Vector2(20f, 0.05f));
            }
        }

        Emit(scene, material, grid, around, true, "horizon");
    }

    private static void Emit(Scene scene, Material material, Vertex[,] grid, int perChunk, bool flip, string name)
    {
        int rows = grid.GetLength(0) - 1, columns = grid.GetLength(1);
        Parallel.For(0, rows + 1, r =>
        {
            for (int c = 0; c < columns; c++)
            {
                Vector3 along = grid[Math.Min(r + 1, rows), c].Position - grid[Math.Max(r - 1, 0), c].Position;
                Vector3 across = grid[r, Math.Min(c + 1, columns - 1)].Position - grid[r, Math.Max(c - 1, 0)].Position;
                Vector3 normal = Vector3.Cross(along, across);
                normal = normal.Y < 0f ? -normal : normal;
                grid[r, c].Normal = normal.LengthSquared() > 1e-8f ? Vector3.Normalize(normal) : Vector3.UnitY;
            }
        });

        for (int start = 0; start < rows; start += perChunk)
        {
            int end = Math.Min(start + perChunk, rows);
            Vertex[] vertices = new Vertex[(end - start + 1) * columns];
            uint[] indices = new uint[(end - start) * (columns - 1) * 6];
            int at = 0;
            for (int r = start; r <= end; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int v = ((r - start) * columns) + c;
                    vertices[v] = grid[r, c];
                    if (r == end || c == columns - 1)
                    {
                        continue;
                    }

                    uint a = (uint)v, b = (uint)(v + 1), d = (uint)(v + columns), e = (uint)(v + columns + 1);
                    ReadOnlySpan<uint> quad = flip ? [a, d, b, b, d, e] : [a, b, d, b, e, d];
                    quad.CopyTo(indices.AsSpan(at));
                    at += 6;
                }
            }

            Node node = scene.AddMesh(scene.CreateGeometry(vertices, indices), material, name: name);
            node.CastShadow = false;
        }
    }
}

/// <summary>
/// Where the beach runs. A point break peels along a shore that is not parallel to the swell,
/// which is why the wave can be ridden for minutes and the beach never comes closer.
/// </summary>
public sealed class Shoreline
{
    private readonly Vector2 _along;
    private readonly Vector2 _inland;

    public Shoreline(SurfShape shape, Scenery scenery, int seed, float distance)
    {
        Scenery = scenery;
        Seed = seed;
        Distance = distance;
        _along = Vector2.Normalize(new Vector2(shape.Peel, shape.Speed));
        _inland = new Vector2(-_along.Y, _along.X);
        float run = new Vector2(shape.Peel, shape.Speed).Length() * (shape.RideTime + 8f);
        From = -420f;
        To = run + 620f;
    }

    public Scenery Scenery { get; }

    public int Seed { get; }

    public float Distance { get; }

    public float From { get; }

    public float To { get; }

    /// <summary>Heading that looks out to sea.</summary>
    public float SeaHeading => MathF.Atan2(-_inland.X, -_inland.Y);

    public Vector3 Place(float along, float inland)
    {
        float wobble = Maths.Fractal(along * 0.006f, 7f, Seed) * 24f;
        Vector2 p = (_along * along) + (_inland * (Distance + wobble + inland));
        return new Vector3(p.X, 0f, p.Y);
    }

    public Vector3 Ground(float along, float inland) => Place(along, inland) with { Y = Terrain.CoastHeight(Scenery, inland, along, Seed) };
}
