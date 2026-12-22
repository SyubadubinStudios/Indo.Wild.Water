using System.Numerics;

namespace IndoWildWater.Core.Gameplay;

/// <summary>The line of an earlier run, four numbers ten times a second.</summary>
public sealed class GhostTrack
{
    public const float Interval = 0.1f;

    public string Craft { get; set; } = "";

    public float Time { get; set; }

    /// <summary>x, y, z, heading; one group per <see cref="Interval"/>.</summary>
    public List<float> Samples { get; set; } = [];

    public void Record(float time, Vector3 position, float heading)
    {
        if (time >= Samples.Count / 4 * Interval)
        {
            Samples.Add(MathF.Round(position.X, 2));
            Samples.Add(MathF.Round(position.Y, 2));
            Samples.Add(MathF.Round(position.Z, 2));
            Samples.Add(MathF.Round(heading, 3));
        }
    }

    /// <summary>Where the ghost was at a time, or null once it has finished.</summary>
    public (Vector3 Position, float Heading)? At(float time)
    {
        int count = Samples.Count / 4;
        float at = time / Interval;
        int i = (int)at;
        if (i < 0 || i + 1 >= count)
        {
            return null;
        }

        float t = at - i;
        Vector3 a = new(Samples[i * 4], Samples[(i * 4) + 1], Samples[(i * 4) + 2]);
        Vector3 b = new(Samples[(i * 4) + 4], Samples[(i * 4) + 5], Samples[(i * 4) + 6]);
        float turn = Water.Maths.Wrap(Samples[(i * 4) + 7] - Samples[(i * 4) + 3]);
        return (Vector3.Lerp(a, b, t), Samples[(i * 4) + 3] + (turn * t));
    }
}

/// <summary>
/// A run as the input that made it. The simulation is deterministic, so replaying the
/// input replays the run - rivals, driftwood, dolphins and all - from any camera.
/// </summary>
public sealed class Recording(RunSetup setup)
{
    private readonly List<PlayerInput> _inputs = new(4096);

    public RunSetup Setup { get; } = setup;

    public int Count => _inputs.Count;

    public PlayerInput this[int index] => _inputs[index];

    public void Add(in PlayerInput input) => _inputs.Add(input);
}

/// <summary>
/// A challenge as a short code: arena, mode, craft, weather, time and course seed, so
/// two people can ride exactly the same water without a server between them.
/// </summary>
public static class ChallengeCode
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Encode(RunSetup setup)
    {
        int arena = Arenas.ArenaCatalog.All.TakeWhile(a => a.Id != setup.Arena).Count();
        int craft = Craft.CraftCatalog.All.TakeWhile(c => c.Id != setup.Craft).Count();
        ulong bits = (uint)arena;
        bits |= (ulong)(uint)setup.Mode << 5;
        bits |= (ulong)(uint)craft << 9;
        bits |= (ulong)(uint)((int?)setup.Weather + 1 ?? 0) << 14;
        bits |= (ulong)(uint)((int?)setup.Time + 1 ?? 0) << 17;
        bits |= (ulong)(uint)setup.Handling << 20;
        bits |= (ulong)(uint)(setup.Seed & 0xFFFF) << 21;
        ulong check = Check(bits);
        bits |= check << 37;
        Span<char> text = stackalloc char[10];
        int length = 0;
        for (int i = 0; i < 9; i++)
        {
            if (i is 4)
            {
                text[length++] = '-';
            }

            text[length++] = Alphabet[(int)((bits >> (i * 5)) & 31)];
        }

        return new string(text[..length]);
    }

    /// <summary>Reads a code; returns null when it is mistyped.</summary>
    public static RunSetup? Decode(string? code)
    {
        if (code is null)
        {
            return null;
        }

        ulong bits = 0;
        int index = 0;
        foreach (char letter in code.ToUpperInvariant())
        {
            if (letter is '-' or ' ')
            {
                continue;
            }

            int value = Alphabet.IndexOf(letter, StringComparison.Ordinal);
            if (value < 0 || index >= 9)
            {
                return null;
            }

            bits |= (ulong)(uint)value << (index * 5);
            index++;
        }

        ulong body = bits & ((1UL << 37) - 1);
        int arena = (int)(bits & 31), mode = (int)((bits >> 5) & 15), craft = (int)((bits >> 9) & 31);
        int weather = (int)((bits >> 14) & 7), time = (int)((bits >> 17) & 7);
        if (index != 9 || (bits >> 37) != Check(body) || arena >= Arenas.ArenaCatalog.All.Count
            || craft >= Craft.CraftCatalog.All.Count || !Enum.IsDefined((Arenas.GameMode)mode) || weather > 5 || time > 4)
        {
            return null;
        }

        return new RunSetup
        {
            Arena = Arenas.ArenaCatalog.All[arena].Id,
            Mode = (Arenas.GameMode)mode,
            Craft = Craft.CraftCatalog.All[craft].Id,
            Weather = weather == 0 ? null : (Arenas.Weather)(weather - 1),
            Time = time == 0 ? null : (Arenas.TimeOfDay)(time - 1),
            Handling = (Handling)(int)((bits >> 20) & 1),
            Seed = (int)((bits >> 21) & 0xFFFF),
        };
    }

    /// <summary>The same challenge for everybody on the same day.</summary>
    public static RunSetup Daily(DateOnly day)
    {
        Random random = new(day.DayNumber);
        Arenas.ArenaDefinition[] arenas = [.. Arenas.ArenaCatalog.All.Where(a => a.Id != "tsunami")];
        Arenas.ArenaDefinition arena = arenas[random.Next(arenas.Length)];
        Arenas.GameMode[] modes = [.. arena.Modes.Where(m => m is not (Arenas.GameMode.FreeRaft or Arenas.GameMode.FreeSurf))];
        return new RunSetup
        {
            Arena = arena.Id,
            Mode = modes[random.Next(modes.Length)],
            Craft = arena.DefaultCraft,
            Weather = (Arenas.Weather)random.Next(5),
            Time = (Arenas.TimeOfDay)random.Next(4),
            Seed = 1 + (random.Next() & 0x7FFF),
            RivalSkill = 0.7f,
        };
    }

    private static ulong Check(ulong bits)
    {
        ulong h = bits * 0x9E3779B97F4A7C15UL;
        return (h >> 40) & 0xFF;
    }
}
