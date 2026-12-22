using System.Numerics;
using ThreeNet;

namespace IndoWildWater.Game.Actors;

/// <summary>
/// Puts a <see cref="Pose"/> on a skeleton. Rest positions are read from the model, so the same
/// code drives every build, and the roll of the bones in the modelling package does not matter.
/// </summary>
internal sealed class Rig
{
    private enum Bone
    {
        Hips, Spine, Chest, Neck, Head,
        ClavicleL, UpperArmL, LowerArmL, HandL, ClavicleR, UpperArmR, LowerArmR, HandR,
        UpperLegL, LowerLegL, FootL, ToeL, UpperLegR, LowerLegR, FootR, ToeR,
    }

    private static readonly string[] Names =
    [
        "Hips", "Spine", "Chest", "Neck", "Head",
        "Clavicle.L", "UpperArm.L", "LowerArm.L", "Hand.L", "Clavicle.R", "UpperArm.R", "LowerArm.R", "Hand.R",
        "UpperLeg.L", "LowerLeg.L", "Foot.L", "Toe.L", "UpperLeg.R", "LowerLeg.R", "Foot.R", "Toe.R",
    ];

    private static readonly int[] Parents = [-1, 0, 1, 2, 3, 2, 5, 6, 7, 2, 9, 10, 11, 0, 13, 14, 15, 0, 17, 18, 19];

    private readonly Node[] _nodes = new Node[Names.Length];
    private readonly Vector3[] _place = new Vector3[Names.Length];
    private readonly Quaternion[] _rest = new Quaternion[Names.Length];
    private readonly Quaternion[] _turn = new Quaternion[Names.Length];
    private readonly Matrix4x4 _toArmature;
    private readonly Quaternion _armatureTurn;
    private readonly float _ankle;

    /// <param name="root">The imported model, standing at the origin.</param>
    public Rig(Node root)
    {
        Dictionary<string, Node> found = [];
        Stack<Node> pending = new([root]);
        while (pending.TryPop(out Node? node))
        {
            found.TryAdd(node.Name.Replace('_', '.'), node);
            foreach (Node child in node.Children)
            {
                pending.Push(child);
            }
        }

        Matrix4x4.Invert(root.WorldMatrix, out Matrix4x4 toRoot);
        for (int i = 0; i < Names.Length; i++)
        {
            if (!found.TryGetValue(Names[i], out Node? node))
            {
                throw new InvalidDataException($"The character has no bone called {Names[i]}.");
            }

            _nodes[i] = node;
            Matrix4x4 rest = node.WorldMatrix * toRoot;
            _place[i] = rest.Translation;
            _rest[i] = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(rest));
        }

        Node armature = _nodes[0].Parent!;
        Matrix4x4 frame = armature == root ? Matrix4x4.Identity : armature.WorldMatrix * toRoot;
        Matrix4x4.Invert(frame, out _toArmature);
        _armatureTurn = Quaternion.Inverse(Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(frame)));
        _ankle = At(Bone.FootL).Y;
        Body = new Body(
            At(Bone.Hips).Y,
            Vector3.Distance(At(Bone.UpperLegL), At(Bone.LowerLegL)) + Vector3.Distance(At(Bone.LowerLegL), At(Bone.FootL)),
            At(Bone.UpperArmL).Y,
            Vector3.Distance(At(Bone.UpperArmL), At(Bone.LowerArmL)) + Vector3.Distance(At(Bone.LowerArmL), At(Bone.HandL)));
    }

    public Body Body { get; }

    private Vector3 At(Bone bone) => _place[(int)bone];

    /// <summary>The shortest rotation that takes one direction to another.</summary>
    public static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        float dot = Vector3.Dot(from, to);
        if (dot < -0.9999f)
        {
            Vector3 axis = Vector3.Cross(from, MathF.Abs(from.X) < 0.8f ? Vector3.UnitX : Vector3.UnitZ);
            return Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.PI);
        }

        Vector3 cross = Vector3.Cross(from, to);
        return Quaternion.Normalize(new Quaternion(cross, 1f + dot));
    }

    /// <summary>A rotation whose x follows <paramref name="direction"/> and whose z is square to the bend.</summary>
    private static Quaternion Frame(Vector3 direction, Vector3 bend)
    {
        Vector3 z = Vector3.Normalize(bend - (direction * Vector3.Dot(bend, direction)));
        Vector3 y = Vector3.Cross(z, direction);
        return Quaternion.CreateFromRotationMatrix(new Matrix4x4(
            direction.X, direction.Y, direction.Z, 0f,
            y.X, y.Y, y.Z, 0f,
            z.X, z.Y, z.Z, 0f,
            0f, 0f, 0f, 1f));
    }

    public void Apply(in Pose pose)
    {
        Quaternion hips = pose.HipsTurn;
        Quaternion chest = pose.ChestTurn;
        Set(Bone.Hips, hips);
        Set(Bone.Spine, Quaternion.Slerp(hips, chest, 0.5f));
        Set(Bone.Chest, chest);
        Set(Bone.Neck, Quaternion.Slerp(chest, pose.HeadTurn, 0.5f));
        Set(Bone.Head, pose.HeadTurn);
        Set(Bone.ClavicleL, chest);
        Set(Bone.ClavicleR, chest);

        Vector3 spine = pose.Hips + Vector3.Transform(At(Bone.Spine) - At(Bone.Hips), hips);
        Vector3 rib = spine + Vector3.Transform(At(Bone.Chest) - At(Bone.Spine), Quaternion.Slerp(hips, chest, 0.5f));
        Limb(Bone.UpperArmL, rib + Vector3.Transform(At(Bone.UpperArmL) - At(Bone.Chest), chest), pose.HandL, pose.ElbowL, -Vector3.UnitZ, 0.075f);
        Limb(Bone.UpperArmR, rib + Vector3.Transform(At(Bone.UpperArmR) - At(Bone.Chest), chest), pose.HandR, pose.ElbowR, -Vector3.UnitZ, 0.075f);

        Vector3 lift = Vector3.UnitY * _ankle;
        Limb(Bone.UpperLegL, pose.Hips + Vector3.Transform(At(Bone.UpperLegL) - At(Bone.Hips), hips), pose.FootL + lift, pose.KneeL, Vector3.UnitZ, 0f);
        Limb(Bone.UpperLegR, pose.Hips + Vector3.Transform(At(Bone.UpperLegR) - At(Bone.Hips), hips), pose.FootR + lift, pose.KneeR, Vector3.UnitZ, 0f);
        Foot(Bone.FootL, Bone.LowerLegL, pose.ToesL, pose.Flat);
        Foot(Bone.FootR, Bone.LowerLegR, pose.ToesR, pose.Flat);

        for (int i = 0; i < _nodes.Length; i++)
        {
            Quaternion world = _turn[i] * _rest[i];
            Quaternion parent = i == 0 ? Quaternion.Inverse(_armatureTurn) : _turn[Parents[i]] * _rest[Parents[i]];
            _nodes[i].Rotation = Quaternion.Normalize(Quaternion.Inverse(parent) * world);
        }

        _nodes[0].Position = Vector3.Transform(pose.Hips, _toArmature);
    }

    private void Set(Bone bone, Quaternion turn) => _turn[(int)bone] = Quaternion.Normalize(turn);

    private void Foot(Bone foot, Bone shin, float toes, float flat)
    {
        Quaternion follow = _turn[(int)shin] * Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.5f * (1f - flat));
        Quaternion turn = Quaternion.Slerp(follow, Quaternion.CreateFromAxisAngle(Vector3.UnitY, toes), flat);
        Set(foot, turn);
        Set(foot + 1, turn);
    }

    /// <summary>Two bones from a joint to a target, bending towards a pole.</summary>
    private void Limb(Bone upper, Vector3 joint, Vector3 target, Vector3 pole, Vector3 restPole, float palm)
    {
        Bone lower = upper + 1, end = upper + 2;
        float a = Vector3.Distance(At(upper), At(lower));
        float b = Vector3.Distance(At(lower), At(end)) + palm;
        Vector3 reach = target - joint;
        float distance = Math.Clamp(reach.Length(), MathF.Abs(a - b) + 0.02f, (a + b) * 0.998f);
        Vector3 direction = reach.LengthSquared() > 1e-8f ? Vector3.Normalize(reach) : -Vector3.UnitY;
        Vector3 side = pole - (direction * Vector3.Dot(pole, direction));
        side = side.LengthSquared() > 1e-5f ? Vector3.Normalize(side) : Vector3.Normalize(Vector3.Cross(direction, MathF.Abs(direction.X) < 0.8f ? Vector3.UnitX : Vector3.UnitZ));
        float along = ((a * a) + (distance * distance) - (b * b)) / (2f * distance);
        float bend = MathF.Sqrt(MathF.Max((a * a) - (along * along), 0f));
        Vector3 elbow = joint + (direction * along) + (side * bend);
        Vector3 first = Vector3.Normalize(elbow - joint);
        Vector3 second = Vector3.Normalize(joint + (direction * distance) - elbow);

        // The plane the limb bends in keeps both halves from twisting against each other.
        Vector3 plane = Vector3.Cross(direction, side);
        Vector3 restFirst = Vector3.Normalize(At(lower) - At(upper));
        Vector3 restSecond = Vector3.Normalize(At(end) - At(lower));
        Vector3 restPlane = Vector3.Normalize(Vector3.Cross(restFirst, restPole));
        Quaternion turn = Frame(first, plane) * Quaternion.Inverse(Frame(restFirst, restPlane));
        Quaternion turnLower = Frame(second, plane) * Quaternion.Inverse(Frame(restSecond, restPlane));
        Set(upper, turn);
        Set(lower, turnLower);
        if (end is Bone.HandL or Bone.HandR)
        {
            Set(end, turnLower);
        }
    }
}
