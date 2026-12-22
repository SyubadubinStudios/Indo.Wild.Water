using System.Numerics;
using IndoWildWater.Core.Water;
using ThreeNet;

namespace IndoWildWater.Game;

public enum CameraMode
{
    Chase,
    Close,
    Drone,
    FirstPerson,

    /// <summary>Cuts between angles by itself; for replays and the menu.</summary>
    Cinematic,

    /// <summary>Held still and moved by the player.</summary>
    Photo,
}

/// <summary>Where the camera wants to be.</summary>
/// <param name="Snap">A cut: do not travel there, be there.</param>
/// <param name="Anchor">Something moving that the view is fixed to. The camera then eases relative to it and never trails behind.</param>
public readonly record struct View(Vector3 Eye, Vector3 Target, float Fov = 62f, float Rate = 6f, bool Snap = false, Vector3 Anchor = default);

/// <summary>Moves the camera to a <see cref="View"/> without ever jerking, and shakes it when something hits.</summary>
public sealed class CameraRig(Node camera)
{
    private Vector3 _eye;
    private Vector3 _target;
    private float _fov = 62f;
    private float _shake;
    private float _clock;
    private Vector3 _anchor;
    private bool _anchored;
    private bool _placed;

    public Node Node { get; } = camera;

    public Vector3 Eye { get; private set; }

    public Vector3 Forward { get; private set; } = Vector3.UnitZ;

    public bool ShakeEnabled { get; set; } = true;

    /// <summary>Turns and zoom added by the player in photo mode.</summary>
    public Vector2 Orbit { get; set; }

    public float Zoom { get; set; } = 1f;

    public void Shake(float strength) => _shake = MathF.Min(_shake + strength, 1f);

    public void Reset() => _placed = false;

    public void Update(in View view, float dt, float aspect)
    {
        _clock += dt;
        if (_placed && _anchored && view.Anchor != default)
        {
            Vector3 moved = view.Anchor - _anchor;
            _eye += moved;
            _target += moved;
        }

        _anchor = view.Anchor;
        _anchored = view.Anchor != default;
        if (!_placed || view.Snap)
        {
            (_eye, _target, _fov) = (view.Eye, view.Target, view.Fov);
            _placed = true;
        }
        else
        {
            _eye = Maths.Approach(_eye, view.Eye, view.Rate, dt);
            _target = Maths.Approach(_target, view.Target, view.Rate * 1.7f, dt);
            _fov = Maths.Approach(_fov, view.Fov, 3f, dt);
        }

        Vector3 eye = _eye;
        if (Orbit != Vector2.Zero || Zoom != 1f)
        {
            Vector3 arm = (_eye - _target) * Zoom;
            float yaw = MathF.Atan2(arm.X, arm.Z) + Orbit.X;
            float flat = new Vector2(arm.X, arm.Z).Length();
            float pitch = Math.Clamp(MathF.Atan2(arm.Y, flat) + Orbit.Y, -0.15f, 1.45f);
            float length = arm.Length();
            eye = _target + (new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)) * length);
        }

        _shake = Maths.Approach(_shake, 0f, 4.5f, dt);
        Vector3 offset = Vector3.Zero;
        if (ShakeEnabled && _shake > 0.004f)
        {
            float k = _shake * _shake * 0.5f;
            offset = new Vector3(MathF.Sin(_clock * 51f), MathF.Sin((_clock * 63f) + 1f), MathF.Sin((_clock * 47f) + 2f)) * k;
        }

        Node.Position = eye + offset;
        Node.LookAt(_target + (offset * 0.6f));
        Eye = eye + offset;
        Forward = Vector3.Normalize(_target - eye);
        // On a tall phone screen the same angle would show a slit: widen it.
        float fov = aspect < 1.4f ? _fov * Math.Clamp(1.4f / aspect, 1f, 1.35f) : _fov;
        if (MathF.Abs((Node.Camera?.FieldOfView ?? 0f) - (fov * MathF.PI / 180f)) > 0.0005f)
        {
            Node.Camera = Camera.Perspective(fov * MathF.PI / 180f, 0.12f, 6000f);
        }
    }
}
