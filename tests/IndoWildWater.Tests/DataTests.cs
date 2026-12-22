using System.Text.RegularExpressions;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Localization;
using IndoWildWater.Core.Profile;

namespace IndoWildWater.Tests;

public class DataTests
{
    [Fact]
    public void UpgradesTradeAndNeverOnlyGive()
    {
        foreach (Upgrade upgrade in CraftCatalog.Upgrades)
        {
            Assert.Equal(0f, upgrade.Change.Total, 1e-4f);
        }
    }

    [Fact]
    public void NobodyIsStrongerForTheirLooks()
    {
        // The simulation cannot see the player's look at all: nothing in a setup carries it.
        Assert.DoesNotContain(typeof(RunSetup).GetProperties(), p => p.PropertyType == typeof(PlayerLook) || p.PropertyType == typeof(bool));
        Assert.Equal(PlayerLook.Bima with { }, PlayerLook.Bima);
        Assert.True(PlayerLook.Nadia.Female);
    }

    [Fact]
    public void EveryArenaIsCompleteAndItsDefaultCraftFits()
    {
        Assert.Equal(ArenaCatalog.All.Count, ArenaCatalog.All.Select(a => a.Id).Distinct().Count());
        foreach (ArenaDefinition arena in ArenaCatalog.All)
        {
            Assert.True(arena.Surf is null != arena.River is null, arena.Id);
            Assert.True(ArenaCatalog.Suits(arena, CraftCatalog.Get(arena.DefaultCraft)), arena.Id);
            Assert.NotEmpty(arena.Modes);
            Assert.NotEqual(arena.About.Id, arena.About.En);
        }
    }

    [Fact]
    public void ATsunamiIsNeverSurfed()
    {
        ArenaDefinition tsunami = ArenaCatalog.Get("tsunami");
        Assert.False(tsunami.IsSurf);
        Assert.Equal([GameMode.Tsunami], tsunami.Modes);
        Assert.All(ArenaCatalog.All.Where(a => a.IsSurf), a => Assert.DoesNotContain(GameMode.Tsunami, a.Modes));
        Assert.All(ArenaCatalog.All.Where(a => a.Region.Id.Contains("fiktif", StringComparison.Ordinal)), a => Assert.True(a.Fictional, a.Id));
        Assert.True(ArenaCatalog.Get("megawave").Fictional);
    }

    [Fact]
    public void EveryNameTheGameCanAskForHasText()
    {
        foreach (GameMode mode in Enum.GetValues<GameMode>())
        {
            Assert.True(Strings.Has("mode." + mode), mode.ToString());
            Assert.True(Strings.Has($"mode.{mode}.about"), mode.ToString());
        }

        Assert.All(Enum.GetValues<Weather>(), w => Assert.True(Strings.Has("weather." + w)));
        Assert.All(Enum.GetValues<TimeOfDay>(), t => Assert.True(Strings.Has("time." + t)));
        Assert.All(CraftCatalog.All, c => Assert.True(Strings.Has("craft." + c.Id), c.Id));
        Assert.All(CraftCatalog.Upgrades, u => Assert.True(Strings.Has("upgrade." + u.Id), u.Id));
        Assert.All(TrickBook.All, t => Assert.True(Strings.Has("trick." + t.Id), t.Id));
        Assert.All(LookOptions.HairStyles, h => Assert.True(Strings.Has("hair." + h), h));
    }

    [Fact]
    public void EveryKeyUsedInTheCodeExists()
    {
        string root = FindRoot();
        Regex literal = new("\"((?:menu|arena|run|result|fail|event|photo|replay|settings|look|garage|skills|story|challenge|credits|control|handling|quality|medal|tree|stat)\\.[a-zA-Z0-9.]+)\"");
        List<string> missing = [];
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".axaml", StringComparison.Ordinal)) && !f.Contains("obj", StringComparison.Ordinal) && !f.EndsWith("Strings.cs", StringComparison.Ordinal)))
        {
            foreach (Match match in literal.Matches(File.ReadAllText(file)))
            {
                string key = match.Groups[1].Value;
                if (!key.EndsWith('.') && !Strings.Has(key))
                {
                    missing.Add($"{Path.GetFileName(file)}: {key}");
                }
            }
        }

        Assert.Empty(missing);
    }

    [Fact]
    public void TheCreditLineIsTheOneTheBriefAsksFor() =>
        Assert.Equal("Dibuat oleh Ariana Mischa Fadhila dan Raihanna Feyza Jasmine dari Syubadubin Studios", Strings.Credit);

    [Fact]
    public void TheCampaignCanBePlayedInOrder()
    {
        HashSet<string> done = [];
        Assert.Equal(6, Campaign.Chapters.Count);
        foreach (Stage stage in Campaign.Chapters.SelectMany(c => c.Stages))
        {
            ArenaDefinition arena = ArenaCatalog.Get(stage.Arena);
            Assert.Contains(stage.Mode, arena.Modes);
            Assert.True(ArenaCatalog.Suits(arena, CraftCatalog.Get(stage.Craft)), stage.Id);
            Assert.True(Campaign.IsOpen(stage.Id, done), stage.Id);
            done.Add(stage.Id);
        }

        Assert.False(Campaign.IsOpen("jabar1", new HashSet<string>()));
    }

    [Fact]
    public void AChallengeCodeCarriesTheWholeChallenge()
    {
        RunSetup setup = new()
        {
            Arena = "poso", Mode = GameMode.RiverRace, Craft = "canoe", Weather = Weather.Storm, Time = TimeOfDay.Night, Seed = 54321, Handling = Handling.Simulation,
        };
        string code = ChallengeCode.Encode(setup);
        RunSetup? back = ChallengeCode.Decode(code.ToLowerInvariant());
        Assert.Equal(setup with { RivalSkill = back!.RivalSkill }, back);

        int caught = 0;
        for (int i = 0; i < code.Length; i++)
        {
            if (code[i] != '-')
            {
                char[] wrong = code.ToCharArray();
                wrong[i] = wrong[i] == 'A' ? 'B' : 'A';
                caught += ChallengeCode.Decode(new string(wrong)) is null ? 1 : 0;
            }
        }

        Assert.True(caught >= 8, "a mistyped letter should be noticed");
        Assert.Null(ChallengeCode.Decode("halo"));
        Assert.Null(ChallengeCode.Decode(null));
    }

    [Fact]
    public void TheDailyChallengeIsTheSameAllDayAndPlayable()
    {
        for (int i = 0; i < 60; i++)
        {
            DateOnly day = new DateOnly(2026, 12, 1).AddDays(i);
            RunSetup setup = ChallengeCode.Daily(day);
            Assert.Equal(setup, ChallengeCode.Daily(day));
            Assert.Contains(setup.Mode, ArenaCatalog.Get(setup.Arena).Modes);
        }
    }

    [Fact]
    public void TheProfileSurvivesSavingAndABrokenFile()
    {
        string folder = Path.Combine(Path.GetTempPath(), "iww-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            ProfileStore store = new(folder);
            PlayerProfile profile = new() { Name = "Nadia", Look = PlayerLook.Nadia, Experience = 900 };
            profile.Settings.Language = Language.English;
            Assert.True(profile.Learn("balance"));
            RunResult result = new() { Setup = new RunSetup { Arena = "kuta", Mode = GameMode.FreeSurf }, Completed = true, Score = 800, Medal = Medal.Bronze, Experience = 100, Badges = [3] };
            Reward reward = profile.Apply(result, "bali1");
            Assert.True(reward.StageCleared);
            Assert.True(reward.NewRecord);
            Assert.True(store.Save(profile));
            Assert.True(store.Save(profile));

            PlayerProfile back = store.Load();
            Assert.Equal("Nadia", back.Name);
            Assert.Equal(PlayerLook.Nadia, back.Look);
            Assert.Equal(Language.English, back.Settings.Language);
            Assert.Equal(800, back.Best("kuta", GameMode.FreeSurf)!.Score);
            Assert.Contains("bali1", back.Stages);
            Assert.Contains(3, back.Badges);
            Assert.Equal(1, back.Skills["balance"]);

            File.WriteAllText(Path.Combine(folder, "profile.json"), "{ broken");
            Assert.Equal("Nadia", store.Load().Name);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void ScoringRewardsVarietyAndPunishesFalling()
    {
        ScoreBoard board = new();
        board.Add(TrickBook.BottomTurn);
        board.Add(TrickBook.Snap);
        board.Add(TrickBook.Cutback);
        Assert.Equal(4, board.Multiplier);
        Assert.Equal(750 * 3, board.Bank());

        board.Add(TrickBook.Snap);
        board.Add(TrickBook.Snap);
        Assert.Equal(600, board.Pending);
        Assert.Equal(2, board.Multiplier);
        board.Break();
        Assert.Equal((750 * 3) + 300, board.Total);
    }

    internal static string FindRoot()
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "IndoWildWater.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("The solution was not found above the test folder.");
    }
}
