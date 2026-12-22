using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Profile;
using IndoWildWater.Core.Water;
using IndoWildWater.Game.Actors;
using IndoWildWater.Game.Rendering;
using ThreeNet;
using ThreeNet.Effects;

namespace IndoWildWater.Game;

/// <summary>
/// A jetty in a quiet bay, for the screens where somebody is dressed or a boat is chosen.
/// The person or the boat stands to one side of the picture, so a panel fits beside it.
/// </summary>
public sealed class Showroom : IDisposable
{
    private const float Deck = 0.62f;
    private readonly ModelLibrary _models;
    private readonly OceanSurface _ocean;
    private readonly Dictionary<string, Node> _crafts = [];
    private Avatar? _person;
    private PlayerLook _look = PlayerLook.Bima;
    private CraftSpec? _craft;
    private string _craftKey = "";
    private bool _vest;
    private bool _helmet;
    private float _clock;
    private float _turn;
    private float _hello = 1f;
    private bool _gpu;
    private Vector3 _eye;
    private Vector3 _target;
    private bool _placed;

    public Showroom(IAssetSource assets, Quality quality)
    {
        ArenaDefinition bay = ArenaCatalog.Get("kuta");
        Atmosphere day = Atmosphere.For(TimeOfDay.Day, Weather.Clear, bay);
        // The sun stands behind the camera here, not over the sea: this is a place to look at faces.
        Air = day with { Sky = day.Sky with { SunDirection = Vector3.Normalize(new Vector3(-0.42f, 0.62f, 0.72f)) } };
        Scene = new Scene();
        _ = Air.Apply(Scene, Math.Min(quality.SkyWidth, 2048), quality.ShadowMap > 0);
        _models = new ModelLibrary(Scene, assets, new Palette(assets), Air, quality) { WaterLevel = 0f };
        _models.Refresh();
        OceanWaves sea = OceanWaves.FromWind(new Vector2(0.3f, 1f), 0.10f, 18f, new Vector2(1f, 0.4f), 3.5f, 5);
        _ocean = new OceanSurface(Scene, sea, 900f, quality.OceanSegments, quality.InteractionCells, WaterArt.Detail(Scene, assets, quality.Anisotropy), quality.Lean)
        {
            Style = Atmosphere.WaterOf(WaterLook.Tropical, Weather.Clear, TimeOfDay.Day), BottomDepth = 3f,
        };
        _models.Place("landing", new Vector3(0f, 0f, 0f), 0f);
        _models.Place("jukung", new Vector3(-15f, 0f, -26f), 0.7f);
        _models.Place("fishingboat", new Vector3(26f, -0.3f, -48f), 2.2f);
        Camera = Scene.AddCamera(ThreeNet.Camera.Perspective(34f * MathF.PI / 180f, 0.1f, 4000f));
    }

    public Scene Scene { get; }

    public Node Camera { get; }

    public Atmosphere Air { get; }

    /// <summary>Extra turn of the person or boat, driven by dragging.</summary>
    public float Turn { get; set; }

    /// <summary>Where the subject stands in the picture: 0 in the middle, 1 at the right edge.</summary>
    public float Aside { get; set; } = 0.42f;

    /// <summary>How near the camera is to the face: 0 shows the whole person, 1 a portrait.</summary>
    public float Near { get; set; }

    /// <summary>Puts somebody on the jetty.</summary>
    public void Show(PlayerLook look, bool helmet = false, bool vest = false)
    {
        if (_person is null || _person.Look.Female != look.Female)
        {
            _person?.Node.Remove();
            _person = new Avatar(_models, look, helmet, vest);
            _person.SetShadows(true);
            if (_gpu)
            {
                _person.UseGpuSkinning();
            }

            _hello = 1f;
        }

        _person.Dress(look, helmet, vest);
        _person.Node.Visible = true;
        (_look, _helmet, _vest) = (look, helmet, vest);
        Hide();
        _craft = null;
        _placed &= _craftKey.Length == 0;
        _craftKey = "";
    }

    /// <summary>Puts a boat or a board beside the jetty, in the player's colours.</summary>
    public void Show(CraftSpec craft, PlayerLook look)
    {
        string key = $"{craft.Id}|{look.Vest}|{look.Top}";
        if (key == _craftKey)
        {
            return;
        }

        Hide();
        if (_person is not null)
        {
            _person.Node.Visible = false;
        }

        if (!_crafts.TryGetValue(key, out Node? node))
        {
            _crafts[key] = node = _models.Craft(craft, look);
        }

        node.Visible = true;
        _placed &= _craftKey.Length > 0;
        (_craft, _craftKey, _look) = (craft, key, look);
    }

    private void Hide()
    {
        foreach (Node node in _crafts.Values)
        {
            node.Visible = false;
        }
    }

    public void Attach(Renderer renderer)
    {
        _gpu = renderer.SupportsCompute;
        if (_gpu)
        {
            _person?.UseGpuSkinning();
        }
    }

    public void Update(float dt, float aspect)
    {
        _clock += dt;
        _turn += (Turn - _turn) * MathF.Min(dt * 8f, 1f);
        _hello = MathF.Max(0f, _hello - (dt * 0.45f));
        Vector3 eye, target;
        if (_craft is { } craft && _crafts.TryGetValue(_craftKey, out Node? node))
        {
            float size = MathF.Max(craft.Length, 1.4f);
            Vector3 at = new(0f, 0f, 2.4f + (size * 0.35f));
            float level = _ocean.Waves.HeightAt(at.X, at.Z);
            node.SetTransform(
                at with { Y = level + 0.10f + (MathF.Sin(_clock * 1.3f) * 0.03f) },
                Quaternion.CreateFromYawPitchRoll(0.9f + _turn + (_clock * 0.22f), MathF.Sin(_clock * 1.1f) * 0.03f, MathF.Sin(_clock * 0.9f) * 0.04f),
                Vector3.One);
            target = at + new Vector3(0f, 0.25f, 0f);
            eye = target + new Vector3(0f, size * 0.85f, size * 2.0f + 1.4f);
        }
        else
        {
            float height = 1.72f * _look.Height;
            if (_person is { } person)
            {
                person.Node.SetTransform(new Vector3(0f, Deck, 0.35f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.25f + _turn), person.Node.Scale);
                person.Ease(Poses.Stand(person.Body, MathF.Min(_hello * 2.2f, 1f), _clock), 7f, dt);
            }

            target = new Vector3(0f, Deck + (height * float.Lerp(0.54f, 0.90f, Near)), 0.35f);
            eye = target + new Vector3(0f, float.Lerp(0.35f, 0.04f, Near), float.Lerp(4.3f, 1.35f, Near));
        }

        // Sliding the view sideways, not turning it, keeps the horizon and the proportions.
        float reach = Vector3.Distance(eye, target) * MathF.Tan(17f * MathF.PI / 180f) * aspect;
        Vector3 shift = new(-reach * Aside, 0f, 0f);
        float ease = _placed ? 1f - MathF.Exp(-dt * 5f) : 1f;
        _placed = true;
        _eye = Vector3.Lerp(_eye, eye + shift, ease);
        _target = Vector3.Lerp(_target, target + shift, ease);
        Camera.Position = _eye;
        Camera.LookAt(_target);
        _ocean.Update(dt, _eye, _target);
        Scene.UpdateAnimations(dt);
    }

    public void Dispose() => Scene.Dispose();
}
