using Godot;

namespace IronGambit;

/// <summary>Céu encoberto, luz fria e ar da vila, iguais em todas as telas de batalha.</summary>
public static class World
{
    public static void AddLighting(Node parent, float fogDensity = 0.0042f, float shadowDistance = 130)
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
                FogEnabled = true, FogLightColor = new Color("9ea29c"), FogDensity = fogDensity, FogSkyAffect = 0.4f, FogSunScatter = 0.05f,
                AdjustmentEnabled = true, AdjustmentContrast = 1.06f, AdjustmentSaturation = 0.88f,
            },
        });
        parent.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-38, -36, 0), LightColor = new Color("e8ebee"), LightEnergy = 1.5f, LightAngularDistance = 2.5f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = shadowDistance,
        });
    }
}
