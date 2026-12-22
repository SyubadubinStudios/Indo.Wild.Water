using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;

namespace IndoWildWater.Core.Gameplay;

/// <summary>Everything that decides how a run plays out. Same setup and same input, same run.</summary>
public sealed record RunSetup
{
    public string Arena { get; init; } = "uluwatu";

    public GameMode Mode { get; init; } = GameMode.FreeSurf;

    public string Craft { get; init; } = "shortboard";

    public string Upgrade { get; init; } = "none";

    public Handling Handling { get; init; } = Handling.Arcade;

    /// <summary>0 uses the arena's own seed; anything else grows a new course.</summary>
    public int Seed { get; init; }

    public TimeOfDay? Time { get; init; }

    public Weather? Weather { get; init; }

    /// <summary>0..1, how good the rivals are.</summary>
    public float RivalSkill { get; init; } = 0.6f;

    /// <summary>Small helps from the skill trees, each 0..1.</summary>
    public SkillEffects Skills { get; init; }
}

/// <summary>What the skill trees add. They round off mistakes; they never play the game.</summary>
public readonly record struct SkillEffects(float Balance, float Stamina, float Awareness, float Rescue, float Recovery);

public enum RunPhase
{
    Countdown,
    Running,
    Finished,
    Failed,
}

public enum Medal
{
    None,
    Bronze,
    Silver,
    Gold,
}

/// <summary>How a run ended.</summary>
public sealed record RunResult
{
    public required RunSetup Setup { get; init; }

    public bool Completed { get; init; }

    public Medal Medal { get; init; }

    public int Score { get; init; }

    public int BestCombo { get; init; }

    public int Tricks { get; init; }

    public float Time { get; init; }

    /// <summary>Place among everybody, 1 is first, 0 when nobody else ran.</summary>
    public int Place { get; init; }

    public int Rescued { get; init; }

    public int Trash { get; init; }

    public int Tokens { get; init; }

    /// <summary>Hidden badges found, by index.</summary>
    public IReadOnlyList<int> Badges { get; init; } = [];

    public int Photos { get; init; }

    public int Experience { get; init; }

    public int EcoPoints { get; init; }

    /// <summary>Localization key of the reason, when it was not completed.</summary>
    public string? Reason { get; init; }
}

/// <summary>Somebody on the leaderboard of a run.</summary>
public readonly record struct Standing(string Name, float Value, bool IsPlayer);

/// <summary>
/// One attempt at an arena. It knows nothing about pictures or sound: it takes input,
/// moves the simulation by a fixed step and reports what happened.
/// </summary>
public abstract class Run
{
    /// <summary>The one time step every simulation runs at, so a recording replays exactly.</summary>
    public const float FixedStep = 1f / 60f;

    private double _clock;

    protected Run(RunSetup setup)
    {
        Setup = setup;
        Arena = ArenaCatalog.Get(setup.Arena);
        Spec = CraftCatalog.Get(setup.Craft);
        Stats = Spec.Stats + CraftCatalog.GetUpgrade(setup.Upgrade).Change;
        Seed = setup.Seed == 0 ? Arena.Seed : setup.Seed;
        Countdown = 3.2f;
    }

    public RunSetup Setup { get; }

    public ArenaDefinition Arena { get; }

    public CraftSpec Spec { get; }

    public CraftStats Stats { get; }

    public int Seed { get; }

    public ScoreBoard Score { get; } = new();

    public EventQueue Events { get; } = new();

    public RunPhase Phase { get; protected set; } = RunPhase.Countdown;

    public float Countdown { get; private set; }

    /// <summary>Seconds since the start signal.</summary>
    public float Time { get; private set; }

    /// <summary>Seconds left, or null when nobody is counting.</summary>
    public float? TimeLeft { get; protected set; }

    /// <summary>Seconds the water has been running, countdown included.</summary>
    public double Clock => _clock;

    public bool Boosting { get; protected set; }

    /// <summary>Localization key of why the run failed.</summary>
    public string? FailReason { get; protected set; }

    public abstract Vector3 PlayerPosition { get; }

    public abstract Quaternion PlayerOrientation { get; }

    public abstract float PlayerSpeed { get; }

    /// <summary>0 relaxed, 1 at the edge: what the music follows.</summary>
    public abstract float Intensity { get; }

    /// <summary>0..1 through the run.</summary>
    public abstract float Progress { get; }

    /// <summary>The leaderboard as it stands, best first. Empty when riding alone.</summary>
    public abstract IReadOnlyList<Standing> Standings { get; }

    public void Step(in PlayerInput input)
    {
        const float dt = FixedStep;
        _clock += dt;
        Advance(dt);
        if (Phase == RunPhase.Countdown)
        {
            Countdown -= dt;
            if (Countdown <= 0f)
            {
                Phase = RunPhase.Running;
            }

            Idle(dt);
            return;
        }

        if (Phase != RunPhase.Running)
        {
            Idle(dt);
            return;
        }

        Time += dt;
        if (TimeLeft is { } left)
        {
            TimeLeft = MathF.Max(0f, left - dt);
        }

        Boosting = input.Boost && Score.Spend(dt) > 0f;
        Play(dt, input);
    }

    /// <summary>Lets the water run, whatever phase the run is in.</summary>
    protected abstract void Advance(float dt);

    /// <summary>Keeps everybody afloat while nobody is playing.</summary>
    protected abstract void Idle(float dt);

    protected abstract void Play(float dt, in PlayerInput input);

    public abstract RunResult Result();

    protected void Fail(string reason)
    {
        if (Phase == RunPhase.Running)
        {
            Score.Bank();
            Phase = RunPhase.Failed;
            FailReason = reason;
            Events.Add(new GameEvent(EventKind.Fail, PlayerPosition, 1f, 0, reason));
        }
    }

    protected void Finish()
    {
        if (Phase == RunPhase.Running)
        {
            Score.Bank();
            Phase = RunPhase.Finished;
            Events.Add(new GameEvent(EventKind.Finish, PlayerPosition));
        }
    }

    protected void Reward(Trick trick, float quality, Vector3 at)
    {
        int points = Score.Add(trick, quality);
        Events.Add(new GameEvent(EventKind.Trick, at, quality, points, "trick." + trick.Id));
    }

    /// <summary>Creates the right kind of run for a setup.</summary>
    public static Run Create(RunSetup setup) =>
        ArenaCatalog.Get(setup.Arena).IsSurf ? new SurfRun(setup) : new RiverRun(setup);
}
