using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Water;
using ThreeNet.Effects;
using Xunit.Abstractions;

namespace IndoWildWater.Tests;

public class SurfTests(ITestOutputHelper output)
{
    public static TheoryData<string> Breaks => [.. ArenaCatalog.All.Where(a => a.IsSurf).Select(a => a.Id)];

    /// <summary>Runs one wave with a scripted surfer and returns what happened.</summary>
    private (float Ride, float Barrel, Dictionary<string, int> Tricks, SurfRun Run) Wave(
        string arena, Func<SurfRun, float, PlayerInput> surfer, Handling handling = Handling.Arcade, string? craft = null)
    {
        ArenaDefinition definition = ArenaCatalog.Get(arena);
        SurfRun run = new(new RunSetup { Arena = arena, Mode = GameMode.FreeSurf, Craft = craft ?? definition.DefaultCraft, Handling = handling });
        Dictionary<string, int> tricks = [];
        float ride = 0f, barrel = 0f, top = 0f, low = 99f, phases = 0f;
        while (run.WavesRidden == 0 && run.Clock < 120)
        {
            run.Events.Clear();
            run.Step(surfer(run, ride));
            if (run.Rider.State is RideState.Riding or RideState.Airborne)
            {
                ride += Run.FixedStep;
                phases += run.Rider.Phase * Run.FixedStep;
                top = MathF.Max(top, run.Rider.Speed);
                low = MathF.Min(low, run.Rider.Speed);
            }

            barrel += run.Rider.InBarrel ? Run.FixedStep : 0f;
            foreach (GameEvent item in run.Events.Items.Where(e => e.Kind == EventKind.Trick))
            {
                tricks[item.Text!] = tricks.GetValueOrDefault(item.Text!) + 1;
            }

            Assert.True(float.IsFinite(run.Rider.Position.Length()), "the rider left the numbers");
        }

        output.WriteLine($"{arena,-13} {handling,-10} ride={ride:0.0}s barrel={barrel:0.0}s v={low:0.0}..{top:0.0} phase~{phases / MathF.Max(ride, 0.1f):0.00} last={run.Rider.Phase:0.00} idx={run.Rider.Index:0.0} end={run.Rider.State} score={run.Score.Total} {string.Join(' ', tricks.Select(t => t.Key[6..] + "x" + t.Value))}");
        return (ride, barrel, tricks, run);
    }

    [Theory]
    [MemberData(nameof(Breaks))]
    public void TrimmingWithoutSteeringRidesTheWave(string arena)
    {
        (float ride, _, _, _) = Wave(arena, (_, _) => default);
        Assert.True(ride > 18f, $"only {ride:0.0}s");
    }

    [Theory]
    [MemberData(nameof(Breaks))]
    public void CarvingUpAndDownScoresTurns(string arena)
    {
        (float ride, _, Dictionary<string, int> tricks, _) = Wave(arena, (_, t) => new PlayerInput { Steer = MathF.Sin(t * 2.2f), Drive = 1f });
        Assert.True(ride > 6f, $"only {ride:0.0}s");
        Assert.True(tricks.Values.Sum() >= 2, "no turns were recognised");
    }

    [Theory]
    [InlineData("uluwatu")]
    [InlineData("mentawai")]
    [InlineData("megawave")]
    public void StallingGetsBarrelled(string arena)
    {
        // Slow down until the lip is over, then crouch and run for the exit.
        (_, float barrel, Dictionary<string, int> tricks, _) = Wave(arena, (run, _) =>
        {
            float phase = run.Rider.Phase;
            return new PlayerInput { Drive = phase < 0.28f && run.Rider.BarrelTime < 1.9f ? -1f : 1f, Brace = run.Rider.InBarrel, Boost = run.Rider.BarrelTime > 1.9f };
        });
        Assert.True(barrel > 0.8f, $"only {barrel:0.0}s inside");
        Assert.Contains(tricks.Keys, key => key.Contains("barrel", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Breaks))]
    public void ACommittedClimbLeavesTheLipAndCanBeLanded(string arena)
    {
        // Wait for the shoulder, go for the lip and mean it, spin once and land.
        bool climb = false;
        (_, _, Dictionary<string, int> tricks, _) = Wave(arena, craft: "shortboard", surfer: (run, _) =>
        {
            SurfRider rider = run.Rider;
            if (rider.State == RideState.Airborne)
            {
                climb = false;
                return new PlayerInput { Steer = rider.AirSpin < 5.9f ? 1f : 0f };
            }

            climb = rider.State == RideState.Riding && (climb ? rider.Phase < 0.5f : rider.Phase is < -0.1f and > -0.5f);
            return new PlayerInput { Steer = climb ? -1f : 0f, Drive = 1f, Action = climb };
        });
        Assert.Contains(tricks.Keys, key => key.StartsWith("trick.aerial", StringComparison.Ordinal));
    }

    [Fact]
    public void LettingGoOfTheStickStopsTheSpin()
    {
        SurfRun run = new(new RunSetup { Arena = "megawave", Mode = GameMode.FreeSurf, Craft = "shortboard" });
        bool climb = false;
        float settled = float.NaN;
        while (run.WavesRidden == 0 && run.Clock < 60)
        {
            SurfRider rider = run.Rider;
            climb = rider.State == RideState.Riding && (climb ? rider.Phase < 0.5f : rider.Phase is < -0.1f and > -0.5f);
            run.Step(new PlayerInput { Steer = rider.State == RideState.Airborne && rider.AirTime < 0.4f ? 1f : climb ? -1f : 0f, Drive = 1f, Action = climb });
            settled = rider.State == RideState.Airborne && rider.AirTime > 1.2f ? rider.AirSpin : settled;
        }

        Assert.Equal(MathF.PI, settled, 0.05f);
    }

    [Fact]
    public void SimulationNeedsTheTakeOffToBePressed()
    {
        SurfRun run = new(new RunSetup { Arena = "kuta", Craft = "longboard", Handling = Handling.Simulation });
        while (run.WavesRidden == 0 && run.Clock < 60)
        {
            run.Step(new PlayerInput { Drive = 1f });
            Assert.NotEqual(RideState.Riding, run.Rider.State);
        }

        Assert.Equal(1, run.WavesRidden);
    }

    [Fact]
    public void TheRiderSticksToTheSurface()
    {
        SurfRun run = new(new RunSetup { Arena = "uluwatu" });
        int seen = 0;
        while (run.Clock < 40)
        {
            run.Step(new PlayerInput { Steer = MathF.Sin((float)run.Clock) * 0.5f });
            if (run.Rider.State == RideState.Riding)
            {
                WavePoint point = run.Break.Wave.Evaluate(run.Rider.Along, run.Rider.Index);
                Assert.Equal(point.Position.Y, run.Rider.Position.Y, 1e-3f);
                seen++;
            }
        }

        Assert.True(seen > 200);
    }

    [Fact]
    public void AContestEndsAfterFourWavesWithARanking()
    {
        SurfRun run = new(new RunSetup { Arena = "uluwatu", Mode = GameMode.Championship });
        while (run.Phase is RunPhase.Countdown or RunPhase.Running && run.Clock < 600)
        {
            run.Step(new PlayerInput { Steer = MathF.Sin((float)run.Clock * 2f), Drive = 1f });
        }

        Assert.Equal(RunPhase.Finished, run.Phase);
        RunResult result = run.Result();
        output.WriteLine($"score={result.Score} place={result.Place} medal={result.Medal} waves={string.Join(',', run.WaveScores)} rivals={string.Join(' ', run.Standings.Select(s => $"{s.Name}:{s.Value:0}"))}");
        Assert.Equal(4, run.WavesRidden);
        Assert.InRange(result.Place, 1, 6);
    }
}
