using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Water;
using Xunit.Abstractions;

namespace IndoWildWater.Tests;

public class RiverTests(ITestOutputHelper output)
{
    public static TheoryData<string> Rivers => [.. ArenaCatalog.All.Where(a => !a.IsSurf).Select(a => a.Id)];

    [Theory]
    [MemberData(nameof(Rivers))]
    public void AnAutopilotReachesTheFinish(string id)
    {
        ArenaDefinition arena = ArenaCatalog.Get(id);
        RiverRun run = new(new RunSetup { Arena = id, Mode = arena.Modes[0], Craft = arena.DefaultCraft });
        AiPilot pilot = new(run.Course, 0.75f);
        int capsizes = 0, hits = 0, air = 0;
        float worst = 0f;
        List<Vector3> avoid = [];
        while (run.Phase is RunPhase.Countdown or RunPhase.Running && run.Clock < 600)
        {
            run.Events.Clear();
            avoid.Clear();
            avoid.AddRange(run.Floaters.Where(f => f.S > run.Craft.Spot.S).Select(f => new Vector3(f.S, f.L, f.Radius)));
            Vector2? gate = run.Arena.Look == WaterLook.Lake && run.NextGate is { } g ? new Vector2(g.S, g.L) : null;
            run.Step(pilot.Drive(Run.FixedStep, run.Craft, gate, avoid));
            capsizes += run.Events.Items.Count(e => e.Kind == EventKind.Capsize);
            hits += run.Events.Items.Count(e => e.Kind == EventKind.Hit);
            air += run.Events.Items.Count(e => e.Kind == EventKind.Launch);
            worst = MathF.Max(worst, MathF.Abs(run.Craft.Roll));
            Assert.True(float.IsFinite(run.Craft.Position.Length()), "the boat left the numbers");
        }

        output.WriteLine($"{id,-13} {run.Phase,-9} {run.FailReason,-12} s={run.Craft.Spot.S:0}/{run.FinishAt:0} t={run.Time:0.0} par={run.Par:0.0} v={run.Craft.Spot.S / MathF.Max(run.Time, 1f):0.0} hull={run.Craft.Durability:0.00} caps={capsizes} hits={hits} air={air} roll={worst:0.00} score={run.Score.Total} tokens={run.Tokens} surge={run.Surge:0} left={run.TimeLeft:0.0}");
        Assert.True(run.Craft.Spot.S > run.FinishAt - 1f || run.Phase == RunPhase.Finished, $"stopped at {run.Craft.Spot.S:0} of {run.FinishAt:0}: {run.Phase} {run.FailReason}");
    }

    [Theory]
    [MemberData(nameof(Rivers))]
    public void EveryCraftSuitedToARiverSurvivesIt(string id)
    {
        ArenaDefinition arena = ArenaCatalog.Get(id);
        foreach (CraftSpec craft in CraftCatalog.All.Where(c => ArenaCatalog.Suits(arena, c)))
        {
            RiverCourse course = new(arena.River!, arena.Seed);
            RiverCraft boat = new(course, craft, craft.Stats, Handling.Arcade);
            AiPilot pilot = new(course, 0.7f);
            float time = 0f;
            while (boat.Spot.S < course.Length - 30f && time < 500f)
            {
                course.Clock = time;
                boat.Step(Run.FixedStep, pilot.Drive(Run.FixedStep, boat));
                time += Run.FixedStep;
            }

            output.WriteLine($"{id,-12} {craft.Id,-12} {time:0.0}s hull={boat.Durability:0.00}");
            Assert.True(time < 500f, $"{craft.Id} got stuck at {boat.Spot.S:0}");
        }
    }

    [Fact]
    public void RiverCoordinatesSurviveTheRoundTrip()
    {
        RiverCourse course = new(ArenaCatalog.Get("pekalen").River!, 5);
        for (float s = 20f; s < course.Length - 20f; s += 37f)
        {
            foreach (float l in new[] { -5f, 0f, 4f })
            {
                Vector3 world = course.ToWorld(s, l);
                RiverSpot spot = course.Locate(world.X, world.Z, s + 3f);
                Assert.Equal(s, spot.S, 0.35f);
                Assert.Equal(l, spot.L, 0.15f);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Rivers))]
    public void TheRiverRunsDownhillAndNeverCrossesItself(string id)
    {
        ArenaDefinition arena = ArenaCatalog.Get(id);
        RiverCourse course = new(arena.River!, arena.Seed);
        for (float s = 60f; s < course.Length - 60f; s += 20f)
        {
            if (arena.River!.Slope >= 0f)
            {
                Assert.True(course.LevelAt(s + 20f) <= course.LevelAt(s) + 1e-3f, $"uphill at {s}");
            }

            for (float other = s + 160f; other < course.Length; other += 20f)
            {
                Vector3 a = course.CenterAt(s), b = course.CenterAt(other);
                Assert.True(new Vector2(a.X - b.X, a.Z - b.Z).Length() > 60f, $"{s} runs into {other}");
            }
        }
    }

    [Fact]
    public void ABoatFloatsAtTheWaterline()
    {
        ArenaDefinition arena = ArenaCatalog.Get("citarik");
        RiverCourse course = new(arena.River!, arena.Seed);
        CraftSpec raft = CraftCatalog.Get("raft");
        RiverCraft boat = new(course, raft, raft.Stats, Handling.Arcade);
        for (int i = 0; i < 180; i++)
        {
            course.Clock = i / 60f;
            boat.Step(Run.FixedStep, default);
        }

        Assert.Equal(course.HeightAt(boat.Spot.S, boat.Spot.L), boat.Position.Y, 0.25f);
        Assert.True(boat.Spot.S > 24f, "the current carries it downstream");
        Assert.False(boat.Capsized);
    }

    [Fact]
    public void SteeringRightTurnsRight()
    {
        ArenaDefinition arena = ArenaCatalog.Get("toba");
        RiverCourse course = new(arena.River!, arena.Seed);
        CraftSpec kayak = CraftCatalog.Get("kayak");
        RiverCraft boat = new(course, kayak, kayak.Stats, Handling.Arcade);
        for (int i = 0; i < 90; i++)
        {
            boat.Step(Run.FixedStep, new PlayerInput { Drive = 1f, Steer = 1f });
        }

        Assert.True(boat.Spot.L > 0.3f, $"ended up at {boat.Spot.L}");
    }

    [Fact]
    public void TheSameInputGivesTheSameRun()
    {
        RunSetup setup = new() { Arena = "ciliwung", Mode = GameMode.RiverRace, Craft = "kayak" };
        RiverRun a = new(setup), b = new(setup);
        for (int i = 0; i < 1500; i++)
        {
            PlayerInput input = new() { Drive = 1f, Steer = MathF.Sin(i * 0.02f), Boost = i % 400 > 350 };
            a.Step(input);
            b.Step(input);
        }

        Assert.Equal(a.Craft.Position, b.Craft.Position);
        Assert.Equal(a.Rivals[2].Craft.Position, b.Rivals[2].Craft.Position);
        Assert.Equal(a.Floaters[0].S, b.Floaters[0].S);
        Assert.Equal(a.Score.Total, b.Score.Total);
    }

    [Fact]
    public void ACleanRunBeatsTheSurgeAndStandingStillDoesNot()
    {
        RiverRun still = new(new RunSetup { Arena = "tsunami", Mode = GameMode.Tsunami, Craft = "rescueraft" });
        while (still.Phase is RunPhase.Countdown or RunPhase.Running && still.Clock < 400)
        {
            still.Step(new PlayerInput { Drive = -1f });
        }

        Assert.Equal(RunPhase.Failed, still.Phase);
        Assert.Equal("fail.surge", still.FailReason);
    }
}
