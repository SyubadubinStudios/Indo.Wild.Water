using System.Collections.Concurrent;
using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Profile;
using IndoWildWater.Core.Water;
using ThreeNet;

namespace IndoWildWater.Game.Audio;

/// <summary>
/// Everything that is heard. Music and long loops are composed on a worker thread and join when
/// they are ready, so opening an arena never waits for its orchestra. Without a sound device the
/// game simply stays silent.
/// </summary>
public sealed class GameAudio : IDisposable
{
    private readonly AudioEngine? _engine;
    private readonly Dictionary<Sound, AudioClip> _sounds = [];
    private readonly Dictionary<Bed, AudioClip> _beds = [];
    private readonly Dictionary<Bed, (SoundInstance Voice, float Gain)> _playing = [];
    private readonly ConcurrentQueue<Action> _ready = new();
    private readonly SoundInstance?[] _stems = new SoundInstance?[3];
    private readonly AudioClip?[] _stemClips = new AudioClip?[3];
    private readonly float[] _stemGains = new float[3];
    private readonly float[] _stemTargets = [1f, 0f, 0.6f];
    private readonly HashSet<Bed> _wanted = [];
    private MusicTheme? _theme;
    private int _generation;
    private float _stroke;
    private bool _disposed;

    public GameAudio(GameSettings settings)
    {
        Settings = settings;
        try
        {
            _engine = AudioEngine.Open();
        }
        catch (Exception error) when (error is ThreeNetException or DllNotFoundException)
        {
            // No speakers, no driver, a server: play on in silence.
            Problem = error.Message;
            return;
        }

        Task.Run(() =>
        {
            foreach (Sound sound in Enum.GetValues<Sound>())
            {
                float[] samples = SoundBank.Create(sound);
                _ready.Enqueue(() => _sounds[sound] = _engine.CreateClip(samples, 1, SoundBank.SampleRate));
            }
        });
    }

    public GameSettings Settings { get; set; }

    /// <summary>Why there is no sound, or null when there is.</summary>
    public string? Problem { get; }

    public void Play(Sound sound, float gain = 1f, float pitch = 1f, Vector3? at = null)
    {
        if (_engine is null || !_sounds.TryGetValue(sound, out AudioClip? clip))
        {
            return;
        }

        float level = gain * Settings.EffectsVolume;
        if (level < 0.005f)
        {
            return;
        }

        SoundOptions options = at is { } place ? SoundOptions.At(place, level) with { MinDistance = 7f, MaxDistance = 160f } : SoundOptions.Flat(level);
        _engine.Play(clip, options with { Pitch = pitch });
    }

    /// <summary>Changes the music. The old tune plays until the new one is ready.</summary>
    public void PlayMusic(MusicTheme theme)
    {
        if (_engine is null || _theme == theme)
        {
            return;
        }

        _theme = theme;
        int generation = ++_generation;
        Task.Run(() =>
        {
            MusicStems stems = Music.Compose(theme);
            _ready.Enqueue(() =>
            {
                if (generation != _generation)
                {
                    return;
                }

                float[][] parts = [stems.Bed, stems.Rhythm, stems.Lead];
                StopMusic();
                for (int i = 0; i < 3; i++)
                {
                    _stemClips[i] = _engine.CreateClip(parts[i], MusicStems.Channels, MusicStems.SampleRate);
                }

                for (int i = 0; i < 3; i++)
                {
                    _stemGains[i] = 0f;
                    _stems[i] = _engine.Play(_stemClips[i]!, SoundOptions.Flat(0f, loop: true));
                }
            });
        });
    }

    private void StopMusic()
    {
        for (int i = 0; i < 3; i++)
        {
            _stems[i]?.Stop();
            _stems[i] = null;
            _stemClips[i]?.Remove();
            _stemClips[i] = null;
        }
    }

    /// <summary>The menu: the tune without its drums.</summary>
    public void Relax()
    {
        (_stemTargets[0], _stemTargets[1], _stemTargets[2]) = (0.9f, 0.12f, 0.75f);
        foreach (Bed bed in _playing.Keys.ToArray())
        {
            SetBed(bed, 0f);
        }

        SetBed(Bed.Sea, 0.25f);
    }

    /// <summary>Mutes everything at once while the app is in the background; the clips keep their place.</summary>
    public void Silence(bool silent)
    {
        if (_engine is not null)
        {
            _engine.MasterGain = silent ? 0f : Settings.MasterVolume;
        }
    }

    /// <summary>Called every frame, with or without a run.</summary>
    public void Update(GameSession? session, float dt)
    {
        if (_engine is null)
        {
            return;
        }

        while (_ready.TryDequeue(out Action? action))
        {
            action();
        }

        _engine.MasterGain = Settings.MasterVolume;
        if (session is not null)
        {
            Follow(session, dt);
        }

        for (int i = 0; i < 3; i++)
        {
            float target = _stemTargets[i] * Settings.MusicVolume * 0.8f;
            _stemGains[i] = Maths.Approach(_stemGains[i], target, i == 1 ? 1.6f : 0.9f, dt);
            float level = _stemGains[i];
            _stems[i]?.Update(o => o with { Gain = level });
        }
    }

    private void Follow(GameSession session, float dt)
    {
        Run run = session.Run;
        bool quiet = session.Paused;
        Vector3 eye = session.Stage.Rig.Eye;
        _engine!.SetListener(eye, session.Stage.Rig.Forward, Vector3.UnitY);
        float heat = Maths.Saturate(run.Intensity);
        float duck = quiet ? 0.25f : 1f;
        bool over = run.Phase == RunPhase.Finished;
        _stemTargets[0] = 0.85f * duck;
        _stemTargets[1] = (over ? 0.1f : 0.15f + (0.85f * Maths.SmoothStep(0.15f, 0.65f, heat))) * duck;
        _stemTargets[2] = (over ? 0.8f : 0.30f + (0.55f * Maths.SmoothStep(0.30f, 0.85f, heat))) * duck;

        float rush = Maths.SmoothStep(3f, 14f, run.PlayerSpeed) * 0.35f;
        if (run is SurfRun surf)
        {
            float power = surf.Break.State == WaveState.Lull ? 0f : Maths.Saturate(surf.Break.Wave.Height / 3.5f);
            float near = Maths.Saturate(1f - (MathF.Abs(surf.Break.Wave.CrestZ - surf.PlayerPosition.Z) / 70f));
            SetBed(Bed.Sea, 0.45f * duck);
            SetBed(Bed.Break, power * near * (surf.Rider.InBarrel ? 0.95f : 0.65f) * duck, surf.Rider.InBarrel ? 0.72f : 1f);
        }
        else if (run is RiverRun river)
        {
            float white = Maths.Saturate(river.Course.PowerAt(river.Craft.Spot.S + 6f));
            SetBed(river.Lake is null ? Bed.River : Bed.Sea, 0.45f * duck);
            SetBed(Bed.Rapids, white * 0.85f * duck, 0.9f + (0.2f * white));
            bool city = run.Arena.Scenery is Scenery.City or Scenery.FloodedCity or Scenery.PortTown or Scenery.FutureCity;
            Bed around = city ? Bed.City : session.Stage.Air.Fireflies ? Bed.Night : Bed.Forest;
            SetBed(around, 0.40f * duck);
            foreach (Bed other in (ReadOnlySpan<Bed>)[Bed.City, Bed.Night, Bed.Forest])
            {
                if (other != around)
                {
                    SetBed(other, 0f);
                }
            }
        }

        SetBed(Bed.Rush, rush * duck);
        SetBed(Bed.Rain, session.Stage.Air.Rain * 0.6f * duck);
        _stroke = MathF.Max(0f, _stroke - dt);
        foreach (GameEvent item in session.Events)
        {
            React(item);
        }
    }

    private void React(in GameEvent item)
    {
        Vector3 at = item.Position;
        switch (item.Kind)
        {
            case EventKind.Stroke when _stroke <= 0f:
                _stroke = 0.12f;
                Play(Sound.Stroke, 0.45f, 0.9f + (0.2f * MathF.Abs(MathF.Sin(at.X))), at);
                break;
            case EventKind.Splash:
                Play(Sound.Splash, 0.3f + (0.5f * item.Strength), 1.1f - (0.2f * item.Strength), at);
                break;
            case EventKind.Land:
                Play(Sound.BigSplash, 0.5f + (0.4f * item.Strength), 1.1f, at);
                break;
            case EventKind.Hit:
                Play(Sound.Knock, 0.5f + (0.5f * item.Strength), 1f, at);
                break;
            case EventKind.Capsize or EventKind.Wipeout:
                Play(Sound.BigSplash, 1f, 0.85f, at);
                break;
            case EventKind.TakeOff or EventKind.Launch:
                Play(Sound.Whoosh, 0.7f);
                break;
            case EventKind.BarrelEnter:
                Play(Sound.Barrel, 0.8f);
                break;
            case EventKind.BarrelExit:
                Play(Sound.Whoosh, 0.9f, 0.8f);
                break;
            case EventKind.Trick:
                Play(Sound.Trick, 0.55f, 1f + Math.Clamp(item.Points / 6000f, 0f, 0.35f));
                break;
            case EventKind.Near:
                Play(Sound.Whoosh, 0.4f, 1.3f);
                break;
            case EventKind.Gate or EventKind.Checkpoint:
                Play(Sound.Gate, 0.6f);
                break;
            case EventKind.Token or EventKind.Pickup:
                Play(Sound.Token, 0.6f);
                break;
            case EventKind.Trash:
                Play(Sound.Trash, 0.7f);
                break;
            case EventKind.Rescue or EventKind.CrewBack:
                Play(Sound.Rescue, 0.7f);
                break;
            case EventKind.Warning or EventKind.WaveComing or EventKind.CrewLost:
                Play(Sound.Warning, 0.6f);
                if (item.Text == "event.croc")
                {
                    Play(Sound.Growl, 0.9f, 1f, at);
                }

                break;
            case EventKind.Photo:
                Play(Sound.Shutter, 0.7f);
                if (item.Text == "event.dolphin")
                {
                    Play(Sound.Dolphin, 0.7f, 1f, at);
                }

                break;
            case EventKind.Boost:
                Play(Sound.Boost, 0.8f);
                break;
            case EventKind.Recover:
                Play(Sound.Splash, 0.7f);
                break;
            case EventKind.Finish:
                Play(Sound.Finish, 0.9f);
                Play(Sound.Cheer, 0.6f);
                break;
            case EventKind.Fail:
                Play(Sound.Fail, 0.9f);
                break;
        }
    }

    private void SetBed(Bed bed, float gain, float pitch = 1f)
    {
        gain *= Settings.EffectsVolume;
        if (_playing.TryGetValue(bed, out (SoundInstance Voice, float Gain) now))
        {
            // Eased, so nothing clicks, and left alone when nothing changed.
            float next = now.Gain + (Math.Clamp(gain - now.Gain, -0.05f, 0.03f));
            if (next <= 0.0005f && gain <= 0f)
            {
                now.Voice.Stop();
                _playing.Remove(bed);
                return;
            }

            if (MathF.Abs(next - now.Gain) > 0.0005f)
            {
                now.Voice.Update(o => o with { Gain = next, Pitch = pitch });
                _playing[bed] = (now.Voice, next);
            }

            return;
        }

        if (gain <= 0.001f)
        {
            return;
        }

        if (_beds.TryGetValue(bed, out AudioClip? clip))
        {
            _playing[bed] = (_engine!.Play(clip, SoundOptions.Flat(0.001f, loop: true) with { Pitch = pitch }), 0.001f);
        }
        else if (_wanted.Add(bed))
        {
            Task.Run(() =>
            {
                float[] samples = SoundBank.Create(bed);
                _ready.Enqueue(() => _beds[bed] = _engine!.CreateClip(samples, 1, SoundBank.SampleRate));
            });
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _generation++;
        _engine?.Dispose();
    }
}
