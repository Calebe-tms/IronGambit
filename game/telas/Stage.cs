using Godot;

namespace IronGambit;

/// <summary>O palco do Lab: luz de estúdio e chão que desliza. Serve aos bonecos e aos assets.</summary>
public partial class Stage : Node3D
{
    private static readonly Color Background = new("20262f");
    public static readonly Color Accent = new("3f8cff");
    private readonly ShaderMaterial _floor = new() { Shader = GD.Load<Shader>("res://game/telas/stage.gdshader") };

    public Stage()
    {
        var air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Background,
            Sky = new Sky { SkyMaterial = new PanoramaSkyMaterial { Panorama = GD.Load<Texture2D>("res://assets/texturas/goegap_road.hdr") } },
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("aebfd8"), AmbientLightEnergy = 0.45f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6,
            GlowEnabled = true, GlowIntensity = 0.6f, GlowBloom = 0.02f, GlowHdrThreshold = 1.3f,
            SsaoEnabled = true, SsaoRadius = 0.8f, SsaoIntensity = 2,
        };
        AddChild(new WorldEnvironment { Environment = air });
        AddChild(new LightFinish(air, 0.3f));
        // Luz principal, preenchimento frio e contraluz que recorta a silhueta.
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-48, 40, 0), LightColor = new Color("fff1de"), LightEnergy = 1.5f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 24, LightAngularDistance = 0.6f, ShadowBias = 0.06f, ShadowNormalBias = 3,
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-15, -60, 0), LightColor = new Color("9dbdff"), LightEnergy = 0.5f });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 190, 0), LightColor = new Color("cfe0ff"), LightEnergy = 1.1f });
        _floor.SetShaderParameter("background", Background);
        _floor.SetShaderParameter("accent", Accent);
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(160, 160) }, MaterialOverride = _floor });
    }

    public float Radius { set => _floor.SetShaderParameter("radius", value); }
    public float Walked { set => _floor.SetShaderParameter("walked", value); }

    /// <summary>A caixa que envolve tudo o que se vê de um objeto, no espaço dele.</summary>
    public static Aabb Measure(Node3D root)
    {
        Aabb? box = null;
        var back = root.GlobalTransform.AffineInverse();
        foreach (var node in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)node;
            if (mesh.Mesh == null || !mesh.IsVisibleInTree()) continue;
            var part = back * mesh.GlobalTransform * mesh.GetAabb();
            box = box is { } known ? known.Merge(part) : part;
        }
        return box ?? new Aabb();
    }
}
