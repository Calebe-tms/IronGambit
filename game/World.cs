using Godot;

namespace IronGambit;

/// <summary>Céu, luz e ar de cada cenário: o deserto do cerco e a vila da arena.</summary>
public static class World
{
    public static void AddLighting(Node parent, float fogDensity = 0.0035f)
    {
        parent.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky
                {
                    SkyMaterial = new PanoramaSkyMaterial { Panorama = GD.Load<Texture2D>("res://assets/polyhaven/goegap_road.hdr") },
                },
                AmbientLightEnergy = 0.55f,
                TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6, TonemapExposure = 0.95f,
                GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.02f, GlowHdrThreshold = 1.3f,
                SsaoEnabled = true, SsaoRadius = 1.8f, SsaoIntensity = 3.2f,
                FogEnabled = true, FogLightColor = new Color("b98f6e"), FogDensity = fogDensity, FogSkyAffect = 0.4f, FogSunScatter = 0.25f,
                AdjustmentEnabled = true, AdjustmentContrast = 1.12f, AdjustmentSaturation = 0.86f,
            },
        });
        parent.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-34, -36, 0), LightColor = new Color("ffd9ad"), LightEnergy = 2.9f, LightAngularDistance = 0.6f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 220,
        });
    }

    /// <summary>Céu encoberto, com luz fria e suave.</summary>
    public static void AddTownLighting(Node parent)
    {
        parent.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky
                {
                    SkyMaterial = new ProceduralSkyMaterial
                    {
                        SkyTopColor = new Color("8b96a0"), SkyHorizonColor = new Color("b4b8b6"),
                        GroundHorizonColor = new Color("9a9b95"), GroundBottomColor = new Color("55564f"),
                    },
                },
                AmbientLightEnergy = 0.9f,
                TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6, TonemapExposure = 0.95f,
                GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.02f, GlowHdrThreshold = 1.3f,
                SsaoEnabled = true, SsaoRadius = 1.2f, SsaoIntensity = 2.5f,
                FogEnabled = true, FogLightColor = new Color("9ea29c"), FogDensity = 0.0042f, FogSkyAffect = 0.4f, FogSunScatter = 0.05f,
                AdjustmentEnabled = true, AdjustmentContrast = 1.06f, AdjustmentSaturation = 0.88f,
            },
        });
        parent.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-38, -36, 0), LightColor = new Color("e8ebee"), LightEnergy = 1.5f, LightAngularDistance = 2.5f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 130,
        });
    }
}
