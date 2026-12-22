using System.Diagnostics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Game.Audio;
using Xunit.Abstractions;

namespace IndoWildWater.Tests;

/// <summary>Nobody can listen to a build server, so the sound is measured instead.</summary>
public class AudioTests(ITestOutputHelper output)
{
    public static TheoryData<MusicTheme> Themes => [.. Enum.GetValues<MusicTheme>()];

    [Theory]
    [MemberData(nameof(Themes))]
    public void EveryTuneFillsThreeEqualStemsAndLoopsWithoutAClick(MusicTheme theme)
    {
        Stopwatch watch = Stopwatch.StartNew();
        MusicStems stems = Music.Compose(theme);
        long took = watch.ElapsedMilliseconds;
        Assert.Equal(stems.Bed.Length, stems.Rhythm.Length);
        Assert.Equal(stems.Bed.Length, stems.Lead.Length);
        float seconds = stems.Bed.Length / (float)MusicStems.Channels / MusicStems.SampleRate;
        Assert.InRange(seconds, 24f, 45f);
        foreach ((string name, float[] stem) in new[] { ("bed", stems.Bed), ("rhythm", stems.Rhythm), ("lead", stems.Lead) })
        {
            (float peak, float rms) = Level(stem);
            output.WriteLine($"{theme} {name}: peak {peak:0.00} rms {rms:0.000} seam {Seam(stem, 2):0.0}x, {seconds:0.0} s, composed in {took} ms");
            Assert.InRange(peak, 0.3f, 1f);
            Assert.InRange(rms, 0.01f, 0.4f);
            Assert.True(Seam(stem, 2) < 6f, $"{name} clicks where it loops");
        }
    }

    [Fact]
    public void EveryLoopIsSeamless()
    {
        Parallel.ForEach(Enum.GetValues<Bed>(), bed =>
        {
            float[] loop = SoundBank.Create(bed);
            (float peak, float rms) = Level(loop);
            Assert.InRange(peak, 0.2f, 1f);
            Assert.True(rms > 0.005f, $"{bed} is silent");
            Assert.True(Seam(loop, 1) < 6f, $"{bed} clicks where it loops");
        });
    }

    [Fact]
    public void EverySoundIsAudibleAndEndsQuietly()
    {
        Parallel.ForEach(Enum.GetValues<Sound>(), sound =>
        {
            float[] clip = SoundBank.Create(sound);
            (float peak, _) = Level(clip);
            Assert.InRange(peak, 0.3f, 1f);
            float tail = 0f;
            foreach (float sample in clip.AsSpan(^64..))
            {
                tail = MathF.Max(tail, MathF.Abs(sample));
            }

            Assert.True(tail < 0.12f, $"{sound} is cut off at {tail:0.00}");
        });
    }

    [Theory]
    [InlineData(146.8f)]
    [InlineData(293.7f)]
    [InlineData(587.3f)]
    public void StringsAndBronzeAreInTune(float pitch)
    {
        Tape pluck = new(1f);
        Synth.Pluck(pluck, 0, pitch, 1f, 1.5f, 0.6f, new Random(1));
        Assert.InRange(1200f * MathF.Log2(Measure(pluck.Samples, pitch) / pitch), -9f, 9f);
        Tape bronze = new(1f);
        Synth.Bronze(bronze, 0, pitch, 1f);
        Assert.InRange(1200f * MathF.Log2(Measure(bronze.Samples, pitch) / pitch), -5f, 5f);
    }

    private static (float Peak, float Rms) Level(float[] samples)
    {
        double sum = 0;
        float peak = 0f;
        foreach (float sample in samples)
        {
            Assert.True(float.IsFinite(sample));
            peak = MathF.Max(peak, MathF.Abs(sample));
            sum += sample * sample;
        }

        return (peak, (float)Math.Sqrt(sum / samples.Length));
    }

    /// <summary>The step across the loop point, in units of the usual step from one sample to the next.</summary>
    private static float Seam(float[] samples, int channels)
    {
        double step = 0;
        int count = 4000 * channels;
        for (int i = channels; i < count; i++)
        {
            step += Math.Abs(samples[i] - samples[i - channels]);
            step += Math.Abs(samples[^(i - channels + 1)] - samples[^(i + 1)]);
        }

        step /= 2 * (count - channels);
        return (float)(Math.Abs(samples[0] - samples[^channels]) / Math.Max(step, 1e-5));
    }

    /// <summary>The strongest frequency within a semitone of a guess.</summary>
    private static float Measure(float[] samples, float guess)
    {
        float best = 0f, found = guess;
        for (float cents = -100f; cents <= 100f; cents += 1f)
        {
            float frequency = guess * MathF.Pow(2f, cents / 1200f);
            double re = 0, im = 0;
            for (int i = 3200; i < 28000; i++)
            {
                double phase = Math.Tau * frequency * i / SoundBank.SampleRate;
                double window = 0.5 - (0.5 * Math.Cos(Math.Tau * (i - 3200) / 24800.0));
                re += samples[i] * window * Math.Cos(phase);
                im += samples[i] * window * Math.Sin(phase);
            }

            float power = (float)((re * re) + (im * im));
            if (power > best)
            {
                (best, found) = (power, frequency);
            }
        }

        return found;
    }
}
