using System.Numerics;
using System.Text.Json;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Profile;
using ThreeNet;

namespace IndoWildWater.Game.Rendering;

/// <summary>One colour of the shared palette.</summary>
public readonly record struct PaletteEntry(string Name, Vector3 Color, float Roughness, float Metallic);

/// <summary>
/// The colours of every model. A model only knows columns; the texture that gives the columns
/// their colour is built here, so a boat, an outfit or a whole species is recoloured without
/// touching its mesh.
/// </summary>
public sealed class Palette
{
    private readonly int _columns;
    private readonly PaletteEntry[] _props;
    private readonly PaletteEntry[] _people;

    public Palette(IAssetSource assets)
    {
        using JsonDocument document = JsonDocument.Parse(assets.Read("models/palette.json"));
        _columns = document.RootElement.GetProperty("columns").GetInt32();
        _props = Entries(document.RootElement.GetProperty("props"));
        _people = Entries(document.RootElement.GetProperty("character"));
    }

    public IReadOnlyList<PaletteEntry> Props => _props;

    private static PaletteEntry[] Entries(JsonElement list) =>
    [
        .. list.EnumerateArray().Select(e => new PaletteEntry(
            e.GetProperty("name").GetString()!,
            new Vector3(e.GetProperty("r").GetSingle(), e.GetProperty("g").GetSingle(), e.GetProperty("b").GetSingle()),
            e.GetProperty("roughness").GetSingle(),
            e.GetProperty("metallic").GetSingle())),
    ];

    /// <summary>A material for props, with some columns replaced.</summary>
    public MaterialOptions PropMaterial(Scene scene, Shader shader, IReadOnlyDictionary<string, Vector3>? changes = null) =>
        Build(scene, shader, _props, changes) with { OcclusionMap = NoiseTexture.Of(scene) };

    /// <summary>A material for what a person with this <paramref name="look"/> wears.</summary>
    public MaterialOptions PersonMaterial(Scene scene, Shader shader, PlayerLook look) =>
        Build(scene, shader, _people, new Dictionary<string, Vector3>
        {
            ["skin"] = Pick(LookOptions.Skins, look.Skin),
            ["hair"] = Pick(LookOptions.HairColors, look.HairColor),
            ["iris"] = Pick(LookOptions.EyeColors, look.EyeColor),
            ["top"] = Pick(LookOptions.Fabrics, look.Top),
            ["top_accent"] = Pick(LookOptions.Fabrics, look.TopAccent),
            ["bottom"] = Pick(LookOptions.Fabrics, look.Bottom),
            ["bottom_accent"] = Pick(LookOptions.Fabrics, look.TopAccent),
            ["vest"] = Pick(LookOptions.Fabrics, look.Vest),
            ["helmet"] = Pick(LookOptions.Fabrics, look.Helmet),
            ["helmet_accent"] = Pick(LookOptions.Fabrics, look.Helmet) * 0.72f,
        });

    /// <summary>A material for plants: <paramref name="leaves"/> on the cards, the palette for everything else.</summary>
    public MaterialOptions PlantMaterial(MaterialOptions props, Shader shader, Texture leaves) =>
        props with { Shader = shader, EmissiveMap = props.BaseColorMap, BaseColorMap = leaves };

    private static Vector3 Pick(IReadOnlyList<Swatch> swatches, int index)
    {
        Swatch swatch = swatches[Math.Clamp(index, 0, swatches.Count - 1)];
        return new Vector3(swatch.R, swatch.G, swatch.B);
    }

    private MaterialOptions Build(Scene scene, Shader shader, PaletteEntry[] entries, IReadOnlyDictionary<string, Vector3>? changes)
    {
        byte[] color = new byte[_columns * 4];
        byte[] rough = new byte[_columns * 4];
        for (int i = 0; i < _columns; i++)
        {
            PaletteEntry entry = i < entries.Length ? entries[i] : new PaletteEntry("", new Vector3(255, 0, 255), 0.6f, 0f);
            Vector3 value = changes is not null && changes.TryGetValue(entry.Name, out Vector3 other) ? other : entry.Color;
            color[(i * 4) + 0] = (byte)Math.Clamp(value.X, 0f, 255f);
            color[(i * 4) + 1] = (byte)Math.Clamp(value.Y, 0f, 255f);
            color[(i * 4) + 2] = (byte)Math.Clamp(value.Z, 0f, 255f);
            color[(i * 4) + 3] = 255;
            rough[(i * 4) + 1] = (byte)(entry.Roughness * 255f);
            rough[(i * 4) + 2] = (byte)(entry.Metallic * 255f);
            rough[(i * 4) + 3] = 255;
        }

        // Read in the middle of a column, where filtering changes nothing. It is there for the noise, which shares the sampler.
        Texture colors = scene.CreateTexture(_columns, 1, color);
        colors.SetSampler(WrapMode.ClampToEdge, WrapMode.ClampToEdge, linearFilter: true, mipmaps: false, anisotropy: 1);
        Texture surface = scene.CreateTexture(_columns, 1, rough, TextureFormat.Rgba8Unorm);
        surface.SetSampler(WrapMode.ClampToEdge, WrapMode.ClampToEdge, linearFilter: true, mipmaps: false, anisotropy: 1);
        return MaterialOptions.Pbr(Vector4.One, 1f, 1f) with
        {
            BaseColorMap = colors,
            MetallicRoughnessMap = surface,
            CullMode = CullMode.None,
            Shader = shader,
            Custom1 = new Vector4(-1000f, 0f, 0f, 0f),
        };
    }
}
