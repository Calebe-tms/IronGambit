using Godot;

namespace IronGambit;

/// <summary>Céu encoberto, luz fria e ar da vila, iguais em todas as telas de batalha.</summary>
public static class World
{
    public static void AddLighting(Node parent, float fogDensity = 0.0042f, float shadowDistance = 130, bool warm = false)
    {
        // Quente: sol baixo de fim de tarde, sombras longas e céu azulado preenchendo a sombra.
        var (sky, horizon, ambient) = warm
            ? (new Color("6f8fae"), new Color("c4c2b0"), 0.75f)
            : (new Color("8b96a0"), new Color("b4b8b6"), 0.9f);
        parent.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky
                {
                    SkyMaterial = new ProceduralSkyMaterial
                    {
                        SkyTopColor = sky, SkyHorizonColor = horizon,
                        GroundHorizonColor = new Color("9a9b95"), GroundBottomColor = new Color("55564f"),
                    },
                },
                AmbientLightEnergy = ambient,
                TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6, TonemapExposure = 0.95f,
                GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.02f, GlowHdrThreshold = 1.3f,
                SsaoEnabled = true, SsaoRadius = warm ? 1.8f : 1.2f, SsaoIntensity = warm ? 3.5f : 2.5f,
                FogEnabled = true, FogLightColor = new Color("9ea29c"), FogDensity = fogDensity, FogSkyAffect = 0.4f, FogSunScatter = 0.05f,
                AdjustmentEnabled = true, AdjustmentContrast = warm ? 1.1f : 1.06f, AdjustmentSaturation = warm ? 0.98f : 0.88f,
            },
        });
        parent.AddChild(new DirectionalLight3D
        {
            RotationDegrees = warm ? new Vector3(-34, -52, 0) : new Vector3(-38, -36, 0), LightColor = new Color(warm ? "ffe9c4" : "e8ebee"),
            LightEnergy = warm ? 2.1f : 1.5f, LightAngularDistance = warm ? 0.8f : 2.5f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = shadowDistance,
        });
    }
}
