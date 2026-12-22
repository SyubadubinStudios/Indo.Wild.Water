using System.Numerics;

namespace IndoWildWater.Core.Water;

/// <summary>Small numeric helpers shared by every simulation in the game.</summary>
public static class Maths
{
    public const float Gravity = 9.81f;

    public static float Lerp(float a, float b, float t) => a + ((b - a) * t);

    public static float Saturate(float value) => Math.Clamp(value, 0f, 1f);

    public static float SmoothStep(float from, float to, float value)
    {
        float t = Saturate((value - from) / (to - from));
        return t * t * (3f - (2f * t));
    }

    /// <summary>Moves towards a target at a rate that does not depend on the frame rate.</summary>
    public static float Approach(float current, float target, float rate, float dt) =>
        Lerp(current, target, 1f - MathF.Exp(-rate * dt));

    public static Vector3 Approach(Vector3 current, Vector3 target, float rate, float dt) =>
        Vector3.Lerp(current, target, 1f - MathF.Exp(-rate * dt));

    /// <summary>Wraps an angle into -pi..pi.</summary>
    public static float Wrap(float angle)
    {
        angle %= MathF.Tau;
        return angle > MathF.PI ? angle - MathF.Tau : angle < -MathF.PI ? angle + MathF.Tau : angle;
    }

    /// <summary>Smooth noise from a position on a line, -1..1.</summary>
    public static float Noise(float x, int seed)
    {
        float floor = MathF.Floor(x);
        float t = x - floor;
        t = t * t * (3f - (2f * t));
        return Lerp(Hash((int)floor, 0, seed), Hash((int)floor + 1, 0, seed), t);
    }

    /// <summary>Smooth noise from a position on a plane, -1..1.</summary>
    public static float Noise(float x, float y, int seed)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float tx = x - ix, ty = y - iy;
        tx = tx * tx * (3f - (2f * tx));
        ty = ty * ty * (3f - (2f * ty));
        return Lerp(
            Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), tx),
            Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), tx),
            ty);
    }

    /// <summary>Three octaves of <see cref="Noise(float, float, int)"/>.</summary>
    public static float Fractal(float x, float y, int seed) =>
        (Noise(x, y, seed) * 0.57f) + (Noise(x * 2.1f, y * 2.1f, seed + 17) * 0.29f) + (Noise(x * 4.3f, y * 4.3f, seed + 41) * 0.14f);

    private static float Hash(int x, int y, int seed)
    {
        uint h = unchecked((uint)((x * 374761393) + (y * 668265263) + (seed * 974711)));
        h = (h ^ (h >> 13)) * 1274126177u;
        return (((h ^ (h >> 16)) & 0xFFFFFF) / 8388607.5f) - 1f;
    }
}
