using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Localization;

namespace IndoWildWater.Core.Profile;

public enum SkillTree
{
    Surfing,
    Rafting,
    Survival,
    Exploration,
}

/// <summary>A skill with three steps.</summary>
public sealed record Skill(string Id, SkillTree Tree, LocalText Name, LocalText About)
{
    public const int MaxLevel = 3;
}

public static class SkillBook
{
    public static IReadOnlyList<Skill> All { get; } =
    [
        new("balance", SkillTree.Surfing, new("Keseimbangan", "Balance"), new("Goyangan mereda sedikit lebih cepat.", "Wobbles settle a little sooner.")),
        new("reading", SkillTree.Surfing, new("Membaca Ombak", "Wave Reading"), new("Petunjuk ombak datang lebih awal.", "The next wave is announced earlier.")),
        new("aerial", SkillTree.Surfing, new("Kendali Udara", "Aerial Control"), new("Lebih mudah menyelesaikan putaran.", "Easier to finish a rotation.")),
        new("barrel", SkillTree.Surfing, new("Penguasa Barrel", "Barrel Mastery"), new("Adrenalin bertambah saat di dalam barrel.", "Adrenaline builds inside the barrel.")),

        new("paddle", SkillTree.Rafting, new("Efisiensi Dayung", "Paddle Efficiency"), new("Tenaga dayung lebih awet.", "Arms last longer.")),
        new("rapids", SkillTree.Rafting, new("Navigasi Jeram", "Rapid Navigation"), new("Garis aman terlihat di jeram.", "The safe line shows in rapids.")),
        new("team", SkillTree.Rafting, new("Koordinasi Tim", "Team Coordination"), new("Awak lebih jarang terlempar.", "The crew is thrown out less often.")),
        new("rescue", SkillTree.Rafting, new("Penyelamatan", "Rescue Skills"), new("Tali penyelamat menjangkau lebih jauh.", "The rescue rope reaches further.")),

        new("stamina", SkillTree.Survival, new("Stamina", "Stamina"), new("Napas pulih lebih cepat.", "Breath comes back faster.")),
        new("awareness", SkillTree.Survival, new("Kewaspadaan", "Awareness"), new("Bahaya diumumkan lebih awal.", "Danger is called out earlier.")),
        new("recovery", SkillTree.Survival, new("Pemulihan", "Recovery"), new("Bangkit lebih cepat setelah jatuh.", "Back up sooner after a fall.")),

        new("discovery", SkillTree.Exploration, new("Penemu Jalur", "Route Discovery"), new("Lencana tersembunyi berkilau dari jauh.", "Hidden badges glint from further off.")),
        new("gear", SkillTree.Exploration, new("Perawatan Alat", "Equipment Handling"), new("Gerbang memperbaiki perahu lebih banyak.", "Gates mend the boat a little more.")),
        new("wildlife", SkillTree.Exploration, new("Pengamat Satwa", "Wildlife Observation"), new("Memotret satwa dari jarak lebih jauh.", "Photograph animals from further away.")),
    ];

    /// <summary>The numbers the simulation gets. Three full steps give a third of what a good player has.</summary>
    public static SkillEffects Effects(IReadOnlyDictionary<string, int> levels)
    {
        return new SkillEffects(Of("balance"), (Of("paddle") + Of("stamina")) * 0.5f, Of("awareness"), Of("rescue"), Of("recovery"));

        float Of(string id) => levels.TryGetValue(id, out int level) ? Math.Clamp(level, 0, Skill.MaxLevel) / (float)Skill.MaxLevel : 0f;
    }
}

/// <summary>What a stage of the campaign asks for.</summary>
public enum GoalKind
{
    Finish,
    Score,
    Medal,
    Rescue,
    Trash,
    Photos,
}

public sealed record Stage(string Id, string Arena, GameMode Mode, string Craft, GoalKind Goal, int Amount, LocalText Name, LocalText Brief, float RivalSkill = 0.5f, bool Boss = false)
{
    public bool IsMetBy(RunResult result) => result.Completed && Goal switch
    {
        GoalKind.Score => result.Score >= Amount,
        GoalKind.Medal => (int)result.Medal >= Amount,
        GoalKind.Rescue => result.Rescued >= Amount,
        GoalKind.Trash => result.Trash >= Amount,
        GoalKind.Photos => result.Photos >= Amount,
        _ => true,
    };
}

public sealed record Chapter(string Id, LocalText Name, LocalText Place, LocalText Story, IReadOnlyList<Stage> Stages);

/// <summary>Nusantara Water Legend, in six chapters.</summary>
public static class Campaign
{
    public static IReadOnlyList<Chapter> Chapters { get; } =
    [
        new("bali", new("Ombak Pertama", "The First Wave"), new("Bali", "Bali"),
            new("Papan pinjaman, pagi buta, dan Pak Wayan yang bilang: jangan lawan ombaknya, dengarkan dulu.",
                "A borrowed board, first light, and Pak Wayan saying: don't fight the wave, listen to it first."),
        [
            new("bali1", "kuta", GameMode.FreeSurf, "softboard", GoalKind.Score, 600, new("Berdiri", "Stand Up"), new("Kumpulkan 600 poin dalam satu sesi.", "Score 600 in one session.")),
            new("bali2", "kuta", GameMode.TrickBattle, "longboard", GoalKind.Score, 3000, new("Bahasa Ombak", "The Wave's Language"), new("Kumpulkan 3.000 poin sebelum waktu habis.", "Score 3,000 before time runs out."), 0.3f),
            new("bali3", "uluwatu", GameMode.Championship, "shortboard", GoalKind.Medal, 1, new("Uluwatu Barrel Master", "Uluwatu Barrel Master"), new("Naik podium di Uluwatu.", "Reach the podium at Uluwatu."), 0.5f, true),
        ]),
        new("jabar", new("Ksatria Sungai", "River Warriors"), new("Jawa Barat", "West Java"),
            new("Asep punya perahu, tiga dayung, dan keyakinan bahwa sungai hanya berbahaya bagi yang sombong.",
                "Asep has a raft, three paddles and the belief that a river is only dangerous to the proud."),
        [
            new("jabar1", "citarik", GameMode.FreeRaft, "raft", GoalKind.Finish, 0, new("Satu Irama", "One Rhythm"), new("Bawa awakmu sampai garis akhir.", "Bring your crew to the finish.")),
            new("jabar2", "citarum", GameMode.CleanRiver, "kayak", GoalKind.Trash, 30, new("Utang Pada Sungai", "A Debt to the River"), new("Angkat 30 sampah dari Citarum.", "Pull 30 pieces of rubbish from the Citarum.")),
            new("jabar3", "citarik", GameMode.RiverRace, "raft", GoalKind.Medal, 2, new("Raja Jeram Citarik", "Citarik Rapid King"), new("Finis di dua besar.", "Finish in the top two."), 0.55f, true),
        ]),
        new("jakarta", new("Kekacauan Kota", "Urban Chaos"), new("Jakarta (fiktif)", "Jakarta (fictional)"),
            new("Hujan tiga hari. Kota yang tidak pernah tidur kini tidak bisa berhenti mengalir.",
                "Three days of rain. The city that never sleeps now cannot stop flowing."),
        [
            new("jakarta1", "ciliwung", GameMode.GarbageSurf, "urbanboard", GoalKind.Score, 4000, new("Selancar Kali", "Canal Surfing"), new("Kumpulkan 4.000 poin di antara barang hanyut.", "Score 4,000 among the drifting things.")),
            new("jakarta2", "jakartaflood", GameMode.Rescue, "rescueraft", GoalKind.Rescue, 5, new("Orang di Atap", "People on Roofs"), new("Selamatkan 5 warga.", "Rescue 5 people.")),
            new("jakarta3", "ciliwung", GameMode.RiverRace, "kayak", GoalKind.Medal, 2, new("Jakarta Canal Rush", "Jakarta Canal Rush"), new("Finis di dua besar.", "Finish in the top two."), 0.65f, true),
        ]),
        new("kalimantan", new("Borneo Liar", "Wild Borneo"), new("Kalimantan", "Kalimantan"),
            new("Tetua kampung menggambar peta di lumpur. Di ujungnya ia menggambar mata.",
                "The village elder draws a map in the mud. At the end of it, a pair of eyes."),
        [
            new("borneo1", "kapuas", GameMode.Expedition, "canoe", GoalKind.Photos, 3, new("Tamu Rimba", "Guest of the Forest"), new("Potret 3 satwa liar.", "Photograph 3 wild animals.")),
            new("borneo2", "kapuas", GameMode.TimeAttack, "canoe", GoalKind.Finish, 0, new("Malam di Kapuas", "Night on the Kapuas"), new("Capai garis akhir sebelum waktu habis.", "Reach the finish before time runs out.")),
            new("borneo3", "mamberamo", GameMode.RiverRace, "raft", GoalKind.Medal, 2, new("Jeram Rimba", "Forest Rapids"), new("Finis di dua besar.", "Finish in the top two."), 0.7f, true),
        ]),
        new("mentawai", new("Pemburu Ombak Besar", "Big Wave Hunter"), new("Mentawai", "Mentawai"),
            new("Nelayan bilang swell ini datang sekali dalam sepuluh tahun. Mereka semua sudah di darat.",
                "The fishermen say this swell comes once in ten years. They are all ashore already."),
        [
            new("mentawai1", "mentawai", GameMode.FreeSurf, "gun", GoalKind.Score, 6000, new("Garis di Cakrawala", "Lines on the Horizon"), new("Kumpulkan 6.000 poin.", "Score 6,000.")),
            new("mentawai2", "nusatenggara", GameMode.TrickBattle, "gun", GoalKind.Score, 9000, new("Selancar Badai", "Storm Surfing"), new("Kumpulkan 9.000 poin di tengah badai.", "Score 9,000 in a storm."), 0.6f),
            new("mentawai3", "mentawai", GameMode.Championship, "gun", GoalKind.Medal, 2, new("The Giant Barrel", "The Giant Barrel"), new("Rebut perak atau emas.", "Take silver or gold."), 0.75f, true),
        ]),
        new("final", new("Amarah Air", "Water Fury"), new("Arena fiktif", "Fictional arenas"),
            new("Semua yang diajarkan air, ditagih dalam satu malam.", "Everything the water taught, asked for in one night."),
        [
            new("final1", "tsunami", GameMode.Tsunami, "rescueraft", GoalKind.Rescue, 3, new("Dengarkan Sirene", "Listen to the Siren"), new("Selamatkan 3 warga dan capai tempat tinggi.", "Bring 3 people to high ground.")),
            new("final2", "asahan", GameMode.RiverRace, "raft", GoalKind.Medal, 1, new("Dasar Asahan", "The Bottom of Asahan"), new("Naik podium di Asahan.", "Reach the podium on the Asahan."), 0.75f),
            new("final3", "megawave", GameMode.MegaWave, "fantasy", GoalKind.Score, 15000, new("Legenda Air Nusantara", "Nusantara Water Legend"), new("Kumpulkan 15.000 poin di gelombang raksasa khayalan.", "Score 15,000 on the imaginary giant."), 0.8f, true),
        ]),
    ];

    public static Stage? Find(string? id) => Chapters.SelectMany(chapter => chapter.Stages).FirstOrDefault(stage => stage.Id == id);

    /// <summary>A stage opens when the one before it is done. The first of every chapter waits for the last chapter's boss.</summary>
    public static bool IsOpen(string id, IReadOnlySet<string> done)
    {
        string? before = null;
        foreach (Stage stage in Chapters.SelectMany(chapter => chapter.Stages))
        {
            if (stage.Id == id)
            {
                return before is null || done.Contains(before);
            }

            before = stage.Id;
        }

        return false;
    }
}
