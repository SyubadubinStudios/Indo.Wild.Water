using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Water;
using ThreeNet.Effects;

namespace IndoWildWater.Core.Gameplay;

/// <summary>A surf session: wave after wave, and what was done on each of them.</summary>
public sealed class SurfRun : Run
{
    private static readonly string[] Names = ["Made", "Komang", "Sari", "Rangga", "Wayan", "Putri", "Dewa"];

    private readonly List<int> _waveScores = [];
    private readonly (string Name, float Skill, float Total)[] _judged;
    private readonly Random _random;
    private readonly int _waves;
    private RideState _before;
    private int _waveStart;
    private float _afterRide;
    private float _bottomTurn = float.NegativeInfinity;
    private float _climb = float.NegativeInfinity;
    private float _wasDown;
    private float _cutFrom = float.NegativeInfinity;
    private float _lip;
    private float _turnRest;

    public SurfRun(RunSetup setup)
        : base(setup)
    {
        SurfShape shape = Arena.Surf ?? throw new ArgumentException($"{Arena.Id} has no waves.", nameof(setup));
        _random = new Random(Seed + 77);
        Sea = OceanWaves.FromWind(
            new Vector2(0.12f, 1f), shape.SwellHeight, shape.SwellLength, new Vector2(0.7f, 0.6f), shape.Wind, Seed);
        Break = new SurfBreak(shape, Sea, Seed);
        Rider = new SurfRider(Break, Spec, Stats, setup.Handling, Events) { SkillEase = setup.Skills.Balance };
        Life = new SeaLife(Break, Arena.SeaLife, Seed);
        _waves = setup.Mode switch
        {
            GameMode.Championship => 4,
            GameMode.MegaWave => 3,
            _ => int.MaxValue,
        };
        if (setup.Mode == GameMode.TrickBattle)
        {
            TimeLeft = 150f;
        }

        _judged = setup.Mode is GameMode.Championship or GameMode.TrickBattle
            ? [.. Names.OrderBy(_ => _random.Next()).Take(5).Select((name, i) => (name, Math.Clamp(setup.RivalSkill + ((i - 2) * 0.09f), 0.1f, 1f), 0f))]
            : [];
        _before = Rider.State;
    }

    public OceanWaves Sea { get; }

    public SurfBreak Break { get; }

    public SurfRider Rider { get; }

    /// <summary>Sharks, dolphins, fishermen: everybody else out there.</summary>
    public SeaLife Life { get; }

    /// <summary>Waves already ridden.</summary>
    public int WavesRidden => _waveScores.Count;

    public int WavesLeft => _waves == int.MaxValue ? -1 : _waves - _waveScores.Count;

    public IReadOnlyList<int> WaveScores => _waveScores;

    /// <summary>Points of the wave being ridden.</summary>
    public int CurrentWave => Score.Total + (Score.Pending * Math.Max(Score.Multiplier - 1, 1)) - _waveStart;

    public override Vector3 PlayerPosition => Rider.Position;

    public override Quaternion PlayerOrientation => Rider.Orientation;

    public override float PlayerSpeed => Rider.Speed;

    public override float Intensity
    {
        get
        {
            float base_ = Rider.State switch
            {
                RideState.Riding => 0.45f + (Rider.InBarrel ? 0.4f : 0f),
                RideState.Airborne => 0.85f,
                RideState.Paddling => 0.35f,
                _ => 0.1f,
            };
            return Maths.Saturate(base_ + ((Score.Multiplier - 1) * 0.06f));
        }
    }

    public override float Progress => _waves == int.MaxValue
        ? TimeLeft is { } left ? 1f - (left / 150f) : 0f
        : _waveScores.Count / (float)_waves;

    /// <summary>Two best waves count in a contest, everything counts in a battle.</summary>
    public int Counted => Setup.Mode == GameMode.Championship
        ? _waveScores.OrderDescending().Take(2).Sum()
        : Score.Total;

    public override IReadOnlyList<Standing> Standings => _judged.Length == 0
        ? []
        : [.. _judged.Select(j => new Standing(j.Name, j.Total, false)).Append(new Standing("", Counted, true)).OrderByDescending(s => s.Value)];

    protected override void Advance(float dt)
    {
        Sea.Advance(dt);
        Break.Step(dt, Rider.Along);
    }

    protected override void Idle(float dt)
    {
        // Nobody catches a wave during the countdown or after the horn.
        if (Phase == RunPhase.Countdown && Break.State == WaveState.Building)
        {
            Break.Next(2.5f);
        }

        Rider.Step(dt, default);
        Life.Step(dt, (float)Clock, Rider, Score, Events);
    }

    protected override void Play(float dt, in PlayerInput input)
    {
        Rider.BoostPower = Maths.Approach(Rider.BoostPower, Boosting ? 1f : 0f, 8f, dt);
        _before = Rider.State;
        float barrelBefore = Rider.BarrelTime;
        bool barrelled = Rider.InBarrel;
        Rider.Step(dt, input);
        Judge(dt, barrelled, barrelBefore);
        Life.Step(dt, (float)Clock, Rider, Score, Events);
        Score.Step(dt, hold: Rider.InBarrel || Rider.State == RideState.Airborne);

        switch (Rider.State)
        {
            case RideState.Wipeout when _before != RideState.Wipeout:
                Score.Break();
                EndWave();
                break;
            case RideState.KickedOut when _before != RideState.KickedOut:
                Score.Bank();
                EndWave();
                break;
        }

        if (Rider.State is RideState.Wipeout or RideState.KickedOut)
        {
            _afterRide += dt;
            float patience = Maths.Lerp(3.4f, 2.4f, Setup.Skills.Recovery);
            if (_afterRide > patience)
            {
                NextWave();
            }
        }
        else if (Rider.State == RideState.Waiting && Break.State == WaveState.Peeling && Break.StateTime > 3f)
        {
            // It went by without them.
            Break.Next(3.5f);
        }

        if (TimeLeft <= 0f && Rider.State is not (RideState.Riding or RideState.Airborne))
        {
            Finish();
        }
    }

    /// <summary>Ends a free session.</summary>
    public void Leave() => Finish();

    private void EndWave()
    {
        _waveScores.Add(Score.Total - _waveStart);
        _waveStart = Score.Total;
        _afterRide = 0f;
        float par = Setup.Mode == GameMode.MegaWave ? 6500f : 3400f;
        for (int i = 0; i < _judged.Length; i++)
        {
            float skill = _judged[i].Skill;
            float wave = par * skill * (0.45f + (0.8f * _random.NextSingle()));
            _judged[i].Total = Setup.Mode == GameMode.Championship
                ? MathF.Max(_judged[i].Total, _judged[i].Total * 0.55f + wave)
                : _judged[i].Total + (wave * 0.6f);
        }
    }

    private void NextWave()
    {
        if (_waveScores.Count >= _waves)
        {
            Finish();
            return;
        }

        Break.Next(2.6f + (_random.NextSingle() * 2f));
        Rider.LineUp();
        Life.NextWave();
        _bottomTurn = _climb = _cutFrom = float.NegativeInfinity;
        _lip = 0f;
    }

    /// <summary>Reads tricks out of what the rider just did.</summary>
    private void Judge(float dt, bool barrelled, float barrelBefore)
    {
        SurfRider rider = Rider;
        _turnRest = MathF.Max(0f, _turnRest - dt);

        if (barrelled && !rider.InBarrel && rider.State == RideState.Riding)
        {
            if (barrelBefore > 0.55f)
            {
                bool perfect = barrelBefore > 1.7f && rider.Speed > 6f && rider.Imbalance < 0.6f;
                Reward(perfect ? TrickBook.PerfectBarrel : TrickBook.BarrelRide, Math.Clamp(0.45f + (barrelBefore * 0.25f), 0.45f, 1.5f), rider.Position);
            }
        }

        if (_before == RideState.Airborne && rider.State == RideState.Riding)
        {
            float quality = Maths.Lerp(0.5f, 1.2f, rider.LandingQuality);
            float spin = MathF.Abs(rider.AirSpin), flip = MathF.Abs(rider.AirFlip);
            Trick trick = flip > 5f ? TrickBook.Backflip
                : spin > 11.2f ? TrickBook.Aerial720
                : spin > 5f ? TrickBook.Aerial360
                : TrickBook.Aerial;
            Reward(trick, quality, rider.Position);
            _turnRest = 0.5f;
        }

        if (rider.State != RideState.Riding)
        {
            return;
        }

        float now = Time;
        float heading = rider.Heading;
        bool turningUp = rider.Turn < -0.9f;
        if (heading > 0.35f && rider.Index > 12.4f)
        {
            _wasDown = now;
        }

        // Down in the trough, then hard back up: everything starts with this.
        if (turningUp && heading < -0.25f && now - _wasDown < 1.1f && _turnRest <= 0f && rider.Speed > 5f)
        {
            _bottomTurn = now;
            _turnRest = 0.9f;
            _wasDown = float.NegativeInfinity;
            Reward(TrickBook.BottomTurn, Math.Clamp(rider.Speed / 8f, 0.6f, 1.4f), rider.Position);
        }

        if (heading < -0.45f)
        {
            _climb = now;
        }

        // Up the face and hacked back down at the top.
        if (rider.Turn > 1.6f && heading > 0.25f && now - _climb < 0.75f && rider.Index < 11.9f && _turnRest <= 0f)
        {
            _turnRest = 0.8f;
            _climb = float.NegativeInfinity;
            Reward(TrickBook.Snap, Math.Clamp(rider.Speed / 7.5f, 0.6f, 1.4f), rider.Position);
            Events.Add(new GameEvent(EventKind.Splash, rider.Position, 0.9f));
        }

        // From running with the wave to facing the foam, and it has to be a turn, not a drift.
        if (MathF.Cos(heading) > 0.6f)
        {
            _cutFrom = now;
        }

        if (MathF.Cos(heading) < -0.35f && now - _cutFrom < 1.5f && _turnRest <= 0f)
        {
            _turnRest = 1.2f;
            _cutFrom = float.NegativeInfinity;
            Reward(TrickBook.Cutback, Math.Clamp(rider.Speed / 7f, 0.6f, 1.4f), rider.Position);
            Events.Add(new GameEvent(EventKind.Splash, rider.Position, 0.7f));
        }

        // Along the top of a section that is about to come down.
        bool onLip = rider.Index < 9.2f && rider.Phase is > -0.55f and < 0.2f && MathF.Cos(heading) > 0.5f;
        if (onLip)
        {
            _lip += dt;
        }
        else
        {
            if (_lip > 0.45f)
            {
                Reward(TrickBook.Floater, Math.Clamp(0.5f + (_lip * 0.5f), 0.5f, 1.4f), rider.Position);
            }

            _lip = 0f;
        }
    }

    public override RunResult Result()
    {
        IReadOnlyList<Standing> standings = Standings;
        int place = 0;
        for (int i = 0; i < standings.Count; i++)
        {
            if (standings[i].IsPlayer)
            {
                place = i + 1;
            }
        }

        int counted = Counted;
        int gold = Setup.Mode switch { GameMode.Championship => 9000, GameMode.MegaWave => 24000, GameMode.TrickBattle => 18000, _ => 15000 };
        Medal medal = place > 0
            ? place switch { 1 => Medal.Gold, 2 => Medal.Silver, 3 => Medal.Bronze, _ => Medal.None }
            : counted >= gold ? Medal.Gold : counted >= gold * 0.5f ? Medal.Silver : counted >= gold * 0.2f ? Medal.Bronze : Medal.None;
        return new RunResult
        {
            Setup = Setup,
            Completed = Phase == RunPhase.Finished,
            Medal = medal,
            Score = counted,
            BestCombo = Score.BestCombo,
            Tricks = Score.Tricks,
            Time = Time,
            Place = place,
            Experience = (counted / 40) + ((int)medal * 90) + (_waveScores.Count * 15),
            Reason = FailReason,
        };
    }
}
