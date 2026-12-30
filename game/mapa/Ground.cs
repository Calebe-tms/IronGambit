using Godot;

namespace IronGambit;

/// <summary>Chão liso com grade, sem mapa: os planetas e estações vêm depois.</summary>
public partial class Ground(float half) : MeshInstance3D
{
    public override void _Ready()
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/mapa/ground.gdshader") };
        material.SetShaderParameter("half_size", half);
        Mesh = new PlaneMesh { Size = Vector2.One * (half * 2 + 600) };
        MaterialOverride = material;
    }
}
