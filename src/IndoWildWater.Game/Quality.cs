using IndoWildWater.Core.Profile;
using ThreeNet;

namespace IndoWildWater.Game;

/// <summary>What a quality level costs. Everything that scales with the machine is here.</summary>
public sealed record Quality
{
    public required QualityLevel Level { get; init; }

    /// <summary>Lines the 3D picture is drawn with at most, whatever the window is.</summary>
    public int MaxLines { get; init; }

    public float RenderScale { get; init; } = 1f;

    /// <summary>The scale adaptive resolution may fall to.</summary>
    public float MinScale { get; init; } = 0.5f;

    public int Msaa { get; init; } = 1;

    public bool Fxaa { get; init; }

    public int ShadowMap { get; init; }

    public int Cascades { get; init; } = 1;

    public float ShadowDistance { get; init; } = 40f;

    public bool Bloom { get; init; }

    public bool Ssao { get; init; }

    public bool MotionBlur { get; init; }

    public int OceanSegments { get; init; } = 96;

    public int WaveColumns { get; init; } = 96;

    public int WaveSlices { get; init; } = 32;

    public int RiverSubdivision { get; init; } = 1;

    public int InteractionCells { get; init; } = 64;

    /// <summary>How sharp ripples and foam stay at a glancing angle. Water reads its texture a dozen times per pixel.</summary>
    public int Anisotropy { get; init; } = 1;

    public int SkyWidth { get; init; } = 1024;

    /// <summary>How much of the scatter is planted, 0..1.</summary>
    public float Density { get; init; } = 0.5f;

    /// <summary>How far plants and houses are drawn, in metres.</summary>
    public float DrawDistance { get; init; } = 180f;

    public int Particles { get; init; } = 500;

    public int RainStreaks { get; init; } = 700;

    /// <summary>Fewer layers of ripples and foam, and light without highlights on what is not shiny anyway.</summary>
    public bool Lean { get; init; }

    /// <summary>Procedural grain in the rock and ground shaders.</summary>
    public float Detail { get; init; } = 0.5f;

    /// <summary>
    /// The level to start a new player on, from the name of the graphics card. A guess on the careful side:
    /// a smooth first run matters more than a pretty one, and the settings are two clicks away.
    /// </summary>
    public static QualityLevel Suggest(string? adapter, bool phone)
    {
        string name = (adapter ?? "").ToUpperInvariant();
        bool Has(params ReadOnlySpan<string> parts)
        {
            foreach (string part in parts)
            {
                if (name.Contains(part, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        if (phone || Has("LLVMPIPE", "SWIFTSHADER", "BASIC RENDER", "SOFTWARE", "ADRENO", "MALI", "POWERVR"))
        {
            return QualityLevel.Low;
        }

        if (Has("INTEL") && !Has("ARC"))
        {
            return Has("XE", "IRIS") ? QualityLevel.Medium : QualityLevel.Low;
        }

        return Has("RTX", "RADEON RX 6", "RADEON RX 7", "RADEON RX 9", "ARC(TM) A7", "ARC(TM) B") || (Has("APPLE M") && Has("PRO", "MAX", "ULTRA"))
            ? QualityLevel.High
            : QualityLevel.Medium;
    }

    public static Quality Of(QualityLevel level) => level switch
    {
        QualityLevel.Low => new Quality
        {
            Level = level, MaxLines = 720, RenderScale = 0.75f, MinScale = 0.45f, Fxaa = false, ShadowMap = 0,
            OceanSegments = 88, WaveColumns = 84, WaveSlices = 30, Density = 0.42f, DrawDistance = 150f, Particles = 420, RainStreaks = 500, Detail = 0f, Lean = true,
        },
        QualityLevel.Medium => new Quality
        {
            Level = level, MaxLines = 1080, RenderScale = 0.85f, MinScale = 0.5f, Fxaa = true, ShadowMap = 1024, Cascades = 1, ShadowDistance = 38f, Bloom = true,
            OceanSegments = 128, WaveColumns = 120, WaveSlices = 38, RiverSubdivision = 2, InteractionCells = 96, Anisotropy = 4, SkyWidth = 2048, Density = 0.7f, DrawDistance = 230f,
            Particles = 900, RainStreaks = 1200, Detail = 0.6f,
        },
        QualityLevel.High => new Quality
        {
            Level = level, MaxLines = 1440, RenderScale = 1f, MinScale = 0.6f, Msaa = 4, ShadowMap = 2048, Cascades = 3, ShadowDistance = 90f, Bloom = true,
            OceanSegments = 192, WaveColumns = 180, WaveSlices = 48, RiverSubdivision = 3, InteractionCells = 128, Anisotropy = 8, SkyWidth = 2048, Density = 1f, DrawDistance = 340f,
            Particles = 1800, RainStreaks = 2600, Detail = 1f,
        },
        _ => new Quality
        {
            Level = level, MaxLines = 2160, RenderScale = 1f, MinScale = 0.6f, Msaa = 4, ShadowMap = 4096, Cascades = 4, ShadowDistance = 140f, Bloom = true, Ssao = true, MotionBlur = true,
            OceanSegments = 256, WaveColumns = 240, WaveSlices = 60, RiverSubdivision = 4, InteractionCells = 160, Anisotropy = 8, SkyWidth = 4096, Density = 1f, DrawDistance = 480f,
            Particles = 3200, RainStreaks = 4500, Detail = 1f,
        },
    };

    /// <summary>The renderer settings for this level in a given atmosphere.</summary>
    public RendererOptions Renderer(Rendering.Atmosphere? air) => RendererOptions.Default with
    {
        VSync = false,
        MsaaSamples = Msaa,
        Fxaa = Fxaa,
        Shadows = ShadowMap > 0,
        ShadowMapSize = Math.Max(ShadowMap, 256),
        ShadowCascades = Cascades,
        ShadowDistance = ShadowDistance,
        ShadowSoftness = Level >= QualityLevel.High ? 2 : 1,
        Bloom = Bloom,
        BloomIntensity = air?.Bloom ?? 0.35f,
        BloomThreshold = 1.1f,
        Ssao = Ssao && (air?.Occlusion ?? true),
        MotionBlur = MotionBlur,
        MotionBlurStrength = 0.35f,
        Exposure = air?.Exposure ?? 1f,
        ToneMapping = ToneMapping.Aces,
        Vignette = 0.22f,
        Saturation = air?.Saturation ?? 1.06f,
        Contrast = air?.Contrast ?? 1.04f,
    };
}
