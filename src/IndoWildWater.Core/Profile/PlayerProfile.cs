using System.Text.Json;
using System.Text.Json.Serialization;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Localization;

namespace IndoWildWater.Core.Profile;

public enum QualityLevel
{
    Low,
    Medium,
    High,
    Ultra,
}

public sealed record GameSettings
{
    public Language Language { get; set; } = Language.Indonesian;

    public Handling Handling { get; set; } = Handling.Arcade;

    public QualityLevel Quality { get; set; } = QualityLevel.Medium;

    /// <summary>Lowers the render scale when frames take too long.</summary>
    public bool AdaptiveResolution { get; set; } = true;

    public float MasterVolume { get; set; } = 0.9f;

    public float MusicVolume { get; set; } = 0.6f;

    public float EffectsVolume { get; set; } = 0.9f;

    public bool CameraShake { get; set; } = true;

    public bool ShowGhost { get; set; } = true;

    public bool ShowFps { get; set; }

    public bool Fullscreen { get; set; }

    /// <summary>Slows the game to 80 percent, for anybody who wants more time to react.</summary>
    public bool SlowerPace { get; set; }
}

/// <summary>The best anybody did on one arena in one mode.</summary>
public sealed record Record(int Score, float Time, Medal Medal);

/// <summary>What a finished run changed, for the results screen.</summary>
public sealed record Reward(int Experience, int LevelBefore, int LevelAfter, bool NewRecord, bool StageCleared, IReadOnlyList<string> Unlocked);

/// <summary>Everything the game remembers about a player.</summary>
public sealed class PlayerProfile
{
    public int Version { get; set; } = 1;

    public string Name { get; set; } = "Bima";

    public PlayerLook Look { get; set; } = PlayerLook.Bima;

    public GameSettings Settings { get; set; } = new();

    public int Experience { get; set; }

    public int EcoPoints { get; set; }

    public int Tokens { get; set; }

    public int Rescued { get; set; }

    public Dictionary<string, int> Skills { get; set; } = [];

    public Dictionary<string, Record> Records { get; set; } = [];

    /// <summary>Upgrade fitted to each craft.</summary>
    public Dictionary<string, string> Fitted { get; set; } = [];

    /// <summary>Craft last used on each arena.</summary>
    public Dictionary<string, string> LastCraft { get; set; } = [];

    public HashSet<string> Stages { get; set; } = [];

    public HashSet<int> Badges { get; set; } = [];

    /// <summary>The first start shows the character screen before the menu.</summary>
    public bool Welcomed { get; set; }

    [JsonIgnore]
    public int Level => LevelFor(Experience);

    /// <summary>0..1 through the current level.</summary>
    [JsonIgnore]
    public float LevelProgress
    {
        get
        {
            int from = ExperienceFor(Level), to = ExperienceFor(Level + 1);
            return (Experience - from) / (float)Math.Max(to - from, 1);
        }
    }

    /// <summary>A point per level after the first, less the ones already spent.</summary>
    [JsonIgnore]
    public int SkillPoints => Math.Max(0, Level - 1 - Skills.Values.Sum());

    public static int ExperienceFor(int level) => 220 * (level - 1) * level / 2;

    public static int LevelFor(int experience)
    {
        int level = 1;
        while (level < 60 && ExperienceFor(level + 1) <= experience)
        {
            level++;
        }

        return level;
    }

    public static string Key(string arena, GameMode mode) => $"{arena}|{mode}";

    public Record? Best(string arena, GameMode mode) => Records.GetValueOrDefault(Key(arena, mode));

    public bool Learn(string skill)
    {
        int level = Skills.GetValueOrDefault(skill);
        if (SkillPoints <= 0 || level >= Skill.MaxLevel || SkillBook.All.All(s => s.Id != skill))
        {
            return false;
        }

        Skills[skill] = level + 1;
        return true;
    }

    public bool Owns(CraftSpec craft) => craft.Level <= Level;

    public bool Owns(Swatch swatch) => swatch.Level <= Level && swatch.Eco <= EcoPoints;

    /// <summary>Books a result: experience, records, campaign, collections.</summary>
    public Reward Apply(RunResult result, string? stageId = null)
    {
        int before = Level;
        Experience += Math.Max(result.Experience, 0);
        EcoPoints += result.EcoPoints;
        Tokens += result.Tokens;
        Rescued += result.Rescued;
        foreach (int badge in result.Badges)
        {
            Badges.Add(badge);
        }

        string key = Key(result.Setup.Arena, result.Setup.Mode);
        Record? old = Records.GetValueOrDefault(key);
        bool timed = result.Setup.Mode is GameMode.TimeAttack or GameMode.RiverRace or GameMode.FloodRush;
        // A grown course is another course; only the arena's own counts.
        bool counts = result.Completed && result.Setup.Seed == 0;
        bool record = counts && (old is null || (timed ? result.Time < old.Time : result.Score > old.Score));
        if (counts)
        {
            Records[key] = old is null
                ? new Record(result.Score, result.Time, result.Medal)
                : new Record(Math.Max(old.Score, result.Score), MathF.Min(old.Time, result.Time), (Medal)Math.Max((int)old.Medal, (int)result.Medal));
        }

        bool cleared = false;
        if (Campaign.Find(stageId) is { } stage && stage.IsMetBy(result))
        {
            cleared = Stages.Add(stage.Id);
            if (cleared)
            {
                Experience += stage.Boss ? 400 : 200;
            }
        }

        int after = Level;
        List<string> unlocked = [.. CraftCatalog.All.Where(c => c.Level > before && c.Level <= after).Select(c => "craft." + c.Id)];
        return new Reward(result.Experience + (cleared ? Campaign.Find(stageId)!.Boss ? 400 : 200 : 0), before, after, record, cleared, unlocked);
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(PlayerProfile))]
[JsonSerializable(typeof(GhostTrack))]
internal sealed partial class ProfileJson : JsonSerializerContext;

/// <summary>Reads and writes the profile. A crash while saving never costs the old one.</summary>
public sealed class ProfileStore(string folder)
{
    public string Folder { get; } = folder;

    private string FilePath => Path.Combine(Folder, "profile.json");

    /// <summary>The per user folder of the platform. Tools and tests point it somewhere else first.</summary>
    public static string DefaultFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "IndoWildWater");

    public static ProfileStore Default => new(DefaultFolder);

    public PlayerProfile Load()
    {
        foreach (string path in new[] { FilePath, FilePath + ".bak" })
        {
            try
            {
                if (File.Exists(path) && JsonSerializer.Deserialize(File.ReadAllBytes(path), ProfileJson.Default.PlayerProfile) is { } profile)
                {
                    return profile;
                }
            }
            catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
            {
                // Fall through to the backup, then to a new profile.
            }
        }

        return new PlayerProfile();
    }

    public bool Save(PlayerProfile profile)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string temporary = FilePath + ".tmp";
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(profile, ProfileJson.Default.PlayerProfile));
            if (File.Exists(FilePath))
            {
                File.Copy(FilePath, FilePath + ".bak", overwrite: true);
            }

            File.Move(temporary, FilePath, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public GhostTrack? LoadGhost(string key)
    {
        string path = GhostPath(key);
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllBytes(path), ProfileJson.Default.GhostTrack) : null;
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void SaveGhost(string key, GhostTrack track)
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(Folder, "ghosts"));
            File.WriteAllBytes(GhostPath(key), JsonSerializer.SerializeToUtf8Bytes(track, ProfileJson.Default.GhostTrack));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A ghost is a nicety; the run itself is already saved.
        }
    }

    private string GhostPath(string key) => Path.Combine(Folder, "ghosts", string.Concat(key.Where(char.IsLetterOrDigit)) + ".json");
}
