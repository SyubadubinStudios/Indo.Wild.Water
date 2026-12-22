using IndoWildWater.Core.Arenas;

namespace IndoWildWater.Game.Audio;

/// <summary>Short sounds, each a moment of the game.</summary>
public enum Sound
{
    Tap,
    Select,
    Back,
    Splash,
    BigSplash,
    Stroke,
    Knock,
    Whoosh,
    Token,
    Trash,
    Gate,
    Rescue,
    Trick,
    Barrel,
    Warning,
    Growl,
    Dolphin,
    Thunder,
    Boost,
    Count,
    Go,
    Finish,
    Fail,
    Shutter,
    Cheer,
}

/// <summary>Sounds that never stop while a run lasts.</summary>
public enum Bed
{
    River,
    Rapids,
    Sea,
    Break,
    Rush,
    Rain,
    Forest,
    Night,
    City,
}

/// <summary>Makes every sound of the game out of noise, sines and a few filters.</summary>
public static class SoundBank
{
    public const int SampleRate = Tape.Rate;

    public static float[] Create(Bed bed)
    {
        Tape tape = bed switch
        {
            Bed.River => Synth.Water(7f, 1, 0.5f, 0.75f, 0.10f, 0.25f, 0.6f, 260),
            Bed.Rapids => Synth.Water(6f, 2, 1.2f, 1.0f, 0.42f, 0.18f, 1.2f, 90),
            Bed.Sea => Synth.Water(12f, 3, 0.9f, 0.55f, 0.16f, 0.72f, 0.17f, 40),
            Bed.Break => Synth.Water(8f, 4, 2.2f, 0.95f, 0.40f, 0.35f, 0.5f, 0),
            Bed.Rush => Synth.Water(5f, 5, 0.1f, 0.9f, 0.55f, 0.30f, 0.6f, 0),
            Bed.Rain => Rain(),
            Bed.Forest => Forest(false),
            Bed.Night => Forest(true),
            _ => City(),
        };
        return tape.Finish(0.7f, 1.1f).Samples;
    }

    public static float[] Create(Sound sound)
    {
        Random random = new(100 + (int)sound);
        Tape tape = new(sound switch
        {
            Sound.Thunder => 5.5f,
            Sound.Finish => 3.4f,
            Sound.Cheer => 3.2f,
            Sound.Fail or Sound.Rescue => 2.2f,
            Sound.BigSplash or Sound.Barrel or Sound.Boost or Sound.Growl => 1.8f,
            Sound.Go => 3.4f,
            Sound.Token or Sound.Warning or Sound.Trick or Sound.Gate => 1.5f,
            _ => 0.7f,
        })
        {
            Loops = false,
        };
        switch (sound)
        {
            case Sound.Tap:
                Synth.Bronze(tape, 0, 1180f, 0.5f, 0.10f);
                break;
            case Sound.Select:
                Synth.Bronze(tape, 0, 740f, 0.6f, 0.26f, 6f);
                Synth.Bronze(tape, 1900, 1108f, 0.5f, 0.30f, 6f);
                break;
            case Sound.Back:
                Synth.Bronze(tape, 0, 880f, 0.5f, 0.18f, 6f);
                Synth.Bronze(tape, 1900, 587f, 0.5f, 0.24f, 6f);
                break;
            case Sound.Splash:
                Splash(tape, random, 0.16f, 900f, 0.5f);
                break;
            case Sound.BigSplash:
                Splash(tape, random, 0.42f, 520f, 1f);
                Synth.Drum(tape, 0, 62f, 0.9f, 0.32f, 0.2f, random);
                break;
            case Sound.Stroke:
                Splash(tape, random, 0.09f, 1300f, 0.3f);
                break;
            case Sound.Knock:
                Synth.Drum(tape, 0, 118f, 1f, 0.16f, 1.6f, random);
                Splash(tape, random, 0.10f, 900f, 0.25f);
                break;
            case Sound.Whoosh:
                Sweep(tape, random, 500f, 2600f, 0.6f, 0.8f);
                break;
            case Sound.Token:
                Synth.Bronze(tape, 0, 988f, 0.6f, 0.7f, 5f);
                Synth.Bronze(tape, 2400, 1480f, 0.5f, 0.9f, 5f);
                break;
            case Sound.Trash:
                Synth.Drum(tape, 0, 300f, 0.5f, 0.06f, 2f, random);
                Synth.Bronze(tape, 1600, 660f, 0.35f, 0.3f);
                break;
            case Sound.Gate:
                Synth.Bronze(tape, 0, 659f, 0.6f, 0.6f, 4f);
                Synth.Bronze(tape, 2900, 988f, 0.6f, 0.8f, 4f);
                break;
            case Sound.Rescue:
                for (int i = 0; i < 4; i++)
                {
                    Synth.Bronze(tape, i * 3000, 523f * MathF.Pow(2f, ((ReadOnlySpan<float>)[0f, 4f, 7f, 12f])[i] / 12f), 0.5f, 1.1f, 5f);
                }

                break;
            case Sound.Trick:
                Synth.Bronze(tape, 0, 784f, 0.45f, 0.3f, 7f);
                Synth.Bronze(tape, 1500, 1175f, 0.45f, 0.4f, 7f);
                Synth.Bronze(tape, 3000, 1568f, 0.40f, 0.6f, 7f);
                break;
            case Sound.Barrel:
                Synth.Pad(tape, 0, 220f, 1.4f, 0.5f, 900f);
                Sweep(tape, random, 260f, 900f, 1.6f, 0.6f);
                break;
            case Sound.Warning:
                // A kentongan: the bamboo slit drum that calls a village out.
                for (int i = 0; i < 6; i++)
                {
                    Synth.Drum(tape, i * 4600, i % 2 == 0 ? 430f : 390f, 0.8f, 0.09f, 1.2f, random);
                }

                break;
            case Sound.Growl:
                Growl(tape, random);
                break;
            case Sound.Dolphin:
                for (int i = 0; i < 5; i++)
                {
                    Synth.Chirp(tape, i * 2900, 3200f + (random.NextSingle() * 1700f), 0.5f - (random.NextSingle() * 0.7f), 0.08f + (random.NextSingle() * 0.10f), 0.4f);
                }

                break;
            case Sound.Thunder:
                Thunder(tape, random);
                break;
            case Sound.Boost:
                Sweep(tape, random, 240f, 3200f, 1.3f, 0.9f);
                Synth.Drum(tape, 0, 48f, 1f, 0.4f, 0.2f, random);
                break;
            case Sound.Count:
                Synth.Drum(tape, 0, 164f, 0.9f, 0.20f, 0.9f, random);
                Synth.Bronze(tape, 0, 494f, 0.4f, 0.3f);
                break;
            case Sound.Go:
                Synth.Gong(tape, 0, 110f, 0.8f);
                Synth.Bronze(tape, 0, 988f, 0.4f, 0.6f, 6f);
                break;
            case Sound.Finish:
                Synth.Gong(tape, 0, 82f, 0.9f);
                for (int i = 0; i < 7; i++)
                {
                    Synth.Bronze(tape, i * 2600, 554f * MathF.Pow(2f, ((ReadOnlySpan<float>)[0f, 1.4f, 2.9f, 6.7f, 8f, 12f, 14.9f])[i] / 12f), 0.42f, 1.2f, 6f);
                }

                break;
            case Sound.Fail:
                Synth.Bronze(tape, 0, 440f, 0.5f, 0.9f, 4f);
                Synth.Bronze(tape, 6400, 349f, 0.5f, 1.1f, 4f);
                Synth.Gong(tape, 12800, 73f, 0.6f);
                break;
            case Sound.Shutter:
                Synth.Hiss(tape, 0, 3000f, 0.8f, 0.012f, random);
                Synth.Hiss(tape, 2100, 2200f, 0.6f, 0.018f, random);
                break;
            case Sound.Cheer:
                Cheer(tape, random);
                break;
        }

        return tape.Finish(0.85f, 1.2f).Fade(0.12f).Samples;
    }

    private static void Splash(Tape tape, Random random, float length, float pitch, float weight)
    {
        Filter body = default, spray = default;
        for (int i = 0; i < tape.Frames; i++)
        {
            float t = i / (float)Tape.Rate;
            float white = (random.NextSingle() * 2f) - 1f;
            body.Step(white, pitch * (1f + (1.6f * MathF.Exp(-t * 9f))), 0.35f);
            spray.Step(white, 3800f, 0.1f);
            float sound = (body.Band * MathF.Exp(-t / length)) + (spray.High * 0.22f * MathF.Exp(-t / (length * 2.4f)) * MathF.Min(t / 0.05f, 1f));
            tape.Add(i, sound * MathF.Min(t / 0.004f, 1f));
        }

        int drops = (int)(24f * weight) + 6;
        for (int d = 0; d < drops; d++)
        {
            Synth.Bubble(tape, random.Next((int)(tape.Frames * 0.7f)), 500f + (random.NextSingle() * 1900f), 0.10f * weight, 0.02f + (random.NextSingle() * 0.03f));
        }
    }

    private static void Sweep(Tape tape, Random random, float from, float to, float length, float gain)
    {
        Filter filter = default;
        for (int i = 0; i < Math.Min(tape.Frames, (int)(length * Tape.Rate)); i++)
        {
            float t = i / (length * Tape.Rate);
            filter.Step((random.NextSingle() * 2f) - 1f, from + ((to - from) * MathF.Sin(t * MathF.PI * 0.8f)), 0.6f);
            tape.Add(i, filter.Band * gain * MathF.Sin(t * MathF.PI));
        }
    }

    private static void Growl(Tape tape, Random random)
    {
        Filter filter = default;
        float phase = 0f;
        for (int i = 0; i < tape.Frames; i++)
        {
            float t = i / (float)tape.Frames;
            phase += (46f + (14f * MathF.Sin(t * 9f)) + (random.NextSingle() * 14f)) / Tape.Rate;
            phase -= MathF.Floor(phase);
            filter.Step(((phase * 2f) - 1f) + (((random.NextSingle() * 2f) - 1f) * 0.5f), 420f + (260f * MathF.Sin(t * MathF.PI)), 0.7f);
            tape.Add(i, filter.Low * MathF.Sin(t * MathF.PI));
        }
    }

    private static void Thunder(Tape tape, Random random)
    {
        Filter low = default, crack = default;
        float brown = 0f, roll = 0f;
        for (int i = 0; i < tape.Frames; i++)
        {
            float t = i / (float)Tape.Rate;
            float white = (random.NextSingle() * 2f) - 1f;
            brown = (brown * 0.992f) + (white * 0.09f);
            if (i % 2600 == 0)
            {
                roll = 0.35f + (random.NextSingle() * 0.65f);
            }

            low.Step(brown, 190f, 0.2f);
            crack.Step(white, 1500f, 0.2f);
            float body = low.Low * 3.4f * roll * MathF.Min(t / 0.12f, 1f) * MathF.Exp(-t * 0.75f);
            tape.Add(i, body + (crack.Band * 0.8f * MathF.Exp(-t * 11f)));
        }
    }

    private static void Cheer(Tape tape, Random random)
    {
        Filter ah = default, oh = default;
        for (int i = 0; i < tape.Frames; i++)
        {
            float t = i / (float)tape.Frames;
            float white = (random.NextSingle() * 2f) - 1f;
            ah.Step(white, 780f + (120f * MathF.Sin(t * 14f)), 0.82f);
            oh.Step(white, 1240f + (90f * MathF.Sin(t * 9f)), 0.80f);
            tape.Add(i, (ah.Band + (oh.Band * 0.6f)) * MathF.Min(t / 0.12f, 1f) * MathF.Pow(1f - t, 0.8f));
        }

        for (int c = 0; c < 150; c++)
        {
            Synth.Hiss(tape, random.Next((int)(tape.Frames * 0.8f)), 1700f, 0.13f, 0.007f, random);
        }
    }

    private static Tape Rain()
    {
        Tape tape = Synth.Water(6f, 7, 0.2f, 0.30f, 0.62f, 0.10f, 0.5f, 0);
        Random random = new(8);
        for (int i = 0; i < 900; i++)
        {
            Synth.Bubble(tape, random.Next(tape.Frames), 1500f + (random.NextSingle() * 3400f), 0.03f + (random.NextSingle() * 0.06f), 0.006f + (random.NextSingle() * 0.012f));
        }

        return tape;
    }

    private static Tape Forest(bool night)
    {
        Tape tape = new(14f);
        Random random = new(night ? 10 : 9);
        // Cicadas by day, crickets by night: a tone switched on and off very fast, a whole number of times.
        float pitch = night ? 4300f : 5200f;
        float beats = night ? 26f : 68f;
        for (int i = 0; i < tape.Frames; i++)
        {
            float t = i / (float)Tape.Rate;
            float loop = i / (float)tape.Frames;
            float swell = 0.5f + (0.5f * MathF.Sin(MathF.Tau * loop * 2f));
            float chop = MathF.Pow(0.5f + (0.5f * MathF.Sin(MathF.Tau * beats * t)), 2f);
            float rest = night ? (MathF.Sin(MathF.Tau * loop * 14f) > 0.1f ? 1f : 0f) : 0.3f + (0.7f * swell);
            tape.Add(i, MathF.Sin(MathF.Tau * pitch * t) * chop * rest * 0.05f);
        }

        if (night)
        {
            for (int f = 0; f < 34; f++)
            {
                Synth.Drum(tape, random.Next(tape.Frames), 210f + (random.NextSingle() * 170f), 0.07f, 0.05f, 0.6f, random);
            }
        }
        else
        {
            for (int b = 0; b < 26; b++)
            {
                int at = random.Next(tape.Frames);
                float voice = 1700f + (random.NextSingle() * 2300f);
                int notes = 2 + random.Next(4);
                for (int n = 0; n < notes; n++)
                {
                    Synth.Chirp(tape, at + (n * 3600), voice * (1f + (n % 2 * 0.12f)), 0.22f, 0.09f, 0.10f + (random.NextSingle() * 0.10f));
                }
            }
        }

        return tape.Room(0.4f);
    }

    private static Tape City()
    {
        Tape tape = Synth.Water(12f, 12, 1.5f, 0.20f, 0.03f, 0.35f, 0.25f, 0);
        Random random = new(13);
        for (int h = 0; h < 7; h++)
        {
            int at = random.Next(tape.Frames);
            float pitch = 340f + (random.NextSingle() * 160f);
            int blasts = 1 + random.Next(2);
            for (int b = 0; b < blasts; b++)
            {
                for (int i = 0; i < 4200; i++)
                {
                    float t = i / (float)Tape.Rate;
                    float tone = MathF.Sin(MathF.Tau * pitch * t) + (0.5f * MathF.Sin(MathF.Tau * pitch * 1.26f * t)) + (0.3f * MathF.Sin(MathF.Tau * pitch * 2f * t));
                    tape.Add(at + (b * 6400) + i, tone * 0.035f * MathF.Min(MathF.Min(i, 4200 - i) / 400f, 1f));
                }
            }
        }

        return tape.Room(0.5f);
    }
}
