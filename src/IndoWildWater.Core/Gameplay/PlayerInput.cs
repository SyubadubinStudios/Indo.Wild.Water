namespace IndoWildWater.Core.Gameplay;

/// <summary>How forgiving the water is.</summary>
public enum Handling
{
    Arcade,
    Simulation,
}

/// <summary>What the player is asking for this frame, whatever they are holding.</summary>
public struct PlayerInput
{
    /// <summary>-1 left, 1 right.</summary>
    public float Steer;

    /// <summary>1 paddles forward or pumps, -1 back paddles or stalls.</summary>
    public float Drive;

    /// <summary>Shifts body weight: flips in the air, balance on the water.</summary>
    public float Lean;

    /// <summary>Crouch in a barrel, brace in a rapid, roll a kayak back up.</summary>
    public bool Brace;

    /// <summary>Take off, jump, throw the rescue rope.</summary>
    public bool Action;

    /// <summary>True only on the frame <see cref="Action"/> went down.</summary>
    public bool ActionPressed;

    /// <summary>Spends adrenaline.</summary>
    public bool Boost;
}

public enum EventKind
{
    Trick,
    Splash,
    Land,
    Hit,
    Near,
    Capsize,
    Recover,
    Wipeout,
    TakeOff,
    Launch,
    BarrelEnter,
    BarrelExit,
    Gate,
    Checkpoint,
    Pickup,
    Trash,
    Token,
    Rescue,
    CrewLost,
    CrewBack,
    Warning,
    Stroke,
    Boost,
    WaveComing,
    Photo,
    Finish,
    Fail,
}

/// <summary>Something happened that deserves a sound, a splash or a line on the screen.</summary>
/// <param name="Kind">What it was.</param>
/// <param name="Position">Where.</param>
/// <param name="Strength">How hard, about 0..1.</param>
/// <param name="Points">Points it was worth.</param>
/// <param name="Text">Localization key to show, or null for nothing.</param>
public readonly record struct GameEvent(EventKind Kind, System.Numerics.Vector3 Position, float Strength = 1f, int Points = 0, string? Text = null);

/// <summary>The events of a frame. Reused, so a frame allocates nothing.</summary>
public sealed class EventQueue
{
    private readonly List<GameEvent> _events = new(32);

    public IReadOnlyList<GameEvent> Items => _events;

    public void Add(in GameEvent item) => _events.Add(item);

    public void Clear() => _events.Clear();
}
