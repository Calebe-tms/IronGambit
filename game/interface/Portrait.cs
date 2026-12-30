using Godot;

namespace IronGambit;

/// <summary>Retrato de um robô para o cartão de seleção, desenhado uma vez fora da tela.</summary>
public partial class Portrait(string id, TeamLook look, float radius) : SubViewport
{
    public override void _Ready()
    {
        Size = new Vector2I(220, 170);
        OwnWorld3D = true;
        TransparentBg = true;
        Msaa3D = Msaa.Msaa4X;
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.ClearColor,
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("aebfd8"), AmbientLightEnergy = 0.8f,
                TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6,
            },
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-45, 35, 0), LightEnergy = 1.6f });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-20, 200, 0), LightColor = new Color("9dbdff"), LightEnergy = 1 });
        var (view, swarm) = UnitModels.Create(this, id, look, Vector3.Back);
        view.Animate(Vector3.Zero, Vector3.Zero, Vector3.Back, 0.1f);
        swarm?.Flush();
        float height = view.CenterHeight, size = Mathf.Max(height, radius * 1.7f);
        var camera = new Camera3D { Fov = 30 };
        AddChild(camera);
        camera.Position = Vector3.Up * height + new Vector3(0.55f, 0.28f, 0.8f).Normalized() * size * 3.5f;
        camera.LookAt(Vector3.Up * height * 0.95f);
        RenderTargetUpdateMode = UpdateMode.Always;
        // Alguns quadros para as sombras e os materiais assentarem; depois a imagem fica parada.
        GetTree().CreateTimer(0.6).Timeout += () => RenderTargetUpdateMode = UpdateMode.Once;
    }
}
