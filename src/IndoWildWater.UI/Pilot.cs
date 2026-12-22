using System.Numerics;
using Avalonia.Input;
using IndoWildWater.Core.Gameplay;
using ThreeNet;
using Key = Avalonia.Input.Key;

namespace IndoWildWater.UI;

/// <summary>Things a player asks for besides steering.</summary>
[Flags]
public enum Command
{
    None = 0,
    Pause = 1,
    Camera = 2,
    Photo = 4,
    Accept = 8,
    Back = 16,
    Up = 32,
    Down = 64,
    Left = 128,
    Right = 256,
}

/// <summary>Turns keys, a gamepad or thumbs on glass into the same <see cref="PlayerInput"/>.</summary>
public sealed class Pilot : IDisposable
{
    private readonly HashSet<Key> _keys = [];
    private readonly Gamepads? _pads;
    private bool _action;
    private float _steer;
    private float _drive;
    private float _repeat;
    private Command _held;

    public Pilot()
    {
        try
        {
            _pads = new Gamepads { DeadZone = 0.16f };
        }
        catch (Exception error) when (error is ThreeNetException or DllNotFoundException)
        {
            // No driver for controllers: the keyboard does everything they do.
        }
    }

    /// <summary>What the buttons on the glass are doing.</summary>
    public PlayerInput Touch;

    /// <summary>A controller was used last, so hints should name its buttons.</summary>
    public bool UsesPad { get; private set; }

    public void KeyDown(Key key)
    {
        _keys.Add(key);
        UsesPad = false;
    }

    public void KeyUp(Key key) => _keys.Remove(key);

    /// <summary>Forgets every key: the window lost the keyboard while some were held.</summary>
    public void Release()
    {
        _keys.Clear();
        Touch = default;
    }

    private bool Any(Key a, Key b) => _keys.Contains(a) || _keys.Contains(b);

    private static float Axis(bool less, bool more) => (more ? 1f : 0f) - (less ? 1f : 0f);

    /// <summary>The controls this frame, and the commands that were just given.</summary>
    public (PlayerInput Input, Command Commands) Read(float dt)
    {
        PlayerInput input = new()
        {
            Steer = Axis(Any(Key.A, Key.Left), Any(Key.D, Key.Right)),
            Drive = Axis(Any(Key.S, Key.Down), Any(Key.W, Key.Up)),
            Lean = Axis(_keys.Contains(Key.Q), _keys.Contains(Key.E)),
            Brace = Any(Key.LeftShift, Key.RightShift),
            Action = _keys.Contains(Key.Space),
            Boost = Any(Key.F, Key.RightCtrl),
        };

        // A key is all or nothing; hands are not. Let it take a moment to reach full lock.
        _steer = Ease(_steer, input.Steer, dt);
        _drive = Ease(_drive, input.Drive, dt);
        input.Steer = _steer;
        input.Drive = _drive;

        Command commands = Command.None;
        if (_pads is not null)
        {
            _pads.Update();
            foreach (GamepadState pad in _pads.Connected)
            {
                Vector2 left = pad.LeftStick;
                float drive = pad.RightTrigger - pad.LeftTrigger;
                bool used = left.LengthSquared() > 0.05f || MathF.Abs(drive) > 0.1f || pad.Buttons != GamepadButton.None;
                if (used)
                {
                    UsesPad = true;
                }

                input.Steer = Stronger(input.Steer, left.X);
                input.Drive = Stronger(input.Drive, MathF.Abs(drive) > 0.05f ? drive : left.Y);
                input.Lean = Stronger(input.Lean, pad.RightStick.X);
                input.Action |= pad.IsDown(GamepadButton.A);
                input.Brace |= pad.IsDown(GamepadButton.B) || pad.IsDown(GamepadButton.LeftBumper);
                input.Boost |= pad.IsDown(GamepadButton.X) || pad.IsDown(GamepadButton.RightBumper);
                commands |= Pressed(pad, GamepadButton.Start, Command.Pause) | Pressed(pad, GamepadButton.Y, Command.Camera)
                    | Pressed(pad, GamepadButton.Select, Command.Photo) | Pressed(pad, GamepadButton.A, Command.Accept) | Pressed(pad, GamepadButton.B, Command.Back);
                Command way = pad.IsDown(GamepadButton.DPadUp) || left.Y > 0.6f ? Command.Up
                    : pad.IsDown(GamepadButton.DPadDown) || left.Y < -0.6f ? Command.Down
                    : pad.IsDown(GamepadButton.DPadLeft) || left.X < -0.6f ? Command.Left
                    : pad.IsDown(GamepadButton.DPadRight) || left.X > 0.6f ? Command.Right : Command.None;
                _repeat -= dt;
                if (way != Command.None && (way != _held || _repeat <= 0f))
                {
                    _repeat = way == _held ? 0.13f : 0.42f;
                    commands |= way;
                }

                _held = way;
            }
        }

        input.Steer = Stronger(input.Steer, Touch.Steer);
        input.Drive = Stronger(input.Drive, Touch.Drive);
        input.Action |= Touch.Action;
        input.Brace |= Touch.Brace;
        input.Boost |= Touch.Boost;
        input.ActionPressed = input.Action && !_action;
        _action = input.Action;
        return (input, commands);
    }

    public void Rumble(float strength)
    {
        if (_pads is null || !UsesPad)
        {
            return;
        }

        foreach (GamepadState pad in _pads.Connected)
        {
            _pads.Rumble(pad.Slot, strength, strength * 0.6f, TimeSpan.FromMilliseconds(90 + (strength * 160)));
        }
    }

    private static Command Pressed(in GamepadState pad, GamepadButton button, Command command) => pad.WasPressed(button) ? command : Command.None;

    private static float Stronger(float a, float b) => MathF.Abs(b) > MathF.Abs(a) ? b : a;

    private static float Ease(float now, float wanted, float dt)
    {
        float rate = wanted == 0f ? 9f : 6.5f;
        return now + Math.Clamp(wanted - now, -rate * dt, rate * dt);
    }

    public void Dispose() => _pads?.Dispose();
}
