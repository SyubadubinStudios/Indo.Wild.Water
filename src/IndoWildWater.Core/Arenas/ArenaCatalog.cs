using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Localization;
using IndoWildWater.Core.Water;

namespace IndoWildWater.Core.Arenas;

public enum WaterLook
{
    Tropical,
    DeepBlue,
    Mountain,
    Muddy,
    Black,
    Canal,
    Lake,
    Future,
}

/// <summary>The set of props an arena is dressed with.</summary>
public enum Scenery
{
    CliffCoast,
    PalmBeach,
    WildCoast,
    Jungle,
    Village,
    City,
    FloodedCity,
    PortTown,
    Swamp,
    LakeShore,
    FutureCity,
    Fantasy,
}

public enum MusicTheme
{
    Bali,
    Mentawai,
    Sunda,
    Sumatera,
    Jakarta,
    Kalimantan,
    Papua,
    Survival,
}

public enum TimeOfDay
{
    Dawn,
    Day,
    Sunset,
    Night,
}

public enum Weather
{
    Clear,
    Cloudy,
    Rain,
    Storm,
    Fog,
}

/// <summary>What a run is about.</summary>
public enum GameMode
{
    FreeSurf,
    Championship,
    TrickBattle,
    MegaWave,
    FreeRaft,
    TimeAttack,
    RiverRace,
    FloodRush,
    Rescue,
    CleanRiver,
    GarbageSurf,
    Expedition,
    Tsunami,
}

/// <summary>A place to ride.</summary>
public sealed record ArenaDefinition
{
    public required string Id { get; init; }

    public required LocalText Name { get; init; }

    public required LocalText Region { get; init; }

    public required LocalText About { get; init; }

    /// <summary>1 calm, 5 for experts.</summary>
    public int Difficulty { get; init; } = 2;

    /// <summary>A made up place, and labelled as one.</summary>
    public bool Fictional { get; init; }

    public SurfShape? Surf { get; init; }

    public RiverShape? River { get; init; }

    public WaterLook Look { get; init; }

    public Scenery Scenery { get; init; }

    public MusicTheme Music { get; init; }

    public TimeOfDay Time { get; init; } = TimeOfDay.Day;

    public Weather Weather { get; init; } = Weather.Clear;

    public required IReadOnlyList<GameMode> Modes { get; init; }

    /// <summary>What the arena hands to somebody who has not chosen a craft for it.</summary>
    public string DefaultCraft { get; init; } = "raft";

    public int Seed { get; init; } = 1;

    /// <summary>Kinds of floating debris, by model name.</summary>
    public IReadOnlyList<string> Debris { get; init; } = [];

    /// <summary>Pieces of debris per hundred metres.</summary>
    public float DebrisDensity { get; init; }

    public bool Crocodiles { get; init; }

    /// <summary>Other people's boats: "jetski", "canoe", "bambooraft", "fishingboat".</summary>
    public IReadOnlyList<string> Traffic { get; init; } = [];

    /// <summary>Animals and boats out at a surf break.</summary>
    public IReadOnlyList<SeaKind> SeaLife { get; init; } = [];

    /// <summary>Riverside villages where people wave a boat in and mend it.</summary>
    public int Villages { get; init; }

    public bool IsSurf => Surf is not null;
}

public static class ArenaCatalog
{
    private static readonly string[] CityDebris = ["drum", "tyre", "crate", "mattress", "plank", "log"];
    private static readonly string[] FloodDebris = ["car_a", "car_b", "angkot", "bakso", "motorbike", "drum", "crate", "tyre"];
    private static readonly string[] WildDebris = ["log", "log", "plank"];

    private static readonly GameMode[] SurfModes = [GameMode.FreeSurf, GameMode.Championship, GameMode.TrickBattle];
    private static readonly GameMode[] RiverModes = [GameMode.RiverRace, GameMode.TimeAttack, GameMode.FreeRaft];

    public static IReadOnlyList<ArenaDefinition> All { get; } =
    [
        // ------------------------------------------------------------ surf
        new()
        {
            Id = "uluwatu", Name = new("Uluwatu", "Uluwatu"), Region = new("Bali", "Bali"), Difficulty = 3,
            About = new("Ombak kiri panjang di bawah tebing kapur dan pura. Bersih, cepat, dan berongga.", "A long left under limestone cliffs and a temple. Clean, fast and hollow."),
            Surf = new() { Height = 3.2f, Speed = 6.6f, Peel = 7.4f, Section = 17f, RideTime = 44f, Reef = 1.9f },
            Look = WaterLook.Tropical, Scenery = Scenery.CliffCoast, Music = MusicTheme.Bali, Modes = SurfModes, SeaLife = [SeaKind.Dolphin, SeaKind.Turtle, SeaKind.Jukung, SeaKind.Jetski], DefaultCraft = "shortboard", Seed = 11,
        },
        new()
        {
            Id = "kuta", Name = new("Kuta", "Kuta"), Region = new("Bali", "Bali"), Difficulty = 1,
            About = new("Pantai pasir yang ramah. Ombak empuk untuk berdiri pertama kali.", "A friendly sand beach. Soft waves for standing up the first time."),
            Surf = new() { Height = 1.9f, Speed = 5.0f, Peel = 5.2f, Section = 24f, RideTime = 34f, SwellHeight = 0.45f, SwellLength = 46f, Reef = 3.5f },
            Look = WaterLook.Tropical, Scenery = Scenery.PalmBeach, Music = MusicTheme.Bali, Time = TimeOfDay.Sunset, Modes = SurfModes, SeaLife = [SeaKind.Turtle, SeaKind.Jukung], DefaultCraft = "longboard", Seed = 23,
        },
        new()
        {
            Id = "mentawai", Name = new("Mentawai", "Mentawai"), Region = new("Sumatera Barat", "West Sumatra"), Difficulty = 4,
            About = new("Ombak besar biru tua di tepi hutan. Barrel panjang, karang dangkal.", "Big dark blue surf at the edge of the forest. Long barrels, shallow reef."),
            Surf = new() { Height = 4.6f, Speed = 7.9f, Peel = 8.8f, Section = 20f, RideTime = 46f, SwellHeight = 1.1f, SwellLength = 84f, Wind = 6f, Reef = 1.6f },
            Look = WaterLook.DeepBlue, Scenery = Scenery.PalmBeach, Music = MusicTheme.Mentawai, Weather = Weather.Cloudy, Modes = SurfModes, SeaLife = [SeaKind.Shark, SeaKind.Manta, SeaKind.Dolphin, SeaKind.Jetski], DefaultCraft = "gun", Seed = 37,
        },
        new()
        {
            Id = "pangandaran", Name = new("Pangandaran", "Pangandaran"), Region = new("Jawa Barat", "West Java"), Difficulty = 2,
            About = new("Teluk selatan dengan bagian ombak yang berubah-ubah dan batu karang.", "A southern bay with shifting sections and rock."),
            Surf = new() { Height = 2.5f, Speed = 5.8f, Peel = 6.4f, Section = 18f, RideTime = 38f, Variation = 0.28f, SwellHeight = 0.7f },
            Look = WaterLook.Tropical, Scenery = Scenery.WildCoast, Music = MusicTheme.Sunda, Weather = Weather.Cloudy, Modes = SurfModes, SeaLife = [SeaKind.Turtle, SeaKind.Jukung, SeaKind.Dolphin], DefaultCraft = "fish", Seed = 41,
        },
        new()
        {
            Id = "nusatenggara", Name = new("Pantai Selatan Lombok", "South Lombok"), Region = new("Nusa Tenggara", "Nusa Tenggara"), Difficulty = 5,
            About = new("Swell selatan yang belum patah semangat sejak Antartika. Untuk yang sudah siap.", "A south swell that has lost nothing since Antarctica. For those who are ready."),
            Surf = new() { Height = 5.4f, Speed = 8.8f, Peel = 9.6f, Section = 18f, RideTime = 42f, SwellHeight = 1.3f, SwellLength = 95f, Wind = 9f, Reef = 1.8f },
            Look = WaterLook.DeepBlue, Scenery = Scenery.WildCoast, Music = MusicTheme.Mentawai, Weather = Weather.Storm, Modes = SurfModes, SeaLife = [SeaKind.Shark, SeaKind.Manta, SeaKind.Jetski], DefaultCraft = "gun", Seed = 53,
        },
        new()
        {
            Id = "megawave", Name = new("Gelombang Nusantara", "Nusantara Giant"), Region = new("Dunia Fantasi", "Fantasy World"), Difficulty = 5, Fictional = true,
            About = new("Ombak raksasa di laut khayalan. Murni arcade: tidak ada hubungannya dengan tsunami.", "A giant wave on an imaginary sea. Pure arcade, and nothing to do with a tsunami."),
            Surf = new() { Height = 10.5f, Speed = 11.5f, Peel = 12.5f, Section = 34f, RideTime = 55f, SwellHeight = 1.2f, SwellLength = 110f, Reef = 9f },
            Look = WaterLook.Future, Scenery = Scenery.Fantasy, Music = MusicTheme.Mentawai, Time = TimeOfDay.Sunset, Modes = [GameMode.MegaWave, GameMode.FreeSurf], SeaLife = [SeaKind.Manta, SeaKind.Dolphin, SeaKind.Jetski], DefaultCraft = "fantasy", Seed = 67,
        },

        // ---------------------------------------------------------- rivers
        new()
        {
            Id = "citarik", Name = new("Sungai Citarik", "Citarik River"), Region = new("Jawa Barat", "West Java"), Difficulty = 2,
            About = new("Jeram klasik di antara sawah dan hutan bambu. Tempat belajar membaca arus.", "Classic rapids between rice terraces and bamboo. The place to learn to read current."),
            River = new() { Bank = BankKind.Valley, Length = 1150f, HalfWidth = 8.5f, Rapids = 6, RapidPower = 0.58f, Drops = 2, DropHeight = 1.3f, Rocks = 6f, Islands = 2 },
            Look = WaterLook.Mountain, Scenery = Scenery.Village, Music = MusicTheme.Sunda, Modes = RiverModes, Debris = WildDebris, DebrisDensity = 0.5f, Traffic = ["bambooraft"], Seed = 101,
        },
        new()
        {
            Id = "citarum", Name = new("Sungai Citarum", "Citarum River"), Region = new("Jawa Barat", "West Java"), Difficulty = 2,
            About = new("Arus cokelat yang membawa sampah dari hulu. Bersihkan, dan sungai membalas.", "Brown water carrying rubbish from upstream. Clean it, and the river pays you back."),
            River = new() { Bank = BankKind.Valley, Length = 950f, HalfWidth = 11f, Slope = 0.003f, Current = 2.1f, Rapids = 3, RapidPower = 0.32f, Drops = 0, Rocks = 3f, Islands = 2, Bend = 0.5f },
            Look = WaterLook.Muddy, Scenery = Scenery.Village, Music = MusicTheme.Sunda, Modes = [GameMode.CleanRiver, GameMode.RiverRace, GameMode.FreeRaft],
            Debris = CityDebris, DebrisDensity = 2.2f, DefaultCraft = "kayak", Traffic = ["fishingboat", "bambooraft"], Seed = 113,
        },
        new()
        {
            Id = "pekalen", Name = new("Sungai Pekalen", "Pekalen River"), Region = new("Jawa Timur", "East Java"), Difficulty = 3,
            About = new("Ngarai sempit, dinding basah, dan air terjun kecil beruntun.", "A narrow gorge with wet walls and one small fall after another."),
            River = new() { Bank = BankKind.Gorge, Length = 1100f, HalfWidth = 7f, Slope = 0.008f, Current = 2.8f, Rapids = 6, RapidPower = 0.72f, Drops = 4, DropHeight = 1.7f, Rocks = 7f, Islands = 1, Bend = 0.75f },
            Look = WaterLook.Mountain, Scenery = Scenery.Jungle, Music = MusicTheme.Sunda, Modes = RiverModes, Debris = WildDebris, DebrisDensity = 0.4f, Seed = 127,
        },
        new()
        {
            Id = "asahan", Name = new("Sungai Asahan", "Asahan River"), Region = new("Sumatera Utara", "North Sumatra"), Difficulty = 5,
            About = new("Salah satu jeram paling ganas di Asia. Jatuh tinggi, lubang dalam, tanpa ampun.", "Among the fiercest whitewater in Asia. High drops, deep holes, no mercy."),
            River = new() { Bank = BankKind.Gorge, Length = 1250f, HalfWidth = 9.5f, Slope = 0.010f, Current = 3.6f, Rapids = 7, RapidPower = 0.98f, Drops = 5, DropHeight = 2.4f, Rocks = 8f, Islands = 2, Bend = 0.6f, Depth = 3f },
            Look = WaterLook.Mountain, Scenery = Scenery.Jungle, Music = MusicTheme.Sumatera, Weather = Weather.Rain, Modes = RiverModes, Debris = WildDebris, DebrisDensity = 0.8f, Seed = 139,
        },
        new()
        {
            Id = "kapuas", Name = new("Rawa Kapuas", "Kapuas Swamp"), Region = new("Kalimantan", "Kalimantan"), Difficulty = 3,
            About = new("Air hitam setenang kaca di antara akar bakau. Di bawahnya, ada yang bergerak.", "Black water as still as glass between mangrove roots. Something moves below."),
            River = new() { Bank = BankKind.Swamp, Length = 900f, HalfWidth = 13f, Slope = 0.0004f, Current = 0.8f, Rapids = 0, Drops = 0, Rocks = 0f, Islands = 5, Bend = 0.9f, Chop = 0.015f, Depth = 1.8f, WidthVariation = 0.45f },
            Look = WaterLook.Black, Scenery = Scenery.Swamp, Music = MusicTheme.Kalimantan, Weather = Weather.Fog, Time = TimeOfDay.Dawn,
            Modes = [GameMode.Expedition, GameMode.TimeAttack, GameMode.FreeRaft], Debris = WildDebris, DebrisDensity = 1.6f, Crocodiles = true, DefaultCraft = "canoe", Traffic = ["canoe", "fishingboat"], Villages = 2, Seed = 149,
        },
        new()
        {
            Id = "mamberamo", Name = new("Sungai Mamberamo", "Mamberamo River"), Region = new("Papua", "Papua"), Difficulty = 4,
            About = new("Sungai raksasa di jantung Papua. Lebar, kuat, dan jauh dari mana-mana.", "A giant river in the heart of Papua. Wide, strong and far from anywhere."),
            River = new() { Bank = BankKind.Valley, Length = 1300f, HalfWidth = 15f, Slope = 0.005f, Current = 3.4f, Rapids = 5, RapidPower = 0.76f, Drops = 1, DropHeight = 2f, Rocks = 7f, Islands = 4, Bend = 0.45f, Depth = 3.4f },
            Look = WaterLook.Muddy, Scenery = Scenery.Jungle, Music = MusicTheme.Papua, Modes = [GameMode.Expedition, GameMode.RiverRace, GameMode.TimeAttack], Debris = WildDebris, DebrisDensity = 1f, Crocodiles = true, Traffic = ["canoe", "bambooraft"], Villages = 3, Seed = 151,
        },

        // ------------------------------------------------------------ city
        new()
        {
            Id = "ciliwung", Name = new("Kanal Ciliwung", "Ciliwung Canal"), Region = new("Jakarta (fiktif)", "Jakarta (fictional)"), Difficulty = 3, Fictional = true,
            About = new("Kanal beton di antara kampung dan gedung. Sempit, gelap, dan penuh barang hanyut.", "A concrete canal between kampung and towers. Narrow, dark and full of drifting things."),
            River = new() { Bank = BankKind.Canal, Length = 1000f, HalfWidth = 7f, Slope = 0.004f, Current = 2.9f, Rapids = 4, RapidPower = 0.45f, Drops = 3, DropHeight = 1.1f, Rocks = 0f, Islands = 0, Bend = 0.7f, WidthVariation = 0.15f },
            Look = WaterLook.Canal, Scenery = Scenery.City, Music = MusicTheme.Jakarta, Time = TimeOfDay.Sunset,
            Modes = [GameMode.GarbageSurf, GameMode.RiverRace, GameMode.CleanRiver, GameMode.TimeAttack], Debris = CityDebris, DebrisDensity = 3.4f, DefaultCraft = "kayak", Traffic = ["bambooraft"], Seed = 163,
        },
        new()
        {
            Id = "jakartaflood", Name = new("Banjir Kota", "Flooded City"), Region = new("Jakarta (fiktif)", "Jakarta (fictional)"), Difficulty = 4, Fictional = true,
            About = new("Hujan semalaman, jalanan jadi sungai. Mobil hanyut, warga menunggu di atap.", "It rained all night and the streets are rivers. Cars drift, people wait on roofs."),
            River = new() { Bank = BankKind.Street, Length = 1050f, HalfWidth = 9.5f, Slope = 0.003f, Current = 3f, Rapids = 5, RapidPower = 0.42f, Drops = 1, DropHeight = 1f, Rocks = 0f, Islands = 1, Bend = 0.65f, Depth = 1.4f },
            Look = WaterLook.Muddy, Scenery = Scenery.FloodedCity, Music = MusicTheme.Jakarta, Weather = Weather.Rain,
            Modes = [GameMode.FloodRush, GameMode.Rescue, GameMode.TimeAttack], Debris = FloodDebris, DebrisDensity = 3f, DefaultCraft = "rescueraft", Seed = 173,
        },
        new()
        {
            Id = "semarang", Name = new("Rob Kota Lama", "Old Town Tide"), Region = new("Semarang (fiktif)", "Semarang (fictional)"), Difficulty = 2, Fictional = true,
            About = new("Air laut naik ke jalan kota tua. Dangkal, licin, dan penuh tikungan.", "The sea has come up into the old town. Shallow, slick and full of corners."),
            River = new() { Bank = BankKind.Street, Length = 850f, HalfWidth = 8f, Slope = 0.001f, Current = 1.7f, Rapids = 2, RapidPower = 0.25f, Drops = 0, Rocks = 0f, Islands = 1, Bend = 0.85f, Depth = 1f },
            Look = WaterLook.Canal, Scenery = Scenery.PortTown, Music = MusicTheme.Jakarta, Time = TimeOfDay.Dawn,
            Modes = [GameMode.RiverRace, GameMode.CleanRiver, GameMode.Rescue], Debris = CityDebris, DebrisDensity = 2f, DefaultCraft = "sup", Traffic = ["fishingboat"], Seed = 181,
        },
        new()
        {
            Id = "ikn", Name = new("Kanal Nusantara", "Nusantara Canal"), Region = new("IKN (fiktif)", "IKN (fictional)"), Difficulty = 3, Fictional = true,
            About = new("Kanal kota masa depan: air jernih, cahaya neon, dan tikungan untuk balapan.", "The canals of a future city: clear water, neon light and corners made for racing."),
            River = new() { Bank = BankKind.Terrace, Length = 1200f, HalfWidth = 10f, Slope = 0.004f, Current = 3.2f, Rapids = 4, RapidPower = 0.4f, Drops = 3, DropHeight = 1.8f, Rocks = 0f, Islands = 2, Bend = 0.8f },
            Look = WaterLook.Future, Scenery = Scenery.FutureCity, Music = MusicTheme.Jakarta, Time = TimeOfDay.Night,
            Modes = [GameMode.RiverRace, GameMode.TimeAttack, GameMode.FreeRaft], DefaultCraft = "riverkayak", Traffic = ["jetski", "jetski"], Seed = 191,
        },
        new()
        {
            Id = "tsunami", Name = new("Peringatan Dini", "Early Warning"), Region = new("Kota pesisir (fiktif)", "Coastal town (fictional)"), Difficulty = 4, Fictional = true,
            About = new("Sirene berbunyi. Bantu warga dan capai tempat tinggi sebelum air datang. Ini soal selamat, bukan soal gaya.", "The siren is on. Help people and reach high ground before the water comes. This is about getting out, not about style."),
            River = new() { Bank = BankKind.Street, Length = 900f, HalfWidth = 10f, Slope = -0.0005f, Current = 1.4f, Rapids = 2, RapidPower = 0.3f, Drops = 0, Rocks = 0f, Islands = 1, Bend = 0.6f, Depth = 1.2f },
            Look = WaterLook.Muddy, Scenery = Scenery.PortTown, Music = MusicTheme.Survival, Weather = Weather.Storm,
            Modes = [GameMode.Tsunami], Debris = FloodDebris, DebrisDensity = 2.4f, DefaultCraft = "rescueraft", Seed = 197,
        },

        // ----------------------------------------------------------- lakes
        new()
        {
            Id = "toba", Name = new("Danau Toba", "Lake Toba"), Region = new("Sumatera Utara", "North Sumatra"), Difficulty = 1,
            About = new("Danau kawah seluas kota. Balapan di antara pelampung dengan angin gunung.", "A crater lake the size of a city. Race between buoys in the mountain wind."),
            River = new() { Bank = BankKind.Lake, Length = 900f, HalfWidth = 85f, Slope = 0f, Current = 0f, Rapids = 0, Drops = 0, Rocks = 0f, Islands = 0, Bend = 0.35f, Depth = 30f, WidthVariation = 0.2f },
            Look = WaterLook.Lake, Scenery = Scenery.LakeShore, Music = MusicTheme.Sumatera, Modes = [GameMode.RiverRace, GameMode.TimeAttack, GameMode.FreeRaft], DefaultCraft = "riverkayak", Traffic = ["fishingboat", "canoe", "jetski"], Seed = 211,
        },
        new()
        {
            Id = "poso", Name = new("Danau Poso", "Lake Poso"), Region = new("Sulawesi", "Sulawesi"), Difficulty = 2,
            About = new("Air hijau kebiruan dan angin sore yang mengangkat riak panjang.", "Blue green water and an afternoon wind that lifts a long chop."),
            River = new() { Bank = BankKind.Lake, Length = 1000f, HalfWidth = 75f, Slope = 0f, Current = 0f, Rapids = 0, Drops = 0, Rocks = 0f, Islands = 0, Bend = 0.45f, Depth = 30f, WidthVariation = 0.25f },
            Look = WaterLook.Lake, Scenery = Scenery.LakeShore, Music = MusicTheme.Kalimantan, Time = TimeOfDay.Sunset, Weather = Weather.Cloudy,
            Modes = [GameMode.RiverRace, GameMode.TimeAttack, GameMode.FreeRaft], DefaultCraft = "sup", Traffic = ["canoe", "jetski", "fishingboat"], Seed = 223,
        },
    ];

    public static ArenaDefinition Get(string id) =>
        All.FirstOrDefault(arena => arena.Id == id) ?? throw new KeyNotFoundException($"No arena called '{id}'.");

    /// <summary>Whether a craft makes sense on an arena: boards need waves, except the two made for moving water.</summary>
    public static bool Suits(ArenaDefinition arena, Craft.CraftSpec craft) => arena.IsSurf
        ? craft.IsBoard || craft.Id is "bodyboard" or "sup"
        : !craft.IsBoard || (craft.Id is "riversurf" or "urbanboard" && arena.Modes.Contains(GameMode.GarbageSurf));
}
