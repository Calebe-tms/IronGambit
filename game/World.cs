using Godot;

namespace IronGambit;

/// <summary>Céu, luz e ar do deserto, iguais em todas as telas de batalha.</summary>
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
}
