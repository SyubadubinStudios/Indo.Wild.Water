using System.Numerics;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Water;
using ThreeNet;
using ThreeNet.Effects;

namespace IndoWildWater.Game.Rendering;

/// <summary>Light, air and water colour of one run: everything the time of day and the weather decide.</summary>
public sealed record Atmosphere
{
    public SkyRecipe Sky { get; init; } = SkyRecipe.Tropical;

    public Vector3 SunColor { get; init; } = Vector3.One;

    public float SunIntensity { get; init; } = 3.4f;

    public Vector3 AmbientColor { get; init; } = new(0.55f, 0.68f, 0.9f);

    public float AmbientIntensity { get; init; } = 0.22f;

    public float SkyLight { get; init; } = 1f;

    public Vector3 FogColor { get; init; } = new(0.62f, 0.74f, 0.84f);

    public float FogDensity { get; init; } = 0.0011f;

    public float Exposure { get; init; } = 1f;

    public float Saturation { get; init; } = 1.08f;

    public float Contrast { get; init; } = 1.04f;

    public float Bloom { get; init; } = 0.3f;

    /// <summary>0..1.</summary>
    public float Rain { get; init; }

    /// <summary>How hard plants lean, 0..2.</summary>
    public float Wind { get; init; } = 0.6f;

    public bool Lightning { get; init; }

    /// <summary>How brightly windows and lamps burn.</summary>
    public float Lamps { get; init; }

    public bool Fireflies { get; init; }

    /// <summary>
    /// False over the sea. Ambient occlusion works from the depth in the picture, takes the open mouth of a barrel for a
    /// closed cave and paints it black.
    /// </summary>
    public bool Occlusion { get; init; } = true;

    public static Atmosphere For(TimeOfDay time, Weather weather, ArenaDefinition arena)
    {
        Atmosphere air = time switch
        {
            TimeOfDay.Dawn => new Atmosphere
            {
                Sky = SkyRecipe.Tropical with
                {
                    SunDirection = Vector3.Normalize(new Vector3(0.62f, 0.26f, -0.60f)),
                    Zenith = new Vector3(0.10f, 0.19f, 0.42f),
                    Horizon = new Vector3(0.96f, 0.66f, 0.50f),
                    SunGlow = new Vector3(1.5f, 0.82f, 0.46f),
                    CloudLight = new Vector3(1.30f, 0.98f, 0.86f),
                    CloudShade = new Vector3(0.46f, 0.42f, 0.52f),
                    Coverage = 0.40f,
                },
                SunColor = new Vector3(1f, 0.78f, 0.56f), SunIntensity = 2.7f,
                AmbientColor = new Vector3(0.62f, 0.62f, 0.80f), AmbientIntensity = 0.24f,
                FogColor = new Vector3(0.80f, 0.68f, 0.62f), FogDensity = 0.0024f, Exposure = 1.06f, Bloom = 0.4f, Lamps = 0.8f,
            },
            TimeOfDay.Sunset => new Atmosphere
            {
                Sky = SkyRecipe.Tropical with
                {
                    SunDirection = Vector3.Normalize(new Vector3(0.80f, 0.17f, -0.58f)),
                    Zenith = new Vector3(0.10f, 0.12f, 0.34f),
                    Horizon = new Vector3(1.18f, 0.50f, 0.24f),
                    SunGlow = new Vector3(1.6f, 0.66f, 0.24f),
                    CloudLight = new Vector3(1.45f, 0.74f, 0.46f),
                    CloudShade = new Vector3(0.38f, 0.25f, 0.38f),
                    Coverage = 0.47f,
                },
                SunColor = new Vector3(1f, 0.62f, 0.34f), SunIntensity = 3.0f,
                AmbientColor = new Vector3(0.62f, 0.52f, 0.72f), AmbientIntensity = 0.26f,
                FogColor = new Vector3(0.86f, 0.50f, 0.34f), FogDensity = 0.0018f, Exposure = 1.04f, Bloom = 0.5f, Lamps = 1.2f, Saturation = 1.12f,
            },
            TimeOfDay.Night => new Atmosphere
            {
                Sky = SkyRecipe.Tropical with
                {
                    SunDirection = Vector3.Normalize(new Vector3(0.45f, 0.62f, -0.55f)),
                    Zenith = new Vector3(0.012f, 0.022f, 0.062f),
                    Horizon = new Vector3(0.060f, 0.100f, 0.170f),
                    SunGlow = new Vector3(0.24f, 0.30f, 0.40f),
                    Ground = new Vector3(0.015f, 0.025f, 0.04f),
                    CloudLight = new Vector3(0.20f, 0.24f, 0.32f),
                    CloudShade = new Vector3(0.035f, 0.045f, 0.075f),
                    Coverage = 0.36f, Stars = 1f,
                },
                SunColor = new Vector3(0.62f, 0.75f, 1f), SunIntensity = 1.15f,
                AmbientColor = new Vector3(0.36f, 0.48f, 0.80f), AmbientIntensity = 0.16f,
                FogColor = new Vector3(0.045f, 0.075f, 0.13f), FogDensity = 0.0026f, Exposure = 1.35f, Bloom = 0.7f, Lamps = 3.4f, Fireflies = !arena.IsSurf,
            },
            _ => new Atmosphere(),
        };

        bool night = time == TimeOfDay.Night;
        float dim = night ? 0.25f : 1f;
        air = weather switch
        {
            Weather.Cloudy => air with
            {
                Sky = air.Sky with { Coverage = 0.62f, Softness = 0.30f, Horizon = Vector3.Lerp(air.Sky.Horizon, new Vector3(0.66f, 0.70f, 0.74f) * dim, 0.35f) },
                SunIntensity = air.SunIntensity * 0.72f, AmbientIntensity = air.AmbientIntensity * 1.2f, FogDensity = air.FogDensity * 1.35f, Wind = 0.8f,
            },
            Weather.Rain => air with
            {
                Sky = Overcast(air.Sky, new Vector3(0.34f, 0.40f, 0.46f) * dim, 0.86f),
                SunIntensity = air.SunIntensity * 0.34f, SunColor = Vector3.Lerp(air.SunColor, new Vector3(0.82f, 0.90f, 1f), 0.7f),
                AmbientIntensity = air.AmbientIntensity * 1.5f, FogColor = new Vector3(0.40f, 0.46f, 0.50f) * dim, FogDensity = 0.0055f, Rain = 0.75f, Wind = 1.1f, Saturation = 0.98f, Lamps = MathF.Max(air.Lamps, 1.4f), Fireflies = false,
            },
            Weather.Storm => air with
            {
                Sky = Overcast(air.Sky, new Vector3(0.19f, 0.23f, 0.29f) * dim, 0.94f),
                SunIntensity = air.SunIntensity * 0.30f, SunColor = Vector3.Lerp(air.SunColor, new Vector3(0.78f, 0.88f, 1f), 0.7f),
                AmbientIntensity = air.AmbientIntensity * 1.35f, FogColor = new Vector3(0.25f, 0.30f, 0.35f) * dim, FogDensity = 0.0062f, Rain = 1f, Wind = 1.9f, Lightning = true, Saturation = 0.94f, Contrast = 1.08f, Exposure = air.Exposure * 1.12f, Lamps = MathF.Max(air.Lamps, 1.8f), Fireflies = false,
            },
            Weather.Fog => air with
            {
                Sky = Overcast(air.Sky, Vector3.Lerp(air.Sky.Horizon, new Vector3(0.62f, 0.66f, 0.66f) * dim, 0.6f), 0.55f),
                SunIntensity = air.SunIntensity * 0.62f, FogColor = Vector3.Lerp(air.FogColor, new Vector3(0.62f, 0.66f, 0.64f) * dim, 0.6f), FogDensity = 0.0125f, Wind = 0.25f,
            },
            _ => air,
        };

        air = air with { Occlusion = !arena.IsSurf };
        return arena.Scenery switch
        {
            Scenery.Fantasy => air with
            {
                Sky = air.Sky with { Zenith = new Vector3(0.11f, 0.05f, 0.34f), Horizon = new Vector3(1.10f, 0.42f, 0.52f), CloudShade = new Vector3(0.34f, 0.18f, 0.44f), Stars = 0.6f },
                FogColor = new Vector3(0.74f, 0.36f, 0.50f), Saturation = 1.2f,
            },
            Scenery.City or Scenery.FloodedCity => air with { FogColor = Vector3.Lerp(air.FogColor, new Vector3(0.62f, 0.56f, 0.46f) * dim, 0.35f), FogDensity = air.FogDensity * 1.5f },
            _ => air,
        };
    }

    private static SkyRecipe Overcast(SkyRecipe sky, Vector3 gray, float cover) => sky with
    {
        Zenith = Vector3.Lerp(sky.Zenith, gray * 0.8f, 0.8f),
        Horizon = Vector3.Lerp(sky.Horizon, gray * 1.35f, 0.8f),
        SunGlow = sky.SunGlow * 0.22f,
        CloudLight = gray * 1.5f,
        CloudShade = gray * 0.62f,
        Coverage = cover,
        Softness = 0.42f,
        Stars = 0f,
    };

    /// <summary>The colour of the water of an arena in this light.</summary>
    public static OpenWaterStyle WaterOf(WaterLook look, Weather weather, TimeOfDay time)
    {
        OpenWaterStyle style = look switch
        {
            WaterLook.Tropical => OpenWaterStyle.TropicalSea,
            WaterLook.DeepBlue => OpenWaterStyle.TropicalSea with { DeepColor = new Vector3(0.003f, 0.030f, 0.085f), ShallowColor = new Vector3(0.030f, 0.27f, 0.40f), Clarity = 0.8f },
            WaterLook.Mountain => OpenWaterStyle.MountainRiver with { DeepColor = new Vector3(0.016f, 0.058f, 0.044f), ShallowColor = new Vector3(0.105f, 0.225f, 0.160f), Foam = 1.2f },
            WaterLook.Muddy => OpenWaterStyle.MuddyRiver,
            WaterLook.Black => OpenWaterStyle.BlackWater,
            WaterLook.Canal => OpenWaterStyle.MuddyRiver with { DeepColor = new Vector3(0.030f, 0.040f, 0.030f), ShallowColor = new Vector3(0.13f, 0.15f, 0.10f), Clarity = 0.15f, FilmColor = new Vector3(0.16f, 0.15f, 0.10f), Film = 0.25f },
            WaterLook.Lake => OpenWaterStyle.MountainRiver with { DeepColor = new Vector3(0.006f, 0.060f, 0.085f), ShallowColor = new Vector3(0.04f, 0.27f, 0.29f), Clarity = 0.85f, Foam = 0.55f, Ripples = 1.1f },
            _ => OpenWaterStyle.TropicalSea with { DeepColor = new Vector3(0.004f, 0.050f, 0.110f), ShallowColor = new Vector3(0.05f, 0.46f, 0.52f), Clarity = 1f },
        };
        float light = time == TimeOfDay.Night ? 0.40f : weather is Weather.Storm or Weather.Rain ? 0.72f : 1f;
        return style with { DeepColor = style.DeepColor * light, ShallowColor = style.ShallowColor * light };
    }

    /// <summary>Puts sky, fog and lights into a scene. Returns the sun.</summary>
    public Node Apply(Scene scene, int skyWidth, bool shadows)
    {
        SkyBaker.Apply(scene, Sky, skyWidth, SkyLight);
        scene.Environment = scene.Environment with
        {
            AmbientColor = AmbientColor,
            AmbientIntensity = AmbientIntensity,
            FogColor = FogColor,
            FogDensity = FogDensity,
            FogStart = 25f,
            FogEnd = 5000f,
        };
        Node sun = scene.AddLight(
            Light.Directional(SunColor, SunIntensity) with { CastShadow = shadows, ShadowNormalBias = 2f, ShadowStrength = 0.85f }, name: "sun");
        sun.Position = Sky.SunDirection * 100f;
        sun.LookAt(Vector3.Zero);
        return sun;
    }
}
