namespace IndoWildWater.Core.Profile;

/// <summary>
/// What the player looks like. None of it changes a single number in the simulation:
/// body, face and clothes are the player's business.
/// </summary>
public sealed record PlayerLook
{
    public bool Female { get; init; }

    /// <summary>Index into <see cref="LookOptions.Skins"/>.</summary>
    public int Skin { get; init; } = 2;

    /// <summary>"short", "long", "bun" or "hijab". Every style is open to everybody.</summary>
    public string Hair { get; init; } = "short";

    public int HairColor { get; init; }

    public int EyeColor { get; init; }

    public int Top { get; init; }

    public int TopAccent { get; init; } = 4;

    public int Bottom { get; init; } = 9;

    public int Vest { get; init; } = 5;

    public int Helmet { get; init; } = 8;

    /// <summary>Wear the helmet when surfing too. On a river everybody wears one.</summary>
    public bool HelmetOnWaves { get; init; }

    /// <summary>0.92..1.08.</summary>
    public float Height { get; init; } = 1f;

    /// <summary>0.9 slim .. 1.1 broad.</summary>
    public float Build { get; init; } = 1f;

    public static PlayerLook Bima => new() { Female = false, Skin = 2, Hair = "short", Top = 0, TopAccent = 4 };

    public static PlayerLook Nadia => new() { Female = true, Skin = 1, Hair = "long", Top = 7, TopAccent = 8 };
}

/// <summary>A colour in the wardrobe, in sRGB.</summary>
public readonly record struct Swatch(string Id, byte R, byte G, byte B, int Level = 1, int Eco = 0);

public static class LookOptions
{
    public static IReadOnlyList<Swatch> Skins { get; } =
    [
        new("kuning", 224, 176, 136), new("sawo1", 198, 144, 104), new("sawo2", 172, 114, 78), new("sawo3", 142, 90, 60), new("coklat", 108, 68, 46), new("gelap", 74, 46, 34),
    ];

    public static IReadOnlyList<Swatch> HairColors { get; } =
    [
        new("hitam", 22, 18, 18), new("coklat", 62, 40, 28), new("matahari", 122, 80, 42), new("merah", 128, 40, 30), new("biru", 34, 70, 128), new("abu", 128, 128, 132),
    ];

    public static IReadOnlyList<Swatch> EyeColors { get; } =
    [
        new("coklat", 52, 32, 22), new("hitam", 20, 14, 12), new("madu", 108, 70, 32), new("abu", 84, 92, 96),
    ];

    /// <summary>Clothes, vests and helmets. The later ones are earned, by level or by cleaning rivers.</summary>
    public static IReadOnlyList<Swatch> Fabrics { get; } =
    [
        new("teal", 18, 128, 134), new("navy", 24, 48, 92), new("maroon", 122, 30, 38), new("daun", 44, 104, 62), new("marigold", 240, 168, 40),
        new("oranye", 230, 92, 34), new("koral", 232, 104, 96), new("langit", 84, 164, 214), new("putih", 236, 236, 230), new("hitam", 32, 36, 44),
        new("ungu", 108, 70, 150, 4), new("lime", 176, 212, 52, 6), new("neon", 60, 232, 220, 9), new("emas", 212, 164, 62, 12),
        new("bakau", 62, 92, 72, 1, 150), new("sungai", 40, 120, 116, 1, 400), new("terumbu", 226, 92, 128, 1, 900),
    ];

    public static IReadOnlyList<string> HairStyles { get; } = ["short", "long", "bun", "hijab"];
}
