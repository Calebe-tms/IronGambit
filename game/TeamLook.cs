using Godot;

namespace IronGambit;

/// <summary>Cor e materiais de um time.</summary>
public sealed class TeamLook(Color color)
{
    public Color Color { get; } = color;
    /// <summary>Balas do enxame; brilho na cor do time.</summary>
    public StandardMaterial3D Tracer { get; } = Emissive(color, 4);
    /// <summary>Mísseis dos gigantes.</summary>
    public StandardMaterial3D Shell { get; } = Emissive(new Color("ff8a35"), 5);

    private static StandardMaterial3D Emissive(Color color, float energy) => new()
    {
        AlbedoColor = Colors.Black, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = energy,
    };

    /// <summary>Troca o material de um modelo por um shader que repinta com a cor do time.</summary>
    public ShaderMaterial Repaint(string shader, Material source)
    {
        var original = (BaseMaterial3D)source;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/{shader}.gdshader") };
        material.SetShaderParameter("team", Color);
        material.SetShaderParameter("albedo_map", original.AlbedoTexture);
        material.SetShaderParameter("normal_map", original.NormalTexture);
        material.SetShaderParameter("orm_map", original.MetallicTexture);
        if (original.EmissionTexture is { } emission) material.SetShaderParameter("emission_map", emission);
        return material;
    }
}
