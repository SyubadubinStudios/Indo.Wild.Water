using System.Numerics;

namespace IndoWildWater.Game.Audio;

/// <summary>
/// A stretch of sound being painted. Whatever rings past the end comes back in at the start,
/// so everything made here loops without a seam.
/// </summary>
internal sealed class Tape
{
    public const int Rate = 32000;

    public Tape(float seconds, int channels = 1)
        : this((int)MathF.Round(seconds * Rate), channels)
    {
    }

    public Tape(int frames, int channels)
    {
        Frames = frames;
        Channels = channels;
        Samples = new float[frames * channels];
    }

    public int Frames { get; }

    public int Channels { get; }

    public float[] Samples { get; }

    /// <summary>False for a sound that is played once: what rings past the end is dropped.</summary>
    public bool Loops { get; init; } = true;

    /// <summary>Adds one sample. <paramref name="pan"/> runs from -1 (left) to 1.</summary>
    public void Add(int frame, float value, float pan = 0f)
    {
        if (frame >= Frames)
        {
            if (!Loops)
            {
                return;
            }

            frame %= Frames;
        }

        if (Channels == 1)
        {
            Samples[frame] += value;
            return;
        }

        Samples[frame * 2] += value * (pan > 0f ? 1f - pan : 1f);
        Samples[(frame * 2) + 1] += value * (pan < 0f ? 1f + pan : 1f);
    }

    /// <summary>Brings the loudest moment to a level, rounding off what sticks out.</summary>
    public Tape Finish(float peak = 0.8f, float drive = 1f)
    {
        float top = 1e-6f;
        foreach (float sample in Samples)
        {
            top = MathF.Max(top, MathF.Abs(sample));
        }

        float gain = drive / top;
        float scale = peak / MathF.Tanh(drive);
        for (int i = 0; i < Samples.Length; i++)
        {
            Samples[i] = MathF.Tanh(Samples[i] * gain) * scale;
        }

        return this;
    }

    /// <summary>Lets the last moment die away, for a sound that would otherwise stop dead.</summary>
    public Tape Fade(float seconds)
    {
        int frames = Math.Min(Frames, (int)(seconds * Rate));
        for (int i = 0; i < frames; i++)
        {
            for (int c = 0; c < Channels; c++)
            {
                Samples[^((i * Channels) + c + 1)] *= i / (float)frames;
            }
        }

        return this;
    }

    /// <summary>A short room: four taps, each softer and duller than the last.</summary>
    public Tape Room(float amount)
    {
        float[] dry = [.. Samples];
        ReadOnlySpan<float> delays = [0.043f, 0.071f, 0.113f, 0.179f];
        int tap = 0;
        foreach (float delay in delays)
        {
            int shift = (int)(delay * Rate);
            float gain = amount * MathF.Pow(0.68f, tap);
            int swap = Channels == 2 && tap % 2 == 0 ? 1 : 0;
            float low = 0f;
            for (int i = 0; i < Samples.Length; i++)
            {
                low += (dry[i] - low) * 0.35f;
                int at = (i + (shift * Channels)) % Samples.Length;
                Samples[at ^ swap] += low * gain;
            }

            tap++;
        }

        return this;
    }
}

/// <summary>A two-pole filter: low, band and high at once.</summary>
internal struct Filter
{
    private float _low;
    private float _band;

    public float Low => _low;

    public float Band => _band;

    public float High { get; private set; }

    /// <summary><paramref name="q"/> 0..1: how much it rings.</summary>
    public float Step(float input, float frequency, float q = 0.3f)
    {
        float f = 2f * MathF.Sin(MathF.PI * MathF.Min(frequency, Tape.Rate * 0.16f) / Tape.Rate);
        High = input - _low - ((1f - (q * 0.97f)) * 1.6f * _band);
        _band += f * High;
        _low += f * _band;
        return _low;
    }
}

/// <summary>The instruments. Everything is synthesised, so the game ships without a single recording.</summary>
internal static class Synth
{
    private static int Frames(float seconds) => (int)(seconds * Tape.Rate);

    /// <summary>
    /// A bronze key: gangsa, saron, bonang. A pair of keys tuned a few beats apart gives Bali its shimmer.
    /// </summary>
    public static void Bronze(Tape tape, int at, float pitch, float gain, float length = 1.4f, float beat = 0f, float pan = 0f, float bright = 1f)
    {
        ReadOnlySpan<float> ratio = [1f, 2.756f, 5.404f, 8.933f];
        ReadOnlySpan<float> level = [1f, 0.42f, 0.20f, 0.09f];
        ReadOnlySpan<float> decay = [1f, 0.42f, 0.20f, 0.11f];
        for (int p = 0; p < ratio.Length; p++)
        {
            float frequency = pitch * ratio[p];
            if (frequency > Tape.Rate * 0.45f)
            {
                break;
            }

            Ring(tape, at, frequency, gain * level[p] * (p == 0 ? 1f : bright), length * decay[p], pan);
            if (beat > 0f && p < 2)
            {
                Ring(tape, at, frequency + beat, gain * level[p] * 0.8f, length * decay[p], -pan);
            }
        }
    }

    /// <summary>One partial that dies away, by rotating a vector: no sine per sample.</summary>
    private static void Ring(Tape tape, int at, float frequency, float gain, float length, float pan)
    {
        int frames = Frames(length * 2.6f);
        (float sin, float cos) = MathF.SinCos(MathF.Tau * frequency / Tape.Rate);
        float fall = MathF.Exp(-1f / (length * 0.42f * Tape.Rate));
        float x = 0f, y = gain;
        for (int i = 0; i < frames; i++)
        {
            (x, y) = (((x * cos) + (y * sin)) * fall, ((y * cos) - (x * sin)) * fall);
            tape.Add(at + i, x * MathF.Min(i / 40f, 1f), pan);
        }
    }

    /// <summary>The great gong: heard once a cycle, felt for the rest of it.</summary>
    public static void Gong(Tape tape, int at, float pitch, float gain)
    {
        Ring(tape, at, pitch, gain, 4.6f, 0f);
        Ring(tape, at, pitch * 1.013f, gain * 0.7f, 4.2f, 0f);
        Ring(tape, at, pitch * 1.52f, gain * 0.34f, 2.4f, -0.2f);
        Ring(tape, at, pitch * 2.03f, gain * 0.40f, 2.0f, 0.2f);
        Ring(tape, at, pitch * 2.74f, gain * 0.18f, 1.1f, 0f);
        Ring(tape, at, pitch * 4.1f, gain * 0.08f, 0.6f, 0f);
    }

    /// <summary>A skin: kendang, tifa, taganing. The pitch falls as the skin relaxes.</summary>
    public static void Drum(Tape tape, int at, float pitch, float gain, float length, float slap, Random random, float pan = 0f)
    {
        int frames = Frames(length * 2.2f);
        float phase = 0f;
        Filter tone = default;
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)Tape.Rate;
            float bend = 1f + (0.9f * MathF.Exp(-t * 38f));
            phase += MathF.Tau * pitch * bend / Tape.Rate;
            float body = (MathF.Sin(phase) + (0.35f * MathF.Sin(phase * 1.59f))) * MathF.Exp(-t / (length * 0.36f));
            tone.Step((random.NextSingle() * 2f) - 1f, 1900f + (slap * 1800f), 0.5f);
            float skin = tone.Band * slap * MathF.Exp(-t * 60f) * 1.6f;
            tape.Add(at + i, (body + skin) * gain * MathF.Min(i / 24f, 1f), pan);
        }
    }

    /// <summary>Shaker, ceng-ceng, rain stick: a puff of high noise.</summary>
    public static void Hiss(Tape tape, int at, float frequency, float gain, float length, Random random, float pan = 0f)
    {
        int frames = Frames(length * 4f);
        Filter filter = default;
        for (int i = 0; i < frames; i++)
        {
            filter.Step((random.NextSingle() * 2f) - 1f, frequency, 0.35f);
            tape.Add(at + i, filter.High * gain * MathF.Exp(-i / (length * Tape.Rate)) * MathF.Min(i / 30f, 1f), pan);
        }
    }

    /// <summary>A plucked string: kacapi, sape, hasapi. Noise going round a delay line, losing its edge.</summary>
    public static void Pluck(Tape tape, int at, float pitch, float gain, float length, float bright, Random random, float pan = 0f)
    {
        // The damping filter delays by a third of a sample; the rest of the period is interpolated, or high notes go flat.
        const float damp = 0.3f;
        float period = (Tape.Rate / pitch) - damp;
        int size = Math.Max(2, (int)period);
        float tune = period - size;
        Span<float> line = size <= 2048 ? stackalloc float[size] : new float[size];
        float low = 0f;
        for (int i = 0; i < size; i++)
        {
            low += (((random.NextSingle() * 2f) - 1f) - low) * bright;
            line[i] = low;
        }

        int frames = Frames(length);
        float keep = MathF.Pow(0.001f, size / (length * Tape.Rate));
        float last = 0f, before = 0f, all = 0f;
        for (int i = 0; i < frames; i++)
        {
            int k = i % size;
            float now = line[k];
            float soft = (now * (1f - damp)) + (last * damp);
            last = now;
            line[k] = ((soft * (1f - tune)) + (before * tune)) * keep;
            before = soft;
            all += (now - all) * 0.7f;
            tape.Add(at + i, all * gain * MathF.Min(i / 48f, 1f) * MathF.Min((frames - i) / 600f, 1f), pan);
        }
    }

    /// <summary>A bamboo flute: mostly one harmonic, some breath, and a vibrato that arrives late.</summary>
    public static void Flute(Tape tape, int at, float pitch, float seconds, float gain, Random random, float from = 0f, float pan = 0f)
    {
        int frames = Frames(seconds + 0.12f);
        float phase = 0f;
        Filter breath = default;
        float start = from > 0f ? from : pitch * 0.97f;
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)Tape.Rate;
            float slide = 1f - MathF.Exp(-t * 34f);
            float vibrato = 1f + (0.011f * MathF.Sin(MathF.Tau * 5.4f * t) * Math.Clamp((t - 0.22f) * 3.2f, 0f, 1f));
            phase += MathF.Tau * (start + ((pitch - start) * slide)) * vibrato / Tape.Rate;
            float body = MathF.Sin(phase) + (0.22f * MathF.Sin(phase * 2f)) + (0.09f * MathF.Sin(phase * 3f));
            breath.Step((random.NextSingle() * 2f) - 1f, pitch * 2.1f, 0.6f);
            float envelope = MathF.Min(t / 0.045f, 1f) * Math.Clamp((seconds + 0.12f - t) / 0.12f, 0f, 1f);
            tape.Add(at + i, (body + (breath.Band * (0.10f + (0.5f * MathF.Exp(-t * 22f))))) * gain * envelope, pan);
        }
    }

    /// <summary>A soft bed of voices, a few cents apart.</summary>
    public static void Pad(Tape tape, int at, float pitch, float seconds, float gain, float cutoff)
    {
        int frames = Frames(seconds * 1.25f);
        float attack = seconds * 0.25f;
        for (int side = -1; side <= 1; side += 2)
        {
            Filter filter = default;
            float a = side * 0.3f, b = 0.5f;
            float stepA = pitch * (1f + (side * 0.0031f)) / Tape.Rate, stepB = pitch * (1f - (side * 0.0043f)) / Tape.Rate;
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)Tape.Rate;
                a += stepA;
                b += stepB;
                a -= MathF.Floor(a);
                b -= MathF.Floor(b);
                float saw = (a + b - 1f) * 0.8f;
                filter.Step(saw, cutoff * (0.7f + (0.3f * MathF.Sin((t * 0.9f) + side))), 0.25f);
                float envelope = MathF.Min(t / attack, 1f) * Math.Clamp(((seconds * 1.25f) - t) / (seconds * 0.3f), 0f, 1f);
                tape.Add(at + i, filter.Low * gain * envelope, side * 0.75f);
            }
        }
    }

    /// <summary>A round electric bass.</summary>
    public static void Bass(Tape tape, int at, float pitch, float seconds, float gain, float bite)
    {
        int frames = Frames(seconds);
        Filter filter = default;
        float phase = 0f;
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)Tape.Rate;
            phase += pitch / Tape.Rate;
            phase -= MathF.Floor(phase);
            float wave = MathF.Sin(MathF.Tau * phase) + (((phase * 2f) - 1f) * bite);
            filter.Step(wave, 180f + (900f * bite * MathF.Exp(-t * 9f)), 0.3f);
            tape.Add(at + i, filter.Low * gain * MathF.Min(t / 0.006f, 1f) * Math.Clamp((seconds - t) / 0.05f, 0f, 1f) * MathF.Exp(-t * 1.2f));
        }
    }

    /// <summary>Noise that swells and thins, looped without a seam.</summary>
    public static Tape Water(float seconds, int seed, float rumble, float body, float hiss, float swell, float swellRate, int bubbles)
    {
        Tape tape = new(seconds);
        Random random = new(seed);
        int fade = Frames(1.2f);
        Filter deep = default, middle = default, top = default;
        int cycles = Math.Max(1, (int)MathF.Round(seconds * swellRate));
        float brown = 0f;
        for (int i = 0; i < tape.Frames + fade; i++)
        {
            float white = (random.NextSingle() * 2f) - 1f;
            brown = (brown * 0.985f) + (white * 0.11f);
            float t = i / (float)tape.Frames;
            float wave = 0.5f - (0.5f * MathF.Cos(MathF.Tau * t * cycles));
            float slow = 0.5f + (0.5f * MathF.Sin(MathF.Tau * ((t * 3f) + 0.2f)));
            float loud = 1f - (swell * (1f - wave));
            deep.Step(brown, 150f, 0.2f);
            middle.Step(white, 520f + (360f * wave) + (160f * slow), 0.25f);
            top.Step(white, 3600f, 0.1f);
            float sample = ((deep.Low * 2.6f * rumble) + (middle.Band * body) + (top.High * hiss * (0.35f + (0.65f * wave)))) * loud;
            // The tail that runs over the end is faded into the beginning.
            float gain = i < fade ? i / (float)fade : i >= tape.Frames ? 1f - ((i - tape.Frames) / (float)fade) : 1f;
            tape.Add(i, sample * MathF.Sqrt(gain));
        }

        for (int b = 0; b < bubbles; b++)
        {
            Bubble(tape, random.Next(tape.Frames), 380f + (random.NextSingle() * 1500f), 0.05f + (random.NextSingle() * 0.12f), 0.03f + (random.NextSingle() * 0.05f));
        }

        return tape;
    }

    /// <summary>A bubble closing: a short tone that rises as it goes.</summary>
    public static void Bubble(Tape tape, int at, float pitch, float gain, float length)
    {
        int frames = Frames(length * 3f);
        float phase = 0f;
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)Tape.Rate;
            phase += MathF.Tau * pitch * (1f + (t * 7f)) / Tape.Rate;
            tape.Add(at + i, MathF.Sin(phase) * gain * MathF.Exp(-t / length) * MathF.Min(i / 30f, 1f));
        }
    }

    /// <summary>A bird: a whistle that is never quite the same note twice.</summary>
    public static void Chirp(Tape tape, int at, float pitch, float sweep, float length, float gain)
    {
        int frames = Frames(length);
        float phase = 0f;
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)frames;
            phase += MathF.Tau * pitch * (1f + (sweep * MathF.Sin(t * MathF.PI * 1.5f))) / Tape.Rate;
            tape.Add(at + i, MathF.Sin(phase) * gain * MathF.Sin(t * MathF.PI));
        }
    }
}
