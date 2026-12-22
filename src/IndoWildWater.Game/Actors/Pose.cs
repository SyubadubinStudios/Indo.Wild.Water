using System.Numerics;

namespace IndoWildWater.Game.Actors;

/// <summary>
/// A body position, given the way an animator thinks of one: where the hips are, which way the
/// chest and head look, and where hands and feet rest. Arms and legs follow by solving two bones.
/// Everything is in the space of the craft: +z forward, +x left, origin on the deck.
/// </summary>
public struct Pose
{
    public Vector3 Hips;
    public Quaternion HipsTurn;
    public Quaternion ChestTurn;
    public Quaternion HeadTurn;

    public Vector3 HandL;
    public Vector3 HandR;
    public Vector3 FootL;
    public Vector3 FootR;

    /// <summary>Where elbows and knees point.</summary>
    public Vector3 ElbowL;
    public Vector3 ElbowR;
    public Vector3 KneeL;
    public Vector3 KneeR;

    /// <summary>Which way the toes point, about the vertical.</summary>
    public float ToesL;
    public float ToesR;

    /// <summary>1 plants the feet flat, 0 lets them follow the shin.</summary>
    public float Flat;

    public static Pose Blend(in Pose a, in Pose b, float t) => new()
    {
        Hips = Vector3.Lerp(a.Hips, b.Hips, t),
        HipsTurn = Quaternion.Slerp(a.HipsTurn, b.HipsTurn, t),
        ChestTurn = Quaternion.Slerp(a.ChestTurn, b.ChestTurn, t),
        HeadTurn = Quaternion.Slerp(a.HeadTurn, b.HeadTurn, t),
        HandL = Vector3.Lerp(a.HandL, b.HandL, t),
        HandR = Vector3.Lerp(a.HandR, b.HandR, t),
        FootL = Vector3.Lerp(a.FootL, b.FootL, t),
        FootR = Vector3.Lerp(a.FootR, b.FootR, t),
        ElbowL = Vector3.Lerp(a.ElbowL, b.ElbowL, t),
        ElbowR = Vector3.Lerp(a.ElbowR, b.ElbowR, t),
        KneeL = Vector3.Lerp(a.KneeL, b.KneeL, t),
        KneeR = Vector3.Lerp(a.KneeR, b.KneeR, t),
        ToesL = a.ToesL + ((b.ToesL - a.ToesL) * t),
        ToesR = a.ToesR + ((b.ToesR - a.ToesR) * t),
        Flat = a.Flat + ((b.Flat - a.Flat) * t),
    };

    /// <summary>The same position seen in a mirror: left becomes right.</summary>
    public readonly Pose Mirror()
    {
        static Vector3 V(Vector3 v) => new(-v.X, v.Y, v.Z);
        static Quaternion Q(Quaternion q) => new(q.X, -q.Y, -q.Z, q.W);
        return new Pose
        {
            Hips = V(Hips), HipsTurn = Q(HipsTurn), ChestTurn = Q(ChestTurn), HeadTurn = Q(HeadTurn),
            HandL = V(HandR), HandR = V(HandL), FootL = V(FootR), FootR = V(FootL),
            ElbowL = V(ElbowR), ElbowR = V(ElbowL), KneeL = V(KneeR), KneeR = V(KneeL),
            ToesL = -ToesR, ToesR = -ToesL, Flat = Flat,
        };
    }

    internal static Quaternion Turn(float yaw, float pitch = 0f, float roll = 0f) => Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll);
}

/// <summary>Sizes of a body that poses are written against, so both builds fit every craft.</summary>
/// <param name="Hip">Height of the hip bone when standing.</param>
/// <param name="Leg">Hip joint to ankle.</param>
/// <param name="Shoulder">Height of the shoulders when standing.</param>
/// <param name="Arm">Shoulder to wrist.</param>
public readonly record struct Body(float Hip, float Leg, float Shoulder, float Arm);

/// <summary>The positions people take in this game, as functions of what they are doing.</summary>
public static class Poses
{
    private const float Deg = MathF.PI / 180f;

    /// <summary>On a surfboard, facing the wave. <paramref name="lean"/> -1..1 is the turn, positive to the right.</summary>
    public static Pose Surf(in Body b, float lean, float crouch, float drag, float time)
    {
        float sway = MathF.Sin(time * 1.9f) * 0.012f;
        float hip = b.Hip * (0.90f - (0.30f * crouch));
        Pose p = new()
        {
            Hips = new Vector3((-lean * 0.13f) + sway - 0.02f, hip, -0.04f),
            HipsTurn = Pose.Turn(-58f * Deg, (8f + (12f * crouch)) * Deg),
            ChestTurn = Pose.Turn((-34f + (lean * 34f)) * Deg, (20f + (26f * crouch)) * Deg, -lean * 10f * Deg),
            HeadTurn = Pose.Turn((-8f + (lean * 22f)) * Deg, 6f * Deg),
            FootL = new Vector3(0.03f, 0f, 0.36f),
            FootR = new Vector3(-0.02f, 0f, -0.37f),
            ToesL = -52f * Deg, ToesR = -82f * Deg, Flat = 1f,
            KneeL = new Vector3(-0.55f, 0.1f, 0.65f), KneeR = new Vector3(-0.85f, 0.1f, 0.25f),
        };
        float shoulder = hip + ((b.Shoulder - b.Hip) * 0.86f);
        p.HandL = new Vector3(-0.10f - (lean * 0.12f), shoulder + 0.02f + (lean * 0.10f) + (sway * 2f), 0.60f);
        p.HandR = new Vector3(-0.30f - (lean * 0.10f), shoulder + 0.06f - (lean * 0.16f) - (sway * 2f), -0.60f);
        if (drag > 0f)
        {
            // Inside the barrel the back hand feels for the face.
            p.HandR = Vector3.Lerp(p.HandR, new Vector3(-0.66f, shoulder - 0.16f, -0.30f), drag);
            p.HandL = Vector3.Lerp(p.HandL, new Vector3(-0.16f, shoulder - 0.20f, 0.60f), drag);
        }

        p.ElbowL = new Vector3(0.2f, -0.8f, 0f);
        p.ElbowR = new Vector3(0.2f, -0.8f, -0.1f);
        return p.Mirror();
    }

    /// <summary>Off the lip: knees up, arms out.</summary>
    public static Pose Air(in Body b, float tuck, float time)
    {
        Pose p = Surf(b, 0.15f, 0.55f + (0.35f * tuck), 0f, time * 2f).Mirror();
        float shoulder = p.Hips.Y + ((b.Shoulder - b.Hip) * 0.8f);
        p.HandL = new Vector3(-0.35f, shoulder + 0.30f, 0.55f);
        p.HandR = Vector3.Lerp(new Vector3(-0.4f, shoulder + 0.25f, -0.55f), new Vector3(-0.20f, 0.08f, -0.05f), tuck);
        return p.Mirror();
    }

    /// <summary>Flat on a board, arms digging one after the other.</summary>
    public static Pose Prone(in Body b, float stroke, float effort, bool holding, float time)
    {
        float kick = MathF.Sin(time * 9f) * 0.07f * (holding ? 1f : 0.35f);
        Pose p = new()
        {
            Hips = new Vector3(0f, 0.12f, holding ? -0.42f : -0.22f),
            HipsTurn = Pose.Turn(0f, 86f * Deg),
            ChestTurn = Pose.Turn(MathF.Sin(stroke * MathF.Tau) * 5f * Deg * effort, 66f * Deg),
            HeadTurn = Pose.Turn(0f, 14f * Deg),
            FootL = new Vector3(0.11f, 0.07f + kick, (holding ? -0.42f : -0.22f) - (b.Leg * 0.96f)),
            FootR = new Vector3(-0.11f, 0.07f - kick, (holding ? -0.42f : -0.22f) - (b.Leg * 0.96f)),
            KneeL = new Vector3(0.2f, -1f, 0f), KneeR = new Vector3(-0.2f, -1f, 0f),
            ElbowL = new Vector3(0.8f, 0.6f, -0.2f), ElbowR = new Vector3(-0.8f, 0.6f, -0.2f),
        };
        if (holding)
        {
            p.HandL = new Vector3(0.18f, 0.14f, 0.42f);
            p.HandR = new Vector3(-0.18f, 0.14f, 0.42f);
            return p;
        }

        p.HandL = Dig(stroke, effort, 1f);
        p.HandR = Dig(stroke + 0.5f, effort, -1f);
        return p;

        static Vector3 Dig(float phase, float effort, float side)
        {
            (float sin, float cos) = MathF.SinCos(phase * MathF.Tau);
            return new Vector3(side * (0.34f + (0.04f * sin)), 0.08f + (sin * 0.24f * effort), 0.42f + (cos * 0.36f * effort));
        }
    }

    /// <summary>Sitting in a kayak, both hands on a double paddle. Returns where the paddle is.</summary>
    public static (Pose Pose, Vector3 Paddle, Quaternion Turn) Kayak(in Body b, float stroke, float effort, float steer, float lean)
    {
        float swing = MathF.Sin(stroke * MathF.Tau);
        float reach = MathF.Cos(stroke * MathF.Tau);
        float seat = 0.20f;
        float shoulder = seat + ((b.Shoulder - b.Hip) * 0.96f);
        Quaternion shaft = Quaternion.CreateFromYawPitchRoll((reach * 0.42f * effort) - (steer * 0.12f), 0f, (MathF.PI / 2f) + (swing * 0.62f * effort) + (steer * 0.30f));
        Vector3 center = new(steer * -0.06f, shoulder - 0.13f + (0.03f * effort), 0.40f);
        Vector3 along = Vector3.Transform(Vector3.UnitY, shaft);
        if (along.X < 0f)
        {
            along = -along;
        }

        Pose p = new()
        {
            Hips = new Vector3(0f, seat, -0.12f),
            HipsTurn = Pose.Turn(0f, -4f * Deg, lean * 0.15f),
            ChestTurn = Pose.Turn((reach * 20f * Deg * effort) - (steer * 8f * Deg), 9f * Deg, lean * 0.3f),
            HeadTurn = Pose.Turn(-steer * 14f * Deg, 4f * Deg),
            HandL = center + (along * 0.36f),
            HandR = center - (along * 0.36f),
            ElbowL = new Vector3(0.7f, -0.7f, -0.3f), ElbowR = new Vector3(-0.7f, -0.7f, -0.3f),
            FootL = new Vector3(0.15f, 0.12f, -0.12f + (b.Leg * 0.90f)), FootR = new Vector3(-0.15f, 0.12f, -0.12f + (b.Leg * 0.90f)),
            KneeL = new Vector3(0.35f, 1f, 0f), KneeR = new Vector3(-0.35f, 1f, 0f),
        };
        return (p, center, shaft);
    }

    /// <summary>One blade, over one side: a raft tube, the bench of a canoe, or standing on a SUP.</summary>
    /// <param name="side">1 paddles on the left, -1 on the right.</param>
    /// <param name="seat">Height of what is sat on; 0 stands.</param>
    /// <param name="out">How far off the centre line the paddler sits.</param>
    public static (Pose Pose, Vector3 Paddle, Quaternion Turn) SingleBlade(in Body b, float stroke, float effort, float side, float seat, float @out, float paddle, float lean)
    {
        bool stand = seat <= 0f;
        float phase = stroke * MathF.Tau;
        float reach = MathF.Cos(phase) * effort;
        // Down and back through the water, up and forward through the air.
        float dip = MathF.Max(0f, -MathF.Sin(phase)) * effort;
        float hip = stand ? b.Hip * (0.93f - (0.05f * dip)) : seat + 0.10f;
        float shoulder = hip + ((b.Shoulder - b.Hip) * 0.95f);
        Vector3 top = new(@out - 0.06f + (stand ? 0.12f : 0.02f), shoulder + 0.06f - (dip * 0.12f), 0.34f + (reach * 0.14f));
        Vector3 blade = new(@out + (stand ? 0.42f : 0.46f), -0.36f + ((1f - dip) * 0.40f), 0.42f + (reach * 0.52f));
        Vector3 axis = Vector3.Normalize(top - blade);
        Quaternion turn = Rig.FromTo(Vector3.UnitY, axis);
        Vector3 center = top - (axis * (paddle * 0.5f));
        Pose p = new()
        {
            Hips = new Vector3(@out, hip, stand ? -0.05f : -0.05f),
            HipsTurn = Pose.Turn(0f, (stand ? 10f : 0f) * Deg, lean * 0.15f),
            ChestTurn = Pose.Turn(-reach * 22f * Deg, (14f + (12f * reach) + (10f * dip)) * Deg, lean * 0.3f),
            HeadTurn = Pose.Turn(0f, 6f * Deg),
            HandR = top,
            HandL = top - (axis * (stand ? 0.62f : 0.56f)),
            ElbowL = new Vector3(0.9f, -0.5f, -0.2f), ElbowR = new Vector3(-0.8f, 0.1f, -0.4f),
            Flat = 1f,
        };
        if (stand)
        {
            p.FootL = new Vector3(0.17f, 0f, 0.04f);
            p.FootR = new Vector3(-0.17f, 0f, -0.04f);
            p.ToesL = 12f * Deg;
            p.ToesR = -12f * Deg;
            p.KneeL = new Vector3(0.2f, 0f, 1f);
            p.KneeR = new Vector3(-0.2f, 0f, 1f);
        }
        else
        {
            p.FootL = new Vector3((@out * 0.70f) + 0.10f, MathF.Max(seat - 0.36f, 0.06f), 0.40f);
            p.FootR = new Vector3((@out * 0.42f) - 0.12f, MathF.Max(seat - 0.36f, 0.06f), 0.32f);
            p.KneeL = new Vector3(0.35f, 1f, 0.4f);
            p.KneeR = new Vector3(-0.35f, 1f, 0.4f);
        }

        return side > 0f ? (p, center, turn) : (p.Mirror(), center with { X = -center.X }, new Quaternion(turn.X, -turn.Y, -turn.Z, turn.W));
    }

    /// <summary>Lounging in an inner tube, which is the right way to do it.</summary>
    public static Pose Tube(in Body b, float steer, float time) => new()
    {
        Hips = new Vector3(0f, 0.17f, -0.22f),
        HipsTurn = Pose.Turn(0f, -46f * Deg, steer * 0.1f),
        ChestTurn = Pose.Turn(-steer * 14f * Deg, -34f * Deg),
        HeadTurn = Pose.Turn(-steer * 16f * Deg, -2f * Deg),
        HandL = new Vector3(0.62f, 0.12f + (0.06f * MathF.Sin(time * 3f)), 0.10f),
        HandR = new Vector3(-0.62f, 0.12f - (0.06f * MathF.Sin(time * 3f)), 0.10f),
        ElbowL = new Vector3(0.6f, 0.3f, -0.8f), ElbowR = new Vector3(-0.6f, 0.3f, -0.8f),
        FootL = new Vector3(0.20f, 0.42f, b.Leg * 0.74f), FootR = new Vector3(-0.20f, 0.42f, b.Leg * 0.74f),
        KneeL = new Vector3(0.3f, 1f, 0f), KneeR = new Vector3(-0.3f, 1f, 0f),
    };

    /// <summary>Sitting low in a boat, holding on.</summary>
    public static Pose Passenger(in Body b, float time) => new()
    {
        Hips = new Vector3(0f, 0.30f, 0f),
        HipsTurn = Pose.Turn(0f, -6f * Deg),
        ChestTurn = Pose.Turn(MathF.Sin(time * 0.7f) * 8f * Deg, 14f * Deg),
        HeadTurn = Pose.Turn(MathF.Sin(time * 0.5f) * 24f * Deg, 2f * Deg),
        HandL = new Vector3(0.20f, 0.52f, 0.40f), HandR = new Vector3(-0.20f, 0.52f, 0.40f),
        ElbowL = new Vector3(0.8f, -0.4f, 0f), ElbowR = new Vector3(-0.8f, -0.4f, 0f),
        FootL = new Vector3(0.14f, 0.10f, b.Leg * 0.58f), FootR = new Vector3(-0.14f, 0.10f, b.Leg * 0.58f),
        KneeL = new Vector3(0.2f, 1f, 0.2f), KneeR = new Vector3(-0.2f, 1f, 0.2f), Flat = 1f,
    };

    /// <summary>Astride a jet ski.</summary>
    public static Pose Astride(in Body b) => new()
    {
        Hips = new Vector3(0f, 0.92f, -0.42f),
        HipsTurn = Pose.Turn(0f, 6f * Deg), ChestTurn = Pose.Turn(0f, 24f * Deg), HeadTurn = Pose.Turn(0f, 4f * Deg),
        HandL = new Vector3(0.34f, 1.08f, 0.38f), HandR = new Vector3(-0.34f, 1.08f, 0.38f),
        ElbowL = new Vector3(0.9f, -0.3f, 0f), ElbowR = new Vector3(-0.9f, -0.3f, 0f),
        FootL = new Vector3(0.44f, 0.42f, -0.10f), FootR = new Vector3(-0.44f, 0.42f, -0.10f),
        KneeL = new Vector3(0.5f, 0.6f, 1f), KneeR = new Vector3(-0.5f, 0.6f, 1f), Flat = 1f,
    };

    /// <summary>Standing on land. <paramref name="wave"/> 0..1 raises an arm in greeting.</summary>
    public static Pose Stand(in Body b, float wave, float time)
    {
        float breath = MathF.Sin(time * 1.6f) * 0.006f;
        Pose p = new()
        {
            Hips = new Vector3(0.015f, b.Hip * 0.985f, 0f),
            HipsTurn = Pose.Turn(4f * Deg), ChestTurn = Pose.Turn(-3f * Deg, 3f * Deg), HeadTurn = Pose.Turn(-6f * Deg, 2f * Deg),
            FootL = new Vector3(0.13f, 0f, 0.05f), FootR = new Vector3(-0.12f, 0f, -0.03f), ToesL = 14f * Deg, ToesR = -16f * Deg, Flat = 1f,
            KneeL = new Vector3(0.1f, 0f, 1f), KneeR = new Vector3(-0.1f, 0f, 1f),
            HandL = new Vector3(0.27f, b.Shoulder - (b.Arm * 0.97f) + breath, 0.07f), HandR = new Vector3(-0.27f, b.Shoulder - (b.Arm * 0.97f) + breath, 0.07f),
            ElbowL = new Vector3(0.3f, 0f, -1f), ElbowR = new Vector3(-0.3f, 0f, -1f),
        };
        if (wave > 0f)
        {
            Vector3 up = new(-0.36f + (0.13f * MathF.Sin(time * 7f)), b.Shoulder + 0.44f, 0.10f);
            p.HandR = Vector3.Lerp(p.HandR, up, wave);
            p.ElbowR = Vector3.Lerp(p.ElbowR, new Vector3(-1f, -0.4f, 0f), wave);
        }

        return p;
    }

    /// <summary>In the water up to the chest, both arms calling for help.</summary>
    public static Pose Calling(in Body b, float time)
    {
        float bob = MathF.Sin(time * 2.2f) * 0.05f;
        float swing = MathF.Sin(time * 6f);
        return new Pose
        {
            Hips = new Vector3(0f, -0.42f + bob, 0f),
            HipsTurn = Pose.Turn(0f, 6f * Deg), ChestTurn = Pose.Turn(swing * 6f * Deg, 4f * Deg), HeadTurn = Pose.Turn(0f, -6f * Deg),
            HandL = new Vector3(0.34f + (swing * 0.16f), 0.62f + bob, 0.08f), HandR = new Vector3(-0.34f + (swing * 0.16f), 0.62f + bob, 0.08f),
            ElbowL = new Vector3(1f, -0.2f, 0f), ElbowR = new Vector3(-1f, -0.2f, 0f),
            FootL = new Vector3(0.12f, -1.15f, 0.12f * swing), FootR = new Vector3(-0.12f, -1.15f, -0.12f * swing),
            KneeL = new Vector3(0.1f, 0f, 1f), KneeR = new Vector3(-0.1f, 0f, 1f),
        };
    }

    /// <summary>Thrown about by a wave.</summary>
    public static Pose Tumble(in Body b, float time)
    {
        float N(float seed) => MathF.Sin((time * (4.1f + seed)) + (seed * 9f));
        return new Pose
        {
            Hips = new Vector3(0f, 0.2f, 0f),
            HipsTurn = Pose.Turn(N(0.3f) * 0.6f, 0.7f + (N(0.9f) * 0.5f), N(0.5f) * 0.5f),
            ChestTurn = Pose.Turn(N(0.6f) * 0.8f, 0.9f + (N(0.2f) * 0.4f), N(0.8f) * 0.4f),
            HeadTurn = Pose.Turn(N(0.4f) * 0.4f, 0.5f),
            HandL = new Vector3(0.5f, 0.75f + (N(1.1f) * 0.3f), 0.3f + (N(1.4f) * 0.3f)), HandR = new Vector3(-0.5f, 0.75f + (N(1.7f) * 0.3f), 0.3f + (N(1.2f) * 0.3f)),
            ElbowL = new Vector3(1f, -0.4f, 0f), ElbowR = new Vector3(-1f, -0.4f, 0f),
            FootL = new Vector3(0.25f, -0.35f + (N(1.3f) * 0.2f), -0.35f + (N(1.6f) * 0.3f)), FootR = new Vector3(-0.25f, -0.35f + (N(1.9f) * 0.2f), -0.35f + (N(1.5f) * 0.3f)),
            KneeL = new Vector3(0.3f, 0f, 1f), KneeR = new Vector3(-0.3f, 0f, 1f),
        };
    }

    /// <summary>Both fists up.</summary>
    public static Pose Cheer(Pose from, in Body b, float amount, float time)
    {
        float shoulder = from.Hips.Y + ((b.Shoulder - b.Hip) * 0.9f);
        float pump = MathF.Sin(time * 8f) * 0.06f;
        Pose up = from;
        up.HandL = new Vector3(0.30f, shoulder + 0.52f + pump, 0.08f);
        up.HandR = new Vector3(-0.30f, shoulder + 0.52f - pump, 0.08f);
        up.ElbowL = new Vector3(1f, 0f, 0.2f);
        up.ElbowR = new Vector3(-1f, 0f, 0.2f);
        return Pose.Blend(from, up, amount);
    }
}
