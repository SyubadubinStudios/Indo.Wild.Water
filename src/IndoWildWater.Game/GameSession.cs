using System.Numerics;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Game.Stages;
using ThreeNet;

namespace IndoWildWater.Game;

/// <summary>
/// One run on screen: the simulation, its picture, and the recording that can play it again.
/// The simulation moves in steps of a sixtieth of a second whatever the display does, which is
/// what makes a recording of the controls enough to repeat a run exactly.
/// </summary>
public sealed class GameSession : IDisposable
{
    private readonly List<GameEvent> _events = [];
    private readonly GhostTrack _track = new();
    private double _owed;
    private int _cursor;
    private bool _pressed;

    private GameSession(Run run, Stage stage, Recording recording, bool replay)
    {
        Run = run;
        Stage = stage;
        Recording = recording;
        IsReplay = replay;
        _track = new GhostTrack { Craft = run.Setup.Craft };
    }

    public Run Run { get; }

    public Stage Stage { get; }

    public Recording Recording { get; }

    public bool IsReplay { get; }

    public bool Paused { get; set; }

    /// <summary>Game seconds per real second. Slow motion for replays, an easier pace for those who ask for it.</summary>
    public float Pace { get; set; } = 1f;

    /// <summary>Where this run went, to race against later.</summary>
    public GhostTrack Track => _track;

    /// <summary>What happened during the last <see cref="Update"/>.</summary>
    public IReadOnlyList<GameEvent> Events => _events;

    public bool ReplayEnded => IsReplay && _cursor >= Recording.Count;

    /// <summary>Builds the run and its scene. Takes a moment, and may be called on a worker thread.</summary>
    public static GameSession Start(RunSetup setup, StageOptions options)
    {
        Run run = Run.Create(setup);
        return new GameSession(run, Stage.Create(run, options), new Recording(setup), false);
    }

    /// <summary>Plays a recording again, on a fresh scene.</summary>
    public static GameSession Replay(Recording recording, StageOptions options)
    {
        Run run = Run.Create(recording.Setup);
        Stage stage = Stage.Create(run, options with { Ghost = null });
        stage.Mode = CameraMode.Cinematic;
        return new GameSession(run, stage, recording, true);
    }

    /// <summary>Advances by one frame.</summary>
    public void Update(float dt, PlayerInput input, float aspect)
    {
        _events.Clear();
        dt = Math.Clamp(dt, 0f, 0.1f);
        // A press between two steps must not be lost, nor counted twice.
        _pressed |= input.ActionPressed;
        float simulated = 0f;
        if (!Paused)
        {
            // A display close to the simulation's own rate runs in step with it: no beat, no judder.
            double add = MathF.Abs(dt - Run.FixedStep) < 0.0024f && Pace == 1f ? Run.FixedStep : dt * Pace;
            _owed += add;
            int steps = 0;
            while (_owed >= Run.FixedStep - 1e-6 && steps < 5)
            {
                _owed -= Run.FixedStep;
                steps++;
                Step(input);
                simulated += Run.FixedStep;
            }

            if (steps == 5)
            {
                // Too slow to keep up: let the game run slower instead of falling further behind.
                _owed = 0;
            }
        }

        Stage.Update(dt, simulated, _events, aspect);
    }

    /// <summary>Runs the simulation ahead without drawing, for pictures and tests.</summary>
    public void Skip(float seconds, Func<Run, PlayerInput> pilot)
    {
        for (float t = 0f; t < seconds; t += Run.FixedStep)
        {
            Step(pilot(Run));
        }

        _events.Clear();
        Stage.Rig.Reset();
    }

    private void Step(PlayerInput input)
    {
        if (IsReplay)
        {
            if (_cursor >= Recording.Count)
            {
                return;
            }

            input = Recording[_cursor++];
        }
        else
        {
            input.ActionPressed = _pressed;
            _pressed = false;
            Recording.Add(input);
        }

        Run.Events.Clear();
        Run.Step(input);
        _events.AddRange(Run.Events.Items);
        if (Run.Phase == RunPhase.Running && !IsReplay)
        {
            Vector3 nose = Vector3.Transform(Vector3.UnitZ, Run.PlayerOrientation);
            _track.Record(Run.Time, Run.PlayerPosition, MathF.Atan2(nose.X, nose.Z));
        }
    }

    public void Dispose() => Stage.Dispose();
}
