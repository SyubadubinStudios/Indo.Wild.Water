using IndoWildWater.Core.Arenas;

namespace IndoWildWater.Game.Audio;

/// <summary>Three takes of one tune, all the same length, mixed live as the run heats up.</summary>
public sealed record MusicStems(float[] Bed, float[] Rhythm, float[] Lead)
{
    public const int SampleRate = Tape.Rate;

    public const int Channels = 2;
}

/// <summary>
/// The music, region by region. Every tune is written down here as notes and strokes and played by
/// the instruments in <see cref="Synth"/>: sixteen bars, A A' B A.
/// </summary>
/// <remarks>
/// Melody: 1-7 are degrees of the scale, a-g the octave above, A-G the one below, '-' holds, '.' rests.
/// Drums: D low, T middle, t high, k rim, x shaker, X loud shaker, '.' rests. One character is a sixteenth.
/// </remarks>
public static class Music
{
    private sealed record Tune
    {
        public required float Tempo { get; init; }

        public required float Root { get; init; }

        /// <summary>The scale in cents. None of these are the tempered scale of a piano.</summary>
        public required float[] Scale { get; init; }

        public required string A { get; init; }

        public required string B { get; init; }

        /// <summary>One degree per bar, four bars.</summary>
        public required string Ground { get; init; }

        public required string DrumsA { get; init; }

        public required string DrumsB { get; init; }

        public required Action<Studio> Play { get; init; }
    }

    private sealed class Studio(Tune tune, int seed)
    {
        public const int Bars = 16;
        private readonly double _step = 60.0 / tune.Tempo / 4.0;

        public Tune Tune { get; } = tune;

        public Tape Bed { get; } = new((int)(60.0 / tune.Tempo * 4.0 * Bars * Tape.Rate), 2);

        public Tape Rhythm { get; } = new((int)(60.0 / tune.Tempo * 4.0 * Bars * Tape.Rate), 2);

        public Tape Lead { get; } = new((int)(60.0 / tune.Tempo * 4.0 * Bars * Tape.Rate), 2);

        public Random BedDice { get; } = new(seed);

        public Random RhythmDice { get; } = new(seed + 1);

        public Random LeadDice { get; } = new(seed + 2);

        public int At(float step) => (int)(step * _step * Tape.Rate);

        public float Seconds(float steps) => (float)(steps * _step);

        public float Pitch(int degree, int octave = 0)
        {
            int n = Tune.Scale.Length;
            int wrap = (int)MathF.Floor(degree / (float)n);
            return Tune.Root * MathF.Pow(2f, octave + wrap + (Tune.Scale[degree - (wrap * n)] / 1200f));
        }

        public static int Degree(char note, int scale) => note switch
        {
            >= '1' and <= '7' => note - '1',
            >= 'a' and <= 'g' => note - 'a' + scale,
            >= 'A' and <= 'G' => note - 'A' - scale,
            _ => int.MinValue,
        };

        /// <summary>Which four bars are playing: A, A, B, A.</summary>
        public string Section(int part) => part == 2 ? Tune.B : Tune.A;

        public void Notes(Action<int, int, int> play)
        {
            for (int part = 0; part < 4; part++)
            {
                string line = Section(part);
                for (int i = 0; i < line.Length; i++)
                {
                    int degree = Degree(line[i], Tune.Scale.Length);
                    if (degree == int.MinValue)
                    {
                        continue;
                    }

                    int hold = 1;
                    while (i + hold < line.Length && line[i + hold] == '-')
                    {
                        hold++;
                    }

                    play((part * 64) + i, degree, hold);
                }
            }
        }

        public void Drums(float low, float middle, float high, float length, float slap, float shaker = 7200f, float gain = 1f)
        {
            for (int bar = 0; bar < Bars; bar++)
            {
                string line = bar % 4 == 3 ? Tune.DrumsB : Tune.DrumsA;
                for (int i = 0; i < 16; i++)
                {
                    int at = At((bar * 16) + i);
                    float accent = i % 4 == 0 ? 1f : 0.82f;
                    switch (line[i % line.Length])
                    {
                        case 'D':
                            Synth.Drum(Rhythm, at, low, 0.95f * accent * gain, length * 1.5f, slap * 0.6f, RhythmDice);
                            break;
                        case 'T':
                            Synth.Drum(Rhythm, at, middle, 0.62f * accent * gain, length, slap, RhythmDice, -0.3f);
                            break;
                        case 't':
                            Synth.Drum(Rhythm, at, high, 0.46f * accent * gain, length * 0.7f, slap * 1.3f, RhythmDice, 0.3f);
                            break;
                        case 'k':
                            Synth.Drum(Rhythm, at, high * 2.1f, 0.26f * gain, 0.05f, 2f, RhythmDice, 0.45f);
                            break;
                        case 'x':
                            Synth.Hiss(Rhythm, at, shaker, 0.15f * gain, 0.03f, RhythmDice, 0.4f);
                            break;
                        case 'X':
                            Synth.Hiss(Rhythm, at, shaker * 0.8f, 0.30f * gain, 0.09f, RhythmDice, -0.4f);
                            break;
                    }
                }
            }
        }

        public void Ground(Action<int, int> play)
        {
            for (int bar = 0; bar < Bars; bar++)
            {
                play(bar * 16, Degree(Tune.Ground[bar % 4], Tune.Scale.Length));
            }
        }
    }

    // Tunings, in cents above the root.
    private static readonly float[] Selisir = [0f, 136f, 291f, 670f, 804f];
    private static readonly float[] Degung = [0f, 112f, 316f, 702f, 814f];
    private static readonly float[] Salendro = [0f, 240f, 480f, 720f, 960f];
    private static readonly float[] Sea = [0f, 204f, 386f, 702f, 884f];
    private static readonly float[] Malay = [0f, 204f, 316f, 498f, 702f, 814f, 1088f];
    private static readonly float[] Batak = [0f, 204f, 386f, 498f, 702f];
    private static readonly float[] Highland = [0f, 316f, 498f, 702f, 1018f];

    private static readonly Dictionary<MusicTheme, Tune> Tunes = new()
    {
        // Gong kebyar: two halves of a figure locked into one line too fast for either player alone.
        [MusicTheme.Bali] = new Tune
        {
            Tempo = 116f, Root = 277f, Scale = Selisir,
            A = "1---3---4---3---" + "5---4---3---1---" + "2---3---4---5---" + "4---3-2-1-------",
            B = "a---5---4---5---" + "a---b---a---5---" + "4---5---4---3---" + "2---3---1-------",
            Ground = "1413",
            DrumsA = "D.tkT.tkD.tkT.Xx", DrumsB = "DtkTDtkTDDTtDTtX",
            Play = studio =>
            {
                studio.Ground((step, degree) =>
                {
                    if (step % 64 == 0)
                    {
                        Synth.Gong(studio.Bed, studio.At(step), 69f, 0.9f);
                    }
                    else if (step % 32 == 0)
                    {
                        Synth.Gong(studio.Bed, studio.At(step), 104f, 0.45f);
                    }

                    Synth.Pad(studio.Bed, studio.At(step), studio.Pitch(degree, -1), studio.Seconds(16), 0.10f, 900f);
                    for (int i = 0; i < 4; i++)
                    {
                        Synth.Bronze(studio.Bed, studio.At(step + (i * 4)), studio.Pitch(degree + (i == 2 ? 2 : 0), -1), 0.20f, 1.9f, 5.8f, i % 2 == 0 ? -0.3f : 0.3f, 0.5f);
                    }
                });
                studio.Notes((step, degree, hold) =>
                {
                    Synth.Bronze(studio.Lead, studio.At(step), studio.Pitch(degree), 0.34f, 1.2f, 6.4f, 0f);
                    // Kotekan: polos on one side, sangsih on the other.
                    ReadOnlySpan<int> figure = [0, 1, 2, 1, 0, 2, 1, 2];
                    for (int i = 0; i < Math.Min(hold, 8); i++)
                    {
                        Synth.Bronze(studio.Lead, studio.At(step + i), studio.Pitch(degree + figure[i % 8], 1), 0.10f, 0.32f, 7.5f, i % 2 == 0 ? -0.65f : 0.65f, 0.8f);
                    }
                });
                studio.Drums(92f, 168f, 262f, 0.20f, 0.9f, 8200f);
            },
        },

        // Warm water, a string and a flute.
        [MusicTheme.Mentawai] = new Tune
        {
            Tempo = 104f, Root = 294f, Scale = Sea,
            A = "3---5---4-3-2---" + "1---2---3-------" + "4---5---a-5-4---" + "3---2---1-------",
            B = "a---b---a-5-4---" + "5---a---5-------" + "4---3---4-5-a---" + "5---4-3-2-------",
            Ground = "1524",
            DrumsA = "D..xT.x.D.DxT.xx", DrumsB = "D..xT.xtD.DtTttX",
            Play = studio =>
            {
                studio.Ground((step, degree) =>
                {
                    Synth.Pad(studio.Bed, studio.At(step), studio.Pitch(degree, -1), studio.Seconds(16), 0.12f, 1200f);
                    ReadOnlySpan<int> roll = [0, 2, 4, 2, 5, 4, 2, 4];
                    for (int i = 0; i < 8; i++)
                    {
                        Synth.Pluck(studio.Bed, studio.At((step + (i * 2)) + (i % 2 * 0.25f)), studio.Pitch(degree + roll[i], 0), 0.34f, 1.5f, 0.55f, studio.BedDice, (i % 2) - 0.5f);
                    }

                    Synth.Bass(studio.Rhythm, studio.At(step), studio.Pitch(degree, -2), studio.Seconds(6), 0.55f, 0.12f);
                    Synth.Bass(studio.Rhythm, studio.At(step + 10), studio.Pitch(degree, -2), studio.Seconds(5), 0.42f, 0.12f);
                });
                Flute(studio, 0, 0.26f);
                studio.Drums(74f, 180f, 300f, 0.16f, 0.7f);
            },
        },

        // Degung: kacapi, suling, and room for the river.
        [MusicTheme.Sunda] = new Tune
        {
            Tempo = 96f, Root = 330f, Scale = Degung,
            A = "5-----4-3---1---" + "2---3---1-------" + "a-----5-4---5---" + "4---3---1-------",
            B = "a---b---a---5---" + "4---5-4-3-------" + "3---4---5---a---" + "5-4-3-2-1-------",
            Ground = "1431",
            DrumsA = "D..tT..tD.t.T.tk", DrumsB = "D.TtD.TtDDtTtTDT",
            Play = studio =>
            {
                studio.Ground((step, degree) =>
                {
                    if (step % 64 == 0)
                    {
                        Synth.Gong(studio.Bed, studio.At(step), 82f, 0.7f);
                    }

                    ReadOnlySpan<int> run = [0, 2, 3, 5, 4, 3, 2, 3, 0, 2, 4, 5, 7, 5, 4, 2];
                    for (int i = 0; i < 16; i++)
                    {
                        Synth.Pluck(studio.Bed, studio.At(step + i), studio.Pitch(degree + run[i], -1), i % 4 == 0 ? 0.40f : 0.24f, 1.6f, 0.7f, studio.BedDice, i % 2 == 0 ? -0.4f : 0.4f);
                    }

                    Synth.Bronze(studio.Bed, studio.At(step + 8), studio.Pitch(degree, -1), 0.20f, 2.2f, 0f, 0.2f, 0.4f);
                    Synth.Bass(studio.Rhythm, studio.At(step), studio.Pitch(degree, -2), studio.Seconds(10), 0.45f, 0.05f);
                });
                Flute(studio, 1, 0.24f);
                studio.Drums(82f, 146f, 236f, 0.22f, 0.8f);
            },
        },

        // Gondang: tuned drums carry the tune, a hasapi runs beside them.
        [MusicTheme.Sumatera] = new Tune
        {
            Tempo = 126f, Root = 262f, Scale = Batak,
            A = "1-1-3---4-3-1---" + "3-3-5---4-3-4---" + "5-5-a---5-4-3---" + "4-3-1-3-1-------",
            B = "a-a-5---4-5-a---" + "b-a-5---4-------" + "5-4-3-4-5---3---" + "4-3-1-2-1-------",
            Ground = "1451",
            DrumsA = "D.TtD.TtD.TtDTtT", DrumsB = "DDTtTTDtDTtTDTDT",
            Play = studio =>
            {
                studio.Ground((step, degree) =>
                {
                    if (step % 32 == 0)
                    {
                        Synth.Gong(studio.Bed, studio.At(step), 98f, 0.55f);
                    }

                    Synth.Pad(studio.Bed, studio.At(step), studio.Pitch(degree, -1), studio.Seconds(16), 0.10f, 800f);
                    ReadOnlySpan<int> strum = [0, 2, 4, 2, 0, 4, 2, 4];
                    for (int i = 0; i < 8; i++)
                    {
                        Synth.Pluck(studio.Bed, studio.At(step + (i * 2)), studio.Pitch(degree + strum[i], -1), 0.36f, 0.8f, 0.8f, studio.BedDice, (i % 2) - 0.5f);
                    }

                    Synth.Bass(studio.Rhythm, studio.At(step), studio.Pitch(degree, -2), studio.Seconds(7), 0.5f, 0.1f);
                });
                studio.Notes((step, degree, hold) =>
                {
                    Synth.Drum(studio.Rhythm, studio.At(step), studio.Pitch(degree, -1), 0.30f, 0.24f, 0.7f, studio.RhythmDice, 0.25f);
                    Synth.Pluck(studio.Lead, studio.At(step), studio.Pitch(degree), 0.5f, 0.7f + (hold * 0.1f), 0.85f, studio.LeadDice, -0.15f);
                    Synth.Flute(studio.Lead, studio.At(step), studio.Pitch(degree, 1), studio.Seconds(hold) * 0.9f, 0.10f, studio.LeadDice, 0f, 0.25f);
                });
                studio.Drums(70f, 128f, 196f, 0.20f, 1f);
            },
        },

        // The city: a dangdut drum machine that has been left running all night.
        [MusicTheme.Jakarta] = new Tune
        {
            Tempo = 124f, Root = 220f, Scale = Malay,
            A = "1-..5-..6-5-4-3-" + "4-..3-..2---...." + "3-..5-..a-7-6-5-" + "4-3-2-G-1-------",
            B = "a-..a-..7-6-5---" + "6-..5-..4---3---" + "4-4-5-5-6-6-7-7-" + "a---7---5-------",
            Ground = "1645",
            DrumsA = "D.xkT.xDD.xkT.tt", DrumsB = "D.xkT.xDDtTtTtTT",
            Play = studio =>
            {
                studio.Ground((step, degree) =>
                {
                    Synth.Pad(studio.Bed, studio.At(step), studio.Pitch(degree, -1), studio.Seconds(16), 0.13f, 1500f);
                    Synth.Pad(studio.Bed, studio.At(step), studio.Pitch(degree + 2, -1), studio.Seconds(16), 0.09f, 1300f);
                    ReadOnlySpan<int> line = [0, -9, 0, 4, -9, 0, 4, 5];
                    for (int i = 0; i < 8; i++)
                    {
                        if (line[i] > -9)
                        {
                            Synth.Bass(studio.Bed, studio.At(step + (i * 2)), studio.Pitch(degree + line[i], -2), studio.Seconds(1.8f), 0.55f, 0.35f);
                        }
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        Synth.Drum(studio.Rhythm, studio.At(step + (i * 4)), 52f, 0.8f, 0.16f, 0.25f, studio.RhythmDice);
                        Synth.Hiss(studio.Rhythm, studio.At(step + (i * 4) + 2), 8000f, 0.16f, 0.05f, studio.RhythmDice);
                    }
                });
                studio.Notes((step, degree, hold) =>
                {
                    Synth.Pluck(studio.Lead, studio.At(step), studio.Pitch(degree, 1), 0.42f, 0.9f, 0.9f, studio.LeadDice, 0.2f);
                    Synth.Flute(studio.Lead, studio.At(step), studio.Pitch(degree, 1), studio.Seconds(hold) * 0.85f, 0.15f, studio.LeadDice, studio.Pitch(degree - 1, 1), -0.2f);
                });
                studio.Drums(96f, 190f, 310f, 0.17f, 0.9f);
            },
        },

        // A sape over a slow river.
        [MusicTheme.Kalimantan] = new Tune
        {
            Tempo = 90f, Root = 220f, Scale = Sea,
            A = "1-3-5---4-5-3---" + "2-3-4---3-------" + "5-a-b---a-5-4---" + "3-4-2---1-------",
            B = "5---a-5-4---3---" + "4-5-4-3-2-------" + "3-4-5---a---5---" + "4-3-2-3-1-------",
            Ground = "1141",
            DrumsA = "D...T..xD..xT...", DrumsB = "D...T..xD.TxT.Tt",
            Play = studio =>
            {
                studio.Ground((step, degree) =>
                {
                    Synth.Pad(studio.Bed, studio.At(step), studio.Pitch(degree, -1), studio.Seconds(16), 0.15f, 600f);
                    for (int i = 0; i < 8; i++)
                    {
                        Synth.Pluck(studio.Bed, studio.At(step + (i * 2)), studio.Pitch(i % 4 == 3 ? 3 : 0, -1), i % 4 == 0 ? 0.42f : 0.24f, 2.0f, 0.35f, studio.BedDice, -0.35f);
                    }

                    if (step % 64 == 0)
                    {
                        Synth.Gong(studio.Bed, studio.At(step), 73f, 0.55f);
                    }
                });
                studio.Notes((step, degree, hold) =>
                {
                    Synth.Pluck(studio.Lead, studio.At(step), studio.Pitch(degree, 0), 0.62f, 1.9f, 0.6f, studio.LeadDice, 0.15f);
                    if (hold > 3)
                    {
                        // The little run a sape player drops into a held note.
                        Synth.Pluck(studio.Lead, studio.At(step + 2), studio.Pitch(degree + 1), 0.24f, 0.8f, 0.6f, studio.LeadDice, 0.35f);
                        Synth.Pluck(studio.Lead, studio.At(step + 3), studio.Pitch(degree), 0.28f, 0.9f, 0.6f, studio.LeadDice, 0.35f);
                    }
                });
                studio.Drums(66f, 118f, 180f, 0.28f, 0.6f, 5200f, 0.9f);
            },
        },

        // Tifa, and voices answering across the water.
        [MusicTheme.Papua] = new Tune
        {
            Tempo = 118f, Root = 233f, Scale = Highland,
            A = "1---3-4-3---1---" + "1---3-4-5-------" + "5---4-3-4---3---" + "1---2-1-1-------",
            B = "a---5-4-5-------" + "5---4-3-4-------" + "a---a-5-4---3---" + "4-3-1-2-1-------",
            Ground = "1131",
            DrumsA = "D.DtT.tDD.DtTtTt", DrumsB = "DDtTDDtTDtTDTDTT",
            Play = studio =>
            {
                studio.Ground((step, degree) =>
                {
                    Synth.Pad(studio.Bed, studio.At(step), studio.Pitch(degree, -1), studio.Seconds(16), 0.14f, 700f);
                    Synth.Pad(studio.Bed, studio.At(step), studio.Pitch(degree + 3, -1), studio.Seconds(16), 0.10f, 800f);
                    for (int i = 0; i < 4; i++)
                    {
                        Synth.Drum(studio.Bed, studio.At(step + (i * 4)), 62f, 0.55f, 0.34f, 0.3f, studio.BedDice);
                    }
                });
                studio.Notes((step, degree, hold) =>
                {
                    float seconds = studio.Seconds(hold);
                    for (int voice = 0; voice < 3; voice++)
                    {
                        Synth.Flute(studio.Lead, studio.At(step) + (voice * 260), studio.Pitch(degree + (voice == 2 ? 3 : 0), voice == 1 ? 0 : -1) * (1f + ((voice - 1) * 0.004f)), seconds * 0.95f, 0.16f, studio.LeadDice, 0f, voice - 1f);
                    }
                });
                studio.Drums(84f, 152f, 228f, 0.24f, 1f, 6000f);
            },
        },

        // Not a tune to enjoy: a pulse, and something large underneath it.
        [MusicTheme.Survival] = new Tune
        {
            Tempo = 132f, Root = 196f, Scale = Malay,
            A = "1-------3---2---" + "1-------G-------" + "1-------4---3---" + "2-------1-------",
            B = "5-------6---5---" + "4-------3-------" + "3---4---5---6---" + "7---------------",
            Ground = "1165",
            DrumsA = "D..DD..DD..DD.T.", DrumsB = "D..DD..DDDTTDTTT",
            Play = studio =>
            {
                studio.Ground((step, degree) =>
                {
                    Synth.Pad(studio.Bed, studio.At(step), studio.Pitch(degree, -2), studio.Seconds(16), 0.20f, 420f);
                    Synth.Pad(studio.Bed, studio.At(step), studio.Pitch(degree + 2, -1), studio.Seconds(16), 0.09f, 760f);
                    for (int i = 0; i < 16; i++)
                    {
                        Synth.Bass(studio.Bed, studio.At(step + i), studio.Pitch(degree + (i % 8 == 6 ? 1 : 0), -2), studio.Seconds(0.8f), i % 4 == 0 ? 0.42f : 0.26f, 0.45f);
                    }
                });
                studio.Notes((step, degree, hold) =>
                {
                    Synth.Pad(studio.Lead, studio.At(step), studio.Pitch(degree), studio.Seconds(hold), 0.22f, 1600f);
                    Synth.Bronze(studio.Lead, studio.At(step), studio.Pitch(degree), 0.24f, 1.6f, 3f, 0.2f, 0.7f);
                });
                studio.Drums(54f, 96f, 150f, 0.30f, 0.8f);
            },
        },
    };

    /// <summary>Plays a tune onto tape. Takes a moment: do it away from the frame.</summary>
    public static MusicStems Compose(MusicTheme theme)
    {
        Tune tune = Tunes[theme];
        Studio studio = new(tune, 40 + (int)theme);
        tune.Play(studio);
        return new MusicStems(
            studio.Bed.Room(0.24f).Finish(0.62f, 1.3f).Samples,
            studio.Rhythm.Room(0.10f).Finish(0.72f, 1.5f).Samples,
            studio.Lead.Room(0.30f).Finish(0.60f, 1.2f).Samples);
    }

    private static void Flute(Studio studio, int octave, float gain)
    {
        float before = 0f;
        studio.Notes((step, degree, hold) =>
        {
            float pitch = studio.Pitch(degree, octave);
            Synth.Flute(studio.Lead, studio.At(step), pitch, studio.Seconds(hold) * 0.94f, gain, studio.LeadDice, before, 0.1f);
            before = pitch;
        });
    }
}
