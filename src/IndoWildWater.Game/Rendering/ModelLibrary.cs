using System.Numerics;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Profile;
using ThreeNet;

namespace IndoWildWater.Game.Rendering;

/// <summary>What a plain prop is made of, as far as the shader is concerned.</summary>
public enum PropKind
{
    Solid,
    Plant,
    Wings,
    Fish,

    /// <summary>Something solid with plants growing on it: leaves, but no bending in the wind.</summary>
    Overgrown,
}

/// <summary>
/// The models of one scene. A mesh is loaded once and shared; the few materials that exist
/// differ only in how the vertex shader moves them.
/// </summary>
public sealed class ModelLibrary
{
    private readonly Dictionary<string, Geometry> _meshes = [];
    private readonly Dictionary<PropKind, Material> _materials = [];
    private readonly IAssetSource _assets;
    private readonly Shader _prop;
    private readonly Shader _gear;
    private readonly Shader _person;
    private readonly Shader _animal;
    private readonly Dictionary<string, Texture> _pictures = [];
    private readonly Dictionary<string, Material> _hides = [];
    private readonly Atmosphere _air;
    private readonly float _detail;

    public ModelLibrary(Scene scene, IAssetSource assets, Palette palette, Atmosphere air, Quality quality)
    {
        Scene = scene;
        Palette = palette;
        _assets = assets;
        _air = air;
        _detail = quality.Detail;
        _prop = scene.CreateShader(Shaders.For(Shaders.Prop, quality.Lean), name: "iww.prop");
        _gear = scene.CreateShader(Shaders.For(Shaders.Gear, quality.Lean), name: "iww.gear");
        _person = scene.CreateShader(Shaders.For(Shaders.Person, quality.Lean), name: "iww.person");
        _animal = scene.CreateShader(Shaders.For(Shaders.Animal, quality.Lean), name: "iww.animal");
        MaterialOptions shared = palette.PropMaterial(scene, _prop);
        MaterialOptions plants = palette.PlantMaterial(shared, scene.CreateShader(Shaders.For(Shaders.Plant, quality.Lean), name: "iww.plant"), Picture("leaves"));
        foreach (PropKind kind in Enum.GetValues<PropKind>())
        {
            _materials[kind] = scene.CreateMaterial(Tune(kind is PropKind.Plant or PropKind.Overgrown ? plants : shared, kind));
        }
    }

    public Scene Scene { get; }

    public Palette Palette { get; }

    /// <summary>Height of the sea, for the wet line on rocks. Rivers leave it far below.</summary>
    public float WaterLevel { get; set; } = -1000f;

    private MaterialOptions Tune(MaterialOptions options, PropKind kind) => options with
    {
        Custom0 = new Vector4(_air.Wind, kind == PropKind.Plant ? 1f : 0f, kind == PropKind.Wings ? 1f : 0f, kind == PropKind.Fish ? 1f : 0f),
        Custom1 = new Vector4(WaterLevel, _air.Rain, _detail, _air.Lamps),
    };

    public Material MaterialOf(PropKind kind) => _materials[kind];

    /// <summary>Applies a new <see cref="WaterLevel"/>.</summary>
    public void Refresh()
    {
        foreach ((PropKind kind, Material material) in _materials)
        {
            material.Options = Tune(material.Options, kind);
        }

        foreach (Material hide in _hides.Values)
        {
            hide.Options = hide.Options with { Custom1 = new Vector4(WaterLevel, _air.Rain, _detail, _air.Lamps) };
        }
    }

    /// <summary>A picture from textures/, loaded once.</summary>
    private Texture Picture(string name, bool srgb = true)
    {
        if (!_pictures.TryGetValue(name, out Texture? picture))
        {
            _pictures[name] = picture = Scene.LoadTexture(_assets.Read($"textures/{name}.png"), srgb);
            picture.SetSampler(WrapMode.ClampToEdge, WrapMode.ClampToEdge, linearFilter: true, mipmaps: true, anisotropy: _detail > 0.5f ? 4 : 1);
        }

        return picture;
    }

    /// <summary>The material of an animal that has a picture for a hide, or nothing.</summary>
    private Material? Hide(string name, PropKind kind)
    {
        if (name is not ("crocodile" or "orangutan" or "shark" or "manta"))
        {
            return null;
        }

        if (!_hides.TryGetValue(name, out Material? hide))
        {
            _hides[name] = hide = Scene.CreateMaterial(Tune(
                MaterialOptions.Pbr(Vector4.One, 0f, 0.6f) with { BaseColorMap = Picture("animal_" + name), Shader = _animal }, kind));
        }

        return hide;
    }

    /// <summary>A prop material with some palette columns repainted.</summary>
    public Material Painted(IReadOnlyDictionary<string, Vector3> colors, PropKind kind = PropKind.Solid) =>
        Scene.CreateMaterial(Tune(Palette.PropMaterial(Scene, _prop, colors), kind));

    /// <summary>The two materials of a person: the body with its clothes, and everything strapped on.</summary>
    public (MaterialOptions Body, MaterialOptions Gear) PersonOptions(PlayerLook look)
    {
        MaterialOptions gear = Palette.PersonMaterial(Scene, _gear, look) with { Custom1 = new Vector4(-1000f, 0.55f + (_air.Rain * 0.4f), 0f, 0f) };
        string name = look.Female ? "person_female" : "person_male";
        return (gear with { Shader = _person, BaseColorMap = Picture(name), MetallicRoughnessMap = Picture(name + "_mask", srgb: false), EmissiveMap = gear.BaseColorMap }, gear);
    }

    /// <summary>The mesh of a single part model.</summary>
    public Geometry Mesh(string name)
    {
        if (_meshes.TryGetValue(name, out Geometry? mesh))
        {
            return mesh;
        }

        ImportResult import = Import(name);
        Node source = MeshNodes(import.Root).FirstOrDefault() ?? throw new InvalidDataException($"The model '{name}' has no mesh.");
        mesh = source.Geometry!;
        import.Root.Visible = false;
        _meshes[name] = mesh;
        return mesh;
    }

    public ImportResult Import(string name) => Scene.LoadGltf(_assets.Read($"models/{name}.glb"));

    /// <summary>Adds one prop.</summary>
    public Node Place(string name, Vector3 position = default, float heading = 0f, float scale = 1f, PropKind kind = PropKind.Solid, Node? parent = null, Material? material = null)
    {
        Node node = Scene.AddMesh(Mesh(name), material ?? Hide(name, kind) ?? _materials[kind], parent, name);
        node.SetTransform(position, Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading), new Vector3(scale));
        return node;
    }

    /// <summary>The boat or board of a craft, coloured to go with whoever owns it.</summary>
    public Node Craft(CraftSpec craft, PlayerLook look, float ghost = 0f)
    {
        Dictionary<string, Vector3> colors = [];
        if (craft.Id is not ("canoe" or "tube"))
        {
            Swatch main = LookOptions.Fabrics[Math.Clamp(look.Vest, 0, LookOptions.Fabrics.Count - 1)];
            Swatch accent = LookOptions.Fabrics[Math.Clamp(look.Top, 0, LookOptions.Fabrics.Count - 1)];
            colors["craft_primary"] = new Vector3(main.R, main.G, main.B);
            colors["craft_accent"] = new Vector3(accent.R, accent.G, accent.B);
        }

        Material material = Painted(colors);
        if (ghost > 0f)
        {
            material.Options = material.Options with { AlphaMode = AlphaMode.Blend, BaseColor = new Vector4(0.6f, 0.95f, 1f, ghost), DepthWrite = false, RenderOrder = 10 };
        }

        Node node = Place(craft.Model, material: material);
        node.CastShadow = ghost <= 0f;
        return node;
    }

    /// <summary>Every node under <paramref name="root"/> that draws something.</summary>
    public static IEnumerable<Node> MeshNodes(Node root)
    {
        Stack<Node> pending = new([root]);
        while (pending.TryPop(out Node? node))
        {
            if (node.Geometry is not null)
            {
                yield return node;
            }

            foreach (Node child in node.Children)
            {
                pending.Push(child);
            }
        }
    }
}

/// <summary>
/// Plants, rocks and houses in bulk. Copies of a model within a stretch of the map become one
/// instanced draw, which disappears as a whole beyond the draw distance.
/// </summary>
public sealed class Scatter(ModelLibrary models, float cell = 70f)
{
    private readonly Dictionary<(string Model, PropKind Kind, int X, int Z), List<Matrix4x4>> _groups = [];

    public int Count { get; private set; }

    public void Add(string model, Vector3 position, float heading, float scale = 1f, PropKind kind = PropKind.Solid, Vector3? stretch = null, float tilt = 0f)
    {
        (string, PropKind, int, int) key = (model, kind, (int)MathF.Floor(position.X / cell), (int)MathF.Floor(position.Z / cell));
        if (!_groups.TryGetValue(key, out List<Matrix4x4>? list))
        {
            _groups[key] = list = [];
        }

        Vector3 size = (stretch ?? Vector3.One) * scale;
        list.Add(Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationX(tilt) * Matrix4x4.CreateRotationY(heading) * Matrix4x4.CreateTranslation(position));
        Count++;
    }

    /// <summary>Turns what was collected into nodes.</summary>
    /// <param name="distance">How far a group is drawn, by model; big things reach further.</param>
    /// <param name="shadows">Whether a model casts a shadow.</param>
    public void Build(Func<string, float> distance, Func<string, bool> shadows)
    {
        foreach (((string model, PropKind kind, int x, int z), List<Matrix4x4> list) in _groups)
        {
            Geometry mesh = models.Mesh(model);
            Vector3 center = new((x + 0.5f) * cell, 0f, (z + 0.5f) * cell);
            float level = 0f;
            foreach (Matrix4x4 item in list)
            {
                level += item.Translation.Y / list.Count;
            }

            center.Y = level;
            Matrix4x4 shift = Matrix4x4.CreateTranslation(-center);
            Node node = models.Scene.AddMesh(mesh, models.MaterialOf(kind), name: model);
            node.Position = center;
            node.SetInstances(list.Select(m => m * shift).ToArray());
            node.CastShadow = shadows(model);
            float reach = distance(model);
            if (float.IsFinite(reach))
            {
                node.SetLevelsOfDetail((mesh, reach + (cell * 0.7f)), (null, float.PositiveInfinity));
            }
        }

        _groups.Clear();
    }
}
