using System.Numerics;
using ThreeNet;
using ThreeNet.Interop;

namespace IndoWildWater.Game.Rendering;

public enum SprayKind : byte
{
    Drop,
    Sheet,
    Mist,
    Spark,

    /// <summary>Drops thrown to one side, along the way they fly.</summary>
    Fan,
}

/// <summary>
/// Every flying bit of water, from one drop off a paddle to the curtain of a breaking lip.
/// One pool and one draw call: when it is full, the oldest wish loses.
/// </summary>
public sealed class Spray
{
    private struct Particle
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public float Age;
        public float Life;
        public float Size;
        public float Growth;
        public float Gravity;
        public float Drag;
        public float Stretch;
        public SprayKind Kind;
        public byte Seed;
    }

    private readonly Particle[] _particles;
    private readonly Vertex[] _vertices;
    private readonly uint[] _indices;
    private readonly Geometry _geometry;
    private readonly Random _random = new(7);
    private int _alive;
    private bool _cleared;

    public Spray(Scene scene, Texture splashes, int capacity, Vector3 light, Vector3 shade)
    {
        _particles = new Particle[capacity];
        _vertices = new Vertex[capacity * 4];
        _indices = new uint[capacity * 6];
        for (int i = 0; i < capacity; i++)
        {
            uint v = (uint)(i * 4);
            ReadOnlySpan<uint> quad = [v, v + 1, v + 2, v, v + 2, v + 3];
            quad.CopyTo(_indices.AsSpan(i * 6));
        }

        _geometry = scene.CreateGeometry(_vertices, _indices);
        Material material = scene.CreateMaterial(MaterialOptions.Basic(Vector4.One) with
        {
            AlphaMode = AlphaMode.Blend,
            CullMode = CullMode.None,
            DepthWrite = false,
            RenderOrder = 20,
            Shader = scene.CreateShader(Shaders.Spray, name: "iww.spray"),
            BaseColorMap = splashes,
            Custom0 = new Vector4(light, 0f),
            Custom1 = new Vector4(shade, 0f),
        });
        Node = scene.AddMesh(_geometry, material, name: "spray");
        Node.CastShadow = false;
        Node.ReceiveShadow = false;
    }

    public Node Node { get; }

    public int Capacity => _particles.Length;

    public int Alive => _alive;

    /// <summary>A random number in -1..1.</summary>
    public float Jitter() => (_random.NextSingle() * 2f) - 1f;

    public float Chance() => _random.NextSingle();

    public void Emit(SprayKind kind, Vector3 position, Vector3 velocity, float size, float life, float growth = 1f, float gravity = 9.8f, float drag = 0.4f, float stretch = 0f)
    {
        int at = _alive;
        if (at >= _particles.Length)
        {
            at = _random.Next(_particles.Length);
        }
        else
        {
            _alive++;
        }

        _particles[at] = new Particle
        {
            Position = position, Velocity = velocity, Life = MathF.Max(life, 0.05f), Size = size, Growth = growth, Gravity = gravity, Drag = drag,
            Stretch = stretch, Kind = kind, Seed = (byte)_random.Next(256),
        };
    }

    /// <summary>A splash: drops outwards, a sheet up, a little mist left behind.</summary>
    public void Splash(Vector3 at, float strength, Vector3 drift = default)
    {
        int drops = (int)Math.Clamp(strength * 16f, 2f, 40f);
        float push = MathF.Sqrt(MathF.Max(strength, 0.05f));
        for (int i = 0; i < drops; i++)
        {
            float a = _random.NextSingle() * MathF.Tau;
            float r = 0.4f + (_random.NextSingle() * 1.6f);
            Emit(SprayKind.Drop, at, drift + new Vector3(MathF.Cos(a) * r * push, (1.6f + (_random.NextSingle() * 3.4f)) * push, MathF.Sin(a) * r * push),
                0.035f + (_random.NextSingle() * 0.06f), 0.5f + (_random.NextSingle() * 0.6f), stretch: 0.05f);
        }

        for (int i = 0; i < drops / 4; i++)
        {
            Emit(SprayKind.Sheet, at + new Vector3(Jitter() * 0.3f, 0.1f, Jitter() * 0.3f), (drift * 0.7f) + new Vector3(Jitter() * push, (1.2f + _random.NextSingle()) * push * 1.5f, Jitter() * push),
                0.45f * push * (0.7f + _random.NextSingle()), 0.6f + (_random.NextSingle() * 0.3f), 2.4f, 7f);
        }

        if (strength > 0.6f)
        {
            Emit(SprayKind.Mist, at + (Vector3.UnitY * 0.4f), (drift * 0.3f) + (Vector3.UnitY * 0.5f), 1.6f * push, 1.6f, 2.2f, 0.2f, 0.8f);
        }
    }

    public void Update(float dt)
    {
        for (int i = 0; i < _alive; i++)
        {
            ref Particle p = ref _particles[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                _particles[i--] = _particles[--_alive];
                continue;
            }

            p.Velocity.Y -= p.Gravity * dt;
            p.Velocity *= MathF.Max(0f, 1f - (p.Drag * dt));
            p.Position += p.Velocity * dt;
        }
    }

    /// <summary>Turns the particles to the camera and hands them to the graphics card.</summary>
    public void Upload(Vector3 eye, Matrix4x4 camera)
    {
        if (_alive == 0)
        {
            if (!_cleared)
            {
                Node.Visible = false;
                _cleared = true;
            }

            return;
        }

        if (_cleared)
        {
            Node.Visible = true;
            _cleared = false;
        }

        Vector3 right = Vector3.Normalize(new Vector3(camera.M11, camera.M12, camera.M13));
        Vector3 up = Vector3.Normalize(new Vector3(camera.M21, camera.M22, camera.M23));
        Vector3 back = Vector3.Normalize(new Vector3(camera.M31, camera.M32, camera.M33));
        for (int i = 0; i < _alive; i++)
        {
            ref readonly Particle p = ref _particles[i];
            float t = p.Age / p.Life;
            float size = p.Size * (1f + ((p.Growth - 1f) * t)) * 0.5f;
            // Something half a metre in front of the lens would cover the screen.
            float near = Vector3.Dot(eye - p.Position, back);
            size *= Math.Clamp((near - 0.4f) / 1.6f, 0f, 1f);
            Vector3 r = right * size, u = up * size;
            if (p.Kind == SprayKind.Fan)
            {
                Vector3 flat = p.Velocity - (back * Vector3.Dot(p.Velocity, back));
                if (flat.LengthSquared() > 0.04f)
                {
                    r = Vector3.Normalize(flat) * size;
                    u = Vector3.Cross(back, r);
                }
            }
            else if (p.Stretch > 0f)
            {
                Vector3 flat = p.Velocity - (back * Vector3.Dot(p.Velocity, back));
                float speed = flat.Length();
                if (speed > 0.2f)
                {
                    u = flat / speed * size * (1f + (speed * p.Stretch * 4f));
                    r = Vector3.Normalize(Vector3.Cross(back, u)) * size;
                }
            }
            else if (p.Kind != SprayKind.Sheet)
            {
                (float sin, float cos) = MathF.SinCos(p.Seed * 0.0245f * MathF.PI);
                (r, u) = ((r * cos) + (u * sin), (u * cos) - (r * sin));
            }

            float age = MathF.Floor(Math.Clamp(t, 0f, 0.999f) * 255f);
            float seed = ((int)p.Kind * 256f) + p.Seed;
            int v = i * 4;
            _vertices[v] = new Vertex(p.Position - r - u, back, new Vector2(age + 0.25f, seed + 0.25f));
            _vertices[v + 1] = new Vertex(p.Position + r - u, back, new Vector2(age + 0.75f, seed + 0.25f));
            _vertices[v + 2] = new Vertex(p.Position + r + u, back, new Vector2(age + 0.75f, seed + 0.75f));
            _vertices[v + 3] = new Vertex(p.Position - r + u, back, new Vector2(age + 0.25f, seed + 0.75f));
        }

        _geometry.Update(_vertices.AsSpan(0, _alive * 4), _indices.AsSpan(0, _alive * 6));
    }
}

/// <summary>Rain or fireflies around the camera, moved entirely by the vertex shader.</summary>
public sealed class Air
{
    public Air(Scene scene, int count, bool fireflies, float strength, float wind, float light, float width = 0.0065f)
    {
        Random random = new(21);
        Vertex[] vertices = new Vertex[(count * 4) + 2];
        uint[] indices = new uint[count * 6];
        for (int i = 0; i < count; i++)
        {
            Vector3 cell = new(random.NextSingle(), random.NextSingle(), random.NextSingle());
            float seed = random.NextSingle();
            uint v = (uint)(i * 4);
            for (int c = 0; c < 4; c++)
            {
                vertices[v + c] = new Vertex(cell, Vector3.UnitY, new Vector2(c, seed));
            }

            ReadOnlySpan<uint> quad = [v, v + 1, v + 2, v, v + 2, v + 3];
            quad.CopyTo(indices.AsSpan(i * 6));
        }

        // The shader moves everything to the camera; these two keep it from being culled.
        vertices[^2] = new Vertex(new Vector3(-20000f), Vector3.UnitY, default);
        vertices[^1] = new Vertex(new Vector3(20000f), Vector3.UnitY, default);
        Material material = scene.CreateMaterial(MaterialOptions.Basic(Vector4.One) with
        {
            AlphaMode = fireflies ? AlphaMode.Additive : AlphaMode.Blend,
            CullMode = CullMode.None,
            DepthWrite = false,
            RenderOrder = 30,
            Shader = scene.CreateShader(Shaders.Rain, name: "iww.rain"),
            Custom0 = fireflies ? new Vector4(0f, 0.02f, 0f, 0.07f) : new Vector4(wind * -2.2f, -11.5f - (strength * 3f), wind * 0.8f, 0.55f + (strength * 0.35f)),
            Custom1 = fireflies ? new Vector4(2.6f, 2.9f, 0.7f, 1f) : new Vector4(new Vector3(0.70f, 0.78f, 0.86f) * light, 0.20f + (0.12f * strength)),
            Custom2 = fireflies ? new Vector4(22f, 9f, 1f, 0.035f) : new Vector4(17f, 15f, 0f, width),
        });
        Node = scene.AddMesh(scene.CreateGeometry(vertices, indices), material, name: "air");
        Node.CastShadow = false;
        Node.ReceiveShadow = false;
    }

    public Node Node { get; }
}
