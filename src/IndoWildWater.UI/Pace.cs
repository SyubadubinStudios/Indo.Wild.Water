namespace IndoWildWater.UI;

/// <summary>
/// Trades resolution for speed, a second of frames at a time.
/// </summary>
/// <remarks>
/// Behind a display that waits for its refresh a frame is either on time or late, and nobody can see how much time
/// was left over. So the first question asked is how many frames came late. More pixels are tried now and then,
/// with more patience after each failure. And when fewer pixels do not help, the hold-up is somewhere else: the
/// resolution goes back, instead of a blurred picture that is just as slow.
/// </remarks>
public sealed class Pace
{
    private const float Late = 1f / 45f;
    private const float Settle = 0.7f;
    private const float Window = 1.1f;
    private const float FirstTry = 6f;
    private float _since;
    private float _span;
    private int _frames;
    private int _late;
    private float _rest;
    private float _patience = FirstTry;
    private bool _climbed;
    private int _tries;
    private float _origin = 1f;
    private float _before = 1f;
    private float _meanBefore = 1f;
    private float _hold;
    private float _nextHold = 45f;

    /// <summary>Share of the level's full resolution, 1 at best.</summary>
    public float Scale { get; private set; } = 1f;

    /// <summary>Smoothed time from frame to frame, in seconds.</summary>
    public float FrameTime { get; private set; } = 1f / 60f;

    /// <summary>A new scene: nothing learnt about the last one counts.</summary>
    public void Reset()
    {
        (Scale, FrameTime, _rest, _patience, _climbed) = (1f, 1f / 60f, 0f, FirstTry, false);
        (_tries, _origin, _before, _meanBefore, _hold, _nextHold) = (0, 1f, 1f, 1f, 0f, 45f);
        Listen();
        // The first frames of a scene pay for its textures and shaders.
        _since = -1f;
    }

    /// <summary>Takes a frame into account. True when <see cref="Scale"/> changed.</summary>
    public bool Step(float dt, float floor)
    {
        FrameTime += (Math.Clamp(dt, 0.001f, 0.25f) - FrameTime) * 0.06f;
        _since += dt;
        _rest += dt;
        if (_since < Settle)
        {
            return false;
        }

        _span += dt;
        _frames++;
        _late += dt > Late ? 1 : 0;
        if (_span < Window || _frames < 12)
        {
            return false;
        }

        float share = _late / (float)_frames, mean = _span / _frames;
        Listen();
        if (share > 0.14f)
        {
            if (_climbed)
            {
                // One step too many: back, and longer until the next try.
                _patience = MathF.Min(_patience * 2.5f, 90f);
                _climbed = false;
                return Go(_before, floor);
            }

            if (_hold > 0f)
            {
                _hold -= Window + Settle;
                return false;
            }

            if (_tries == 0)
            {
                (_origin, _meanBefore) = (Scale, mean);
            }
            else if (mean > _meanBefore * 0.93f && Scale <= MathF.Max(floor + 0.001f, _origin * 0.5f))
            {
                // As small as it gets and no faster: it is not the pixels.
                (_tries, _hold) = (0, _nextHold);
                _nextHold = MathF.Min(_nextHold * 2f, 300f);
                return Go(_origin, floor);
            }

            _tries++;
            _before = Scale;
            return Go(Scale * Math.Clamp(1f / 60f / mean, 0.75f, 0.94f), floor);
        }

        _tries = 0;
        if (share < 0.06f && Scale < 1f && _rest > _patience)
        {
            (_before, _climbed) = (Scale, true);
            return Go(Scale * 1.08f, floor);
        }

        _climbed = false;
        return false;
    }

    private bool Go(float scale, float floor)
    {
        scale = Math.Clamp(scale, floor, 1f);
        if (MathF.Abs(scale - Scale) < 0.001f)
        {
            return false;
        }

        Scale = scale;
        _rest = 0f;
        return true;
    }

    private void Listen() => (_since, _span, _frames, _late) = (0f, 0f, 0, 0);
}
