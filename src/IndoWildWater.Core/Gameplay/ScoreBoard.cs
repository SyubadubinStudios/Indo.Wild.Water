namespace IndoWildWater.Core.Gameplay;

/// <summary>A trick and what it is worth.</summary>
public sealed record Trick(string Id, int Points, float Adrenaline);

public static class TrickBook
{
    // Surfing: the table of the design document.
    public static readonly Trick BottomTurn = new("bottomturn", 100, 0.05f);
    public static readonly Trick Cutback = new("cutback", 250, 0.10f);
    public static readonly Trick Floater = new("floater", 350, 0.12f);
    public static readonly Trick Snap = new("snap", 400, 0.14f);
    public static readonly Trick Aerial = new("aerial", 500, 0.16f);
    public static readonly Trick Aerial360 = new("aerial360", 1000, 0.26f);
    public static readonly Trick Aerial720 = new("aerial720", 2200, 0.45f);
    public static readonly Trick Backflip = new("backflip", 1500, 0.34f);
    public static readonly Trick BarrelRide = new("barrel", 2000, 0.40f);
    public static readonly Trick PerfectBarrel = new("perfectbarrel", 3000, 0.60f);

    // Rivers.
    public static readonly Trick Boof = new("boof", 300, 0.14f);
    public static readonly Trick BigAir = new("bigair", 500, 0.20f);
    public static readonly Trick Spin360 = new("spin360", 600, 0.22f);
    public static readonly Trick NearMiss = new("nearmiss", 75, 0.05f);
    public static readonly Trick CleanRapid = new("cleanrapid", 400, 0.18f);
    public static readonly Trick RiskyLine = new("riskyline", 500, 0.20f);
    public static readonly Trick HipSnap = new("hipsnap", 200, 0.08f);

    public static IReadOnlyList<Trick> All { get; } =
    [
        BottomTurn, Cutback, Floater, Snap, Aerial, Aerial360, Aerial720, Backflip, BarrelRide, PerfectBarrel,
        Boof, BigAir, Spin360, NearMiss, CleanRapid, RiskyLine, HipSnap,
    ];
}

/// <summary>Points, combo and adrenaline of a run.</summary>
public sealed class ScoreBoard
{
    /// <summary>Seconds between tricks before a combo is banked.</summary>
    public const float ComboWindow = 4.5f;

    public const int MaxMultiplier = 8;

    private string? _last;

    /// <summary>Points in the bank.</summary>
    public int Total { get; private set; }

    /// <summary>Points of the running combo, before the multiplier.</summary>
    public int Pending { get; private set; }

    public int Multiplier { get; private set; } = 1;

    /// <summary>0..1, what is left of the combo window.</summary>
    public float ComboLeft { get; private set; }

    public int BestCombo { get; private set; }

    public int Tricks { get; private set; }

    /// <summary>The meter that pays for a boost, 0..1.</summary>
    public float Adrenaline { get; private set; }

    /// <summary>The last trick, for the HUD.</summary>
    public Trick? Latest { get; private set; }

    /// <summary>Records a trick and returns the points it added before the multiplier.</summary>
    public int Add(Trick trick, float quality = 1f)
    {
        // The same thing twice in a row is worth less each time.
        bool repeated = trick.Id == _last && trick.Points >= 100;
        int points = (int)MathF.Round(trick.Points * Math.Clamp(quality, 0.25f, 1.5f) * (repeated ? 0.5f : 1f) / 5f) * 5;
        _last = trick.Id;
        Latest = trick;
        Tricks++;
        Pending += points;
        if (!repeated)
        {
            Multiplier = Math.Min(Multiplier + 1, MaxMultiplier);
        }

        ComboLeft = 1f;
        Charge(trick.Adrenaline * quality);
        return points;
    }

    /// <summary>Points that are not a trick: gates, tokens, people pulled out of the water.</summary>
    public void Award(int points) => Total += points;

    public void Charge(float amount) => Adrenaline = Math.Clamp(Adrenaline + amount, 0f, 1f);

    /// <summary>Burns adrenaline and returns how strongly the boost is running, 0..1.</summary>
    public float Spend(float dt)
    {
        if (Adrenaline <= 0.001f)
        {
            return 0f;
        }

        Adrenaline = MathF.Max(0f, Adrenaline - (dt * 0.30f));
        return 1f;
    }

    /// <summary>Lets the combo run down; it is banked when the window closes.</summary>
    public void Step(float dt, bool hold = false)
    {
        if (Pending == 0 || hold)
        {
            return;
        }

        ComboLeft -= dt / ComboWindow;
        if (ComboLeft <= 0f)
        {
            Bank();
        }
    }

    /// <summary>Pays the combo out.</summary>
    public int Bank()
    {
        int worth = Pending * Math.Max(Multiplier - 1, 1);
        Total += worth;
        BestCombo = Math.Max(BestCombo, worth);
        Reset();
        return worth;
    }

    /// <summary>A fall keeps the bare points and loses the multiplier.</summary>
    public void Break()
    {
        Total += Pending / 2;
        Reset();
        Adrenaline *= 0.4f;
    }

    private void Reset()
    {
        Pending = 0;
        Multiplier = 1;
        ComboLeft = 0f;
        _last = null;
    }
}
