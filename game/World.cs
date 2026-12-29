using Godot;

namespace IronGambit;

/// <summary>Céu e luz neutros, iguais em todas as telas de batalha.</summary>
public static class World
{
    public static void AddLighting(Node parent, float shadowDistance = 130)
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
                        SkyTopColor = new Color("2a3a55"), SkyHorizonColor = new Color("8ea0b8"),
                        GroundHorizonColor = new Color("5a6474"), GroundBottomColor = new Color("1c222c"),
                    },
                },
                AmbientLightEnergy = 1.0f,
                TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6,
                GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.02f, GlowHdrThreshold = 1.3f,
                SsaoEnabled = true, SsaoRadius = 1.5f, SsaoIntensity = 2.5f,
            },
        });
        parent.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-42, -42, 0), LightColor = new Color("fff0de"), LightEnergy = 1.8f, LightAngularDistance = 1,
            ShadowEnabled = true, DirectionalShadowMaxDistance = shadowDistance,
        });
    }
}
