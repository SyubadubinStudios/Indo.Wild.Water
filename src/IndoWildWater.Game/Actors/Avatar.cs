using System.Numerics;
using IndoWildWater.Core.Profile;
using IndoWildWater.Game.Rendering;
using ThreeNet;

namespace IndoWildWater.Game.Actors;

/// <summary>A person: the model, dressed by a <see cref="PlayerLook"/>, and the pose it is easing into.</summary>
public sealed class Avatar
{
    private readonly Dictionary<string, Node> _parts = [];
    private readonly Rig _rig;
    private readonly ModelLibrary _models;
    private readonly bool _lite;
    private Pose _pose;
    private bool _posed;

    public Avatar(ModelLibrary models, PlayerLook look, bool helmet, bool vest, bool lite = false, Node? parent = null)
    {
        _models = models;
        _lite = lite;
        Look = look;
        string file = (look.Female ? "char_female" : "char_male") + (lite ? "_lite" : "");
        ImportResult import = models.Import(file);
        Node model = import.Root;
        _rig = new Rig(model);
        Node = models.Scene.CreateNode(parent, "avatar");
        model.Parent = Node;
        foreach (Node part in ModelLibrary.MeshNodes(model))
        {
            string name = part.Name.Split('.')[0];
            if (lite && !Wears(name, look, helmet, vest))
            {
                // Nobody changes clothes in a crowd, and an unused part still costs a skin.
                part.Remove();
                continue;
            }

            _parts[name] = part;
        }

        Paint(look);
        Dress(look, helmet, vest);
        Node.Scale = new Vector3(look.Build, look.Height, look.Build);
    }

    /// <summary>Where the person is; the pose is relative to it.</summary>
    public Node Node { get; }

    public PlayerLook Look { get; private set; }

    public Body Body => _rig.Body;

    public IEnumerable<Node> Parts => _parts.Values;

    /// <summary>Changes clothes without loading anything.</summary>
    public void Dress(PlayerLook look, bool helmet, bool vest)
    {
        if (look != Look)
        {
            Look = look;
            Paint(look);
            Node.Scale = new Vector3(look.Build, look.Height, look.Build);
        }

        foreach ((string name, Node part) in _parts)
        {
            part.Visible = Wears(name, look, helmet, vest);
        }
    }

    private static bool Wears(string part, PlayerLook look, bool helmet, bool vest) => part switch
    {
        "body" => true,
        "helmet" => helmet,
        "vest" => vest,
        // Short hair is part of the body. A helmet covers a bun whole; it goes over a hijab and in front of a ponytail.
        "hair_hijab_neck" => look.Hair == "hijab",
        _ => part == "hair_" + look.Hair && !(helmet && look.Hair == "bun"),
    };

    /// <summary>Restyles the imported materials. Attaching another material would drop the skin with the old one.</summary>
    private void Paint(PlayerLook look)
    {
        (MaterialOptions body, MaterialOptions gear) = _models.PersonOptions(look);
        HashSet<uint> done = [];
        foreach ((string name, Node part) in _parts)
        {
            if (part.Material is { } material && done.Add(material.Id))
            {
                material.Options = name == "body" ? body : gear;
            }
        }
    }

    /// <summary>Skins on the graphics card when it can, which leaves the processor to the water.</summary>
    public void UseGpuSkinning()
    {
        foreach (Node part in _parts.Values)
        {
            part.GpuSkinning = true;
        }
    }

    public void SetShadows(bool cast)
    {
        foreach ((string name, Node part) in _parts)
        {
            part.CastShadow = cast && (!_lite || name == "body");
        }
    }

    /// <summary>Moves towards a pose. <paramref name="rate"/> is how quickly, per second.</summary>
    public void Ease(in Pose target, float rate, float dt)
    {
        _pose = _posed ? Pose.Blend(_pose, target, 1f - MathF.Exp(-rate * dt)) : target;
        _posed = true;
        _rig.Apply(_pose);
    }

    /// <summary>Forgets the last pose, after a jump in time.</summary>
    public void Snap() => _posed = false;
}
