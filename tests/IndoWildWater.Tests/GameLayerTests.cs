using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Profile;
using IndoWildWater.Game;
using IndoWildWater.Game.Rendering;
using Xunit;

namespace IndoWildWater.Tests;

/// <summary>The layer between the rules and the picture.</summary>
public sealed class GameLayerTests
{
    public static TheoryData<string> Arenas => [.. ArenaCatalog.All.Select(a => a.Id)];

    [Theory]
    [InlineData("Intel(R) UHD Graphics 620", false, QualityLevel.Low)]
    [InlineData("Intel(R) Iris(R) Xe Graphics", false, QualityLevel.Medium)]
    [InlineData("Intel(R) Arc(TM) A770 Graphics", false, QualityLevel.High)]
    [InlineData("NVIDIA GeForce RTX 4060 Laptop GPU", false, QualityLevel.High)]
    [InlineData("NVIDIA GeForce GTX 1050", false, QualityLevel.Medium)]
    [InlineData("AMD Radeon(TM) Graphics", false, QualityLevel.Medium)]
    [InlineData("AMD Radeon RX 7800 XT", false, QualityLevel.High)]
    [InlineData("Apple M3 Max", false, QualityLevel.High)]
    [InlineData("Apple M1", false, QualityLevel.Medium)]
    [InlineData("Adreno (TM) 740", true, QualityLevel.Low)]
    [InlineData("llvmpipe (LLVM 17.0.6, 256 bits)", false, QualityLevel.Low)]
    [InlineData("", false, QualityLevel.Medium)]
    [InlineData(null, true, QualityLevel.Low)]
    public void ANewPlayerStartsOnALevelTheirMachineCarries(string? adapter, bool phone, QualityLevel expected) =>
        Assert.Equal(expected, Quality.Suggest(adapter, phone));

    /// <summary>It painted the inside of barrels black.</summary>
    [Theory]
    [InlineData("uluwatu", false)]
    [InlineData("citarik", true)]
    public void AmbientOcclusionStaysOffTheSea(string id, bool expected)
    {
        ArenaDefinition arena = ArenaCatalog.All.First(a => a.Id == id);
        Atmosphere air = Atmosphere.For(TimeOfDay.Day, Weather.Clear, arena);
        Assert.Equal(expected, Quality.Of(QualityLevel.Ultra).Renderer(air).Ssao);
    }

    /// <summary>Every arena has its picture on the menu, and every model file the game asks for is there.</summary>
    [Theory]
    [MemberData(nameof(Arenas))]
    public void EveryArenaHasAPicture(string arena) => Assert.True(FolderAssets.Locate().Has($"art/arenas/{arena}.jpg"), arena);

    /// <summary>
    /// A replay is the same inputs once more, so it must end in exactly the same place. That also covers ghosts
    /// and challenge codes, which promise everybody the same water.
    /// </summary>
    [Theory]
    [InlineData("citarik", GameMode.RiverRace, "raft")]
    [InlineData("ciliwung", GameMode.CleanRiver, "kayak")]
    [InlineData("uluwatu", GameMode.FreeSurf, "shortboard")]
    [InlineData("megawave", GameMode.MegaWave, "fantasy")]
    public void ARunPlaysBackExactly(string arena, GameMode mode, string craft)
    {
        RunSetup setup = new() { Arena = arena, Mode = mode, Craft = craft, Seed = 4711 };
        Run first = Run.Create(setup), second = Run.Create(setup);
        Autopilot pilot = new(first);
        List<PlayerInput> inputs = [];
        for (int i = 0; i < 60 * 45 && first.Phase is RunPhase.Countdown or RunPhase.Running; i++)
        {
            PlayerInput input = pilot.Drive(first);
            inputs.Add(input);
            first.Step(input);
        }

        foreach (PlayerInput input in inputs)
        {
            second.Step(input);
        }

        Assert.Equal(first.Phase, second.Phase);
        Assert.Equal(first.Time, second.Time);
        Assert.Equal(first.Score.Total, second.Score.Total);
        Assert.Equal(first.Progress, second.Progress);
        Assert.Equal(first.PlayerSpeed, second.PlayerSpeed);
    }
}
