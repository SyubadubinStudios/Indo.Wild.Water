namespace IndoWildWater.Core.Craft;

public enum CraftClass
{
    /// <summary>Ridden standing, on a breaking wave.</summary>
    Board,

    /// <summary>Paddled by a crew.</summary>
    Raft,

    /// <summary>Paddled sitting, one person, can roll back up.</summary>
    Kayak,

    /// <summary>Paddled standing.</summary>
    StandUp,

    /// <summary>Lain on or sat in.</summary>
    Prone,
}

/// <summary>The eight numbers of a craft, 0..10, as the garage shows them.</summary>
public readonly record struct CraftStats(
    float Speed, float Acceleration, float Stability, float Agility, float Buoyancy, float Durability, float Grip, float Impact)
{
    public static CraftStats operator +(CraftStats a, CraftStats b) => new(
        Limit(a.Speed + b.Speed), Limit(a.Acceleration + b.Acceleration), Limit(a.Stability + b.Stability), Limit(a.Agility + b.Agility),
        Limit(a.Buoyancy + b.Buoyancy), Limit(a.Durability + b.Durability), Limit(a.Grip + b.Grip), Limit(a.Impact + b.Impact));

    /// <summary>Sum of all eight. An upgrade must not raise it by more than a rounding error.</summary>
    public float Total => Speed + Acceleration + Stability + Agility + Buoyancy + Durability + Grip + Impact;

    public float this[int index] => index switch
    {
        0 => Speed, 1 => Acceleration, 2 => Stability, 3 => Agility, 4 => Buoyancy, 5 => Durability, 6 => Grip, _ => Impact,
    };

    private static float Limit(float value) => Math.Clamp(value, 0f, 10f);
}

/// <summary>A craft the player can own.</summary>
/// <param name="Id">Stable name, used in saves.</param>
/// <param name="Model">File name of its model.</param>
/// <param name="Length">Hull length in metres.</param>
/// <param name="Beam">Hull width in metres.</param>
/// <param name="Seats">People aboard, the player included.</param>
/// <param name="Level">Player level it unlocks at.</param>
public sealed record CraftSpec(
    string Id, string Model, CraftClass Class, CraftStats Stats, float Length, float Beam, int Seats, int Level)
{
    public bool IsBoard => Class == CraftClass.Board;
}

/// <summary>A change to a craft that gives with one hand and takes with the other.</summary>
public sealed record Upgrade(string Id, CraftStats Change);

public static class CraftCatalog
{
    public static IReadOnlyList<CraftSpec> All { get; } =
    [
        // Boards.
        new("shortboard", "shortboard", CraftClass.Board, new(7, 7, 4, 8, 4, 5, 7, 5), 1.88f, .48f, 1, 1),
        new("longboard", "longboard", CraftClass.Board, new(6, 5, 9, 3, 8, 6, 6, 4), 2.80f, .58f, 1, 1),
        new("fish", "fish", CraftClass.Board, new(8, 8, 5, 6, 6, 5, 5, 4), 1.70f, .54f, 1, 3),
        new("gun", "gun", CraftClass.Board, new(10, 5, 6, 3, 6, 6, 8, 5), 2.45f, .48f, 1, 6),
        new("softboard", "softboard", CraftClass.Board, new(5, 6, 9, 4, 9, 7, 5, 6), 2.35f, .56f, 1, 1),
        new("riversurf", "riverboard_surf", CraftClass.Board, new(6, 7, 6, 8, 6, 6, 7, 6), 1.62f, .52f, 1, 4),
        new("urbanboard", "urbanboard", CraftClass.Board, new(6, 8, 6, 7, 5, 8, 5, 8), 1.55f, .50f, 1, 5),
        new("fantasy", "fantasyboard", CraftClass.Board, new(9, 8, 6, 8, 5, 5, 6, 4), 2.05f, .50f, 1, 10),

        // Boats and everything else that floats.
        new("raft", "raft", CraftClass.Raft, new(5, 5, 8, 4, 9, 8, 5, 8), 4.1f, 2.0f, 4, 1),
        new("kayak", "kayak_whitewater", CraftClass.Kayak, new(7, 8, 4, 9, 7, 6, 5, 5), 2.55f, .66f, 1, 1),
        new("riverkayak", "kayak_river", CraftClass.Kayak, new(9, 7, 5, 5, 6, 6, 7, 5), 3.9f, .60f, 1, 3),
        new("sup", "sup", CraftClass.StandUp, new(6, 6, 4, 6, 7, 6, 6, 5), 3.15f, .78f, 1, 2),
        new("bodyboard", "bodyboard", CraftClass.Prone, new(6, 7, 6, 8, 5, 6, 5, 7), 1.08f, .56f, 1, 2),
        new("riverboard", "riverboard", CraftClass.Prone, new(6, 6, 7, 7, 7, 8, 4, 8), 1.30f, .60f, 1, 4),
        new("rescueraft", "rescueraft", CraftClass.Raft, new(8, 7, 8, 4, 9, 8, 4, 7), 4.4f, 2.05f, 3, 5),
        new("tube", "tube", CraftClass.Prone, new(4, 4, 7, 6, 10, 6, 2, 10), 1.25f, 1.25f, 1, 1),
        new("canoe", "canoe", CraftClass.Kayak, new(7, 5, 6, 5, 8, 6, 7, 5), 4.9f, .86f, 1, 4),
    ];

    /// <summary>One per craft may be fitted. Each adds up to nothing: that is the rule they are tested against.</summary>
    public static IReadOnlyList<Upgrade> Upgrades { get; } =
    [
        new("none", default),
        new("carbon", new(2, 1, -1, 0, 0, -2, 0, 0)),
        new("reinforced", new(-1, -1, 0, 0, 0, 2, 0, 0)),
        new("widehull", new(-1, 0, 2, -1, 0, 0, 0, 0)),
        new("bigfins", new(0, 0, 0, -2, 0, 0, 2, 0)),
        new("lightcore", new(0, 2, 0, 1, 0, -1, 0, -2)),
        new("softnose", new(-1, 0, 0, 0, 0, 0, -1, 2)),
        new("floatpack", new(0, -1, 0, -1, 2, 0, 0, 0)),
    ];

    public static CraftSpec Get(string id) => All.FirstOrDefault(craft => craft.Id == id) ?? All[0];

    public static Upgrade GetUpgrade(string? id) => Upgrades.FirstOrDefault(upgrade => upgrade.Id == id) ?? Upgrades[0];
}
