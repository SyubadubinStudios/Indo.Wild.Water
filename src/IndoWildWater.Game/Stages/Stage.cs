using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Profile;
using IndoWildWater.Core.Water;
using IndoWildWater.Game.Actors;
using IndoWildWater.Game.Rendering;
using ThreeNet;

namespace IndoWildWater.Game.Stages;

/// <summary>What a stage needs to know besides the run.</summary>
public sealed record StageOptions(IAssetSource Assets, Quality Quality, PlayerLook Look)
{
    public GhostTrack? Ghost { get; init; }

    public bool Shake { get; init; } = true;
}

/// <summary>
/// The picture of a run. A stage builds the scene once, then follows the simulation: it reads the
/// run and never changes it, so what is drawn can never decide who wins.
/// </summary>
public abstract class Stage : IDisposable
{
    private readonly Light _sunLight;
    private float _flash;
    private float _nextFlash = 6f;
    private bool _gpuReady;
    private int _cut;
    private bool _held;
    private float _cutClock = 99f;

    protected Stage(Run run, StageOptions options)
    {
        Run = run;
        Options = options;
        Quality quality = options.Quality;
        TimeOfDay time = run.Setup.Time ?? run.Arena.Time;
        Weather weather = run.Setup.Weather ?? run.Arena.Weather;
        Air = Atmosphere.For(time, weather, run.Arena);
        Water = Atmosphere.WaterOf(run.Arena.Look, weather, time);
        Scene = new Scene();
        Sun = Air.Apply(Scene, quality.SkyWidth, quality.ShadowMap > 0);
        _sunLight = Sun.Light!.Value;
        Models = new ModelLibrary(Scene, options.Assets, new Palette(options.Assets), Air, quality);
        float light = time == TimeOfDay.Night ? 0.34f : weather is Weather.Storm or Weather.Rain ? 0.72f : 1f;
        Spray = new Spray(Scene, WaterArt.Splashes(Scene, options.Assets), quality.Particles, Vector3.Lerp(Vector3.One, Air.SunColor, 0.35f) * light, Vector3.Lerp(Air.FogColor, new Vector3(0.62f, 0.74f, 0.80f), 0.5f) * light);
        if (Air.Rain > 0f)
        {
            _ = new Air(Scene, (int)(quality.RainStreaks * Air.Rain), false, Air.Rain, Air.Wind, light, quality.Msaa > 1 ? 0.0065f : 0.010f);
        }
        else if (Air.Fireflies)
        {
            _ = new Air(Scene, 90, true, 1f, 0f, 1f);
        }

        Camera = Scene.AddCamera(ThreeNet.Camera.Perspective(62f * MathF.PI / 180f, 0.12f, 6000f));
        Rig = new CameraRig(Camera) { ShakeEnabled = options.Shake };
    }

    public Run Run { get; }

    public StageOptions Options { get; }

    public Scene Scene { get; }

    public Node Camera { get; }

    public CameraRig Rig { get; }

    public Atmosphere Air { get; }

    public CameraMode Mode { get; set; } = CameraMode.Chase;

    /// <summary>Raised when lightning strikes, with how close it was.</summary>
    public event Action<float>? Thunder;

    protected ThreeNet.Effects.OpenWaterStyle Water { get; }

    protected ModelLibrary Models { get; }

    protected Spray Spray { get; }

    protected Node Sun { get; }

    /// <summary>Everybody with a skeleton, for the skinning switch.</summary>
    protected List<Avatar> People { get; } = [];

    /// <summary>Seconds since the stage was built, for things that only move on screen.</summary>
    protected float Clock { get; private set; }

    public static Stage Create(Run run, StageOptions options) => run switch
    {
        SurfRun surf => new SurfStage(surf, options),
        RiverRun river => new RiverStage(river, options),
        _ => throw new NotSupportedException(run.GetType().Name),
    };

    /// <summary>Follows the run. <paramref name="simulated"/> is how far it moved, <paramref name="dt"/> how long the frame was.</summary>
    public void Update(float dt, float simulated, IReadOnlyList<GameEvent> events, float aspect)
    {
        Clock += dt;
        Follow(dt, simulated);
        foreach (GameEvent item in events)
        {
            React(item);
        }

        _cutClock += dt;
        bool cut = Mode == CameraMode.Cinematic && _cutClock > 6.5f && !_held;
        if (cut)
        {
            _cut++;
            _cutClock = 0f;
        }

        View view = Mode == CameraMode.Cinematic ? Cinematic(_cut) with { Snap = cut } : Frame(Mode);
        Rig.Update(view, dt, aspect);
        Spray.Update(MathF.Max(simulated, Mode == CameraMode.Photo ? 0f : dt * 0.2f));
        Spray.Upload(Rig.Eye, Camera.WorldMatrix);
        Lightning(dt);
        Scene.UpdateAnimations(dt);
        AfterCamera(dt);
    }

    /// <summary>Called once, when the scene is first shown by a renderer.</summary>
    public void Attach(Renderer renderer)
    {
        if (_gpuReady)
        {
            return;
        }

        _gpuReady = true;
        if (renderer.SupportsCompute)
        {
            foreach (Avatar person in People)
            {
                person.UseGpuSkinning();
            }
        }

        Rehearse(renderer);
    }

    /// <summary>
    /// Draws the whole level once, hidden things included, from so high up that nothing is out of the picture. The
    /// graphics driver then builds its shaders and takes the models in now, behind the loading picture, and not in
    /// the middle of a wave when the first splash flies.
    /// </summary>
    private void Rehearse(Renderer renderer)
    {
        List<Node> hidden = [];
        Reveal(Scene.Root, hidden);
        Node high = Scene.AddCamera(ThreeNet.Camera.Perspective(2.4f, 1f, 30000f), new Vector3(0f, 4000f, 0f), makeActive: false);
        high.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2f);
        try
        {
            renderer.Render(Scene, high);
        }
        finally
        {
            high.Remove();
            foreach (Node node in hidden)
            {
                node.Visible = false;
            }
        }
    }

    private static void Reveal(Node node, List<Node> hidden)
    {
        if (!node.Visible)
        {
            node.Visible = true;
            hidden.Add(node);
        }

        foreach (Node child in node.Children)
        {
            Reveal(child, hidden);
        }
    }

    protected abstract void Follow(float dt, float simulated);

    protected abstract View Frame(CameraMode mode);

    protected abstract View Cinematic(int cut);

    /// <summary>Stays with one of the cinematic angles instead of going round them. For taking pictures.</summary>
    public void Hold(int cut) => (_cut, _held) = (cut, true);

    protected virtual void React(in GameEvent item)
    {
        switch (item.Kind)
        {
            case EventKind.Splash:
                Spray.Splash(item.Position, item.Strength * 2f);
                break;
            case EventKind.Hit:
                Spray.Splash(item.Position, 0.6f + item.Strength);
                Rig.Shake(0.35f + (0.5f * item.Strength));
                break;
            case EventKind.Land:
                Spray.Splash(item.Position, 1.2f + item.Strength);
                Rig.Shake(0.3f);
                break;
            case EventKind.Capsize or EventKind.Wipeout:
                Spray.Splash(item.Position, 2.6f);
                Rig.Shake(0.7f);
                break;
            case EventKind.Token or EventKind.Rescue or EventKind.Checkpoint or EventKind.CrewBack:
                Sparkle(item.Position, 14);
                break;
            case EventKind.Finish:
                Sparkle(item.Position + (Vector3.UnitY * 2f), 90);
                break;
        }
    }

    protected virtual void AfterCamera(float dt)
    {
    }

    protected void Sparkle(Vector3 at, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Spray.Emit(SprayKind.Spark, at, new Vector3(Spray.Jitter() * 3.2f, 2f + (Spray.Chance() * 4.5f), Spray.Jitter() * 3.2f), 0.07f + (Spray.Chance() * 0.06f), 0.8f + Spray.Chance(), 1f, 5f, 1.1f);
        }
    }

    private void Lightning(float dt)
    {
        if (!Air.Lightning)
        {
            return;
        }

        _nextFlash -= dt;
        if (_nextFlash <= 0f)
        {
            _nextFlash = 7f + (Spray.Chance() * 13f);
            _flash = 1f;
            Thunder?.Invoke(0.4f + (Spray.Chance() * 0.6f));
        }

        if (_flash > 0f)
        {
            _flash = MathF.Max(0f, _flash - (dt * 3.2f));
            // Two strokes, the second weaker.
            float light = _flash > 0.6f ? 1f : _flash is > 0.25f and < 0.45f ? 0.6f : 0f;
            Sun.Light = _sunLight with { Intensity = _sunLight.Intensity + (light * 7f), Color = Vector3.Lerp(_sunLight.Color, new Vector3(0.8f, 0.88f, 1f), light) };
        }
    }

    protected Node CraftNode(CraftSpec craft, PlayerLook look, float ghost = 0f) => Models.Craft(craft, look, ghost);

    protected Avatar Person(PlayerLook look, bool helmet, bool vest, bool lite, Node? parent = null)
    {
        Avatar person = new(Models, look, helmet, vest, lite, parent);
        person.SetShadows(Options.Quality.ShadowMap > 0);
        People.Add(person);
        return person;
    }

    public virtual void Dispose()
    {
        Scene.Dispose();
        GC.SuppressFinalize(this);
    }
}
