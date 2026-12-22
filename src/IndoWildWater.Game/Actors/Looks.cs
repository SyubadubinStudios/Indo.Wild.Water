using IndoWildWater.Core.Profile;

namespace IndoWildWater.Game.Actors;

/// <summary>What everybody else is wearing.</summary>
public static class Looks
{
    // Top, accent, bottom, vest, helmet: indices into the fabrics.
    private static readonly (int, int, int, int, int)[] Outfits =
    [
        (0, 4, 9, 5, 8), (1, 8, 9, 5, 4), (2, 4, 9, 0, 8), (3, 8, 9, 4, 5), (6, 8, 1, 0, 8), (7, 8, 1, 5, 1), (8, 2, 1, 2, 2), (9, 4, 9, 4, 9), (5, 9, 9, 1, 8),
    ];

    /// <summary>Another athlete. The same number always gives the same person.</summary>
    public static PlayerLook Athlete(int seed, bool female)
    {
        Random random = new((seed * 7919) + (female ? 1 : 0));
        (int top, int accent, int bottom, int vest, int helmet) = Outfits[random.Next(Outfits.Length)];
        return new PlayerLook
        {
            Female = female,
            Skin = random.Next(LookOptions.Skins.Count),
            Hair = female ? new[] { "long", "bun", "hijab", "short" }[random.Next(4)] : random.Next(4) == 0 ? "bun" : "short",
            HairColor = random.Next(Math.Min(3, LookOptions.HairColors.Count)),
            Top = top,
            TopAccent = accent,
            Bottom = bottom,
            Vest = vest,
            Helmet = helmet,
            Height = 0.95f + (random.NextSingle() * 0.09f),
            Build = 0.95f + (random.NextSingle() * 0.1f),
        };
    }

    /// <summary>
    /// People of the villages along the river: earth red, indigo and gold, the colours woven into
    /// ulos, sasirangan and noken. They are neighbours, and they are dressed for a visit.
    /// </summary>
    public static PlayerLook Villager(int seed, bool female) => Athlete(seed + 300, female) with
    {
        Skin = Math.Clamp(LookOptions.Skins.Count - 1 - (seed % 3), 0, LookOptions.Skins.Count - 1),
        Hair = female ? (seed % 2 == 0 ? "bun" : "long") : "short",
        HairColor = 0,
        Top = new[] { 2, 9, 1, 4 }[seed & 3],
        TopAccent = new[] { 4, 8, 2 }[seed % 3],
        Bottom = new[] { 2, 1, 9 }[(seed + 1) % 3],
    };
}
