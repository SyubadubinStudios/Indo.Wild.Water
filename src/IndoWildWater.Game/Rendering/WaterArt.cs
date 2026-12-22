using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Water;
using ThreeNet;
using ThreeNet.Effects;

namespace IndoWildWater.Game.Rendering;

/// <summary>The game's own foam and splashes, and what lies on the bottom of each water.</summary>
public static class WaterArt
{
    private const int Size = 512;
    private static readonly Lock Gate = new();
    private static byte[]? _detail;

    /// <summary>Ripples from a wind spectrum with foam drawn from life. Worked out once, shared by every arena.</summary>
    public static Texture Detail(Scene scene, IAssetSource assets, int anisotropy)
    {
        lock (Gate)
        {
            _detail ??= WaterDetail.Build(Size, PngFile.ReadGray(assets.Read("textures/foam.png"), out _, out _));
        }

        return WaterDetail.Create(scene, Size, _detail, anisotropy);
    }

    /// <summary>Sixteen splashes, see tools/textures.</summary>
    public static Texture Splashes(Scene scene, IAssetSource assets) => scene.LoadTexture(assets.Read("textures/splash.png"), srgb: false);

    /// <summary>The reef or the sand bar a wave breaks on, shallowest just in front of it.</summary>
    public static WaterFloor Floor(SurfShape spot, float crestZ)
    {
        const float rise = 0.075f;
        bool reef = spot.Reef < 2.5f;
        return WaterFloor.Reef with
        {
            Slope = new Vector2(0f, -rise),
            Depth = spot.Reef + (rise * (crestZ + (spot.Height * 2.5f))),
            Shallowest = spot.Reef,
            Rock = reef ? new Vector3(0.105f, 0.080f, 0.036f) : new Vector3(0.33f, 0.29f, 0.19f),
        };
    }

    /// <summary>Pebbles and stones under a river, as brown as the water is muddy.</summary>
    public static WaterFloor Bed(WaterLook look) => WaterFloor.Reef with
    {
        Sand = look is WaterLook.Mountain or WaterLook.Lake ? new Vector3(0.20f, 0.155f, 0.095f) : new Vector3(0.16f, 0.12f, 0.07f),
        Rock = new Vector3(0.105f, 0.085f, 0.060f),
    };
}
