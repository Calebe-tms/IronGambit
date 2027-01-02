using Godot;

namespace IronGambit;

/// <summary>Cor e materiais de um time.</summary>
public sealed class TeamLook(Color color)
{
    public Color Color { get; } = color;
    /// <summary>Balas; brilho na cor do time.</summary>
    public StandardMaterial3D Tracer { get; } = Emissive(color, 4);
    /// <summary>Tiros pesados.</summary>
    public StandardMaterial3D Shell { get; } = Emissive(new Color("ff8a35"), 5);
    /// <summary>O clarão na boca da arma.</summary>
    public Color Flash(bool heavy) => heavy ? new Color("ffa050") : Color.Lightened(0.3f);

    /// <summary>Pintura dos prédios de cenário.</summary>
    public ShaderMaterial Structure { get; } = StructurePaint(color);

    /// <summary>Vorrak: verde-oliva e grafite, luzes vermelhas. O time se vê pelas luzes e pelo símbolo.</summary>
    public ShaderMaterial Vorrak => _vorrak ??= VorrakPaint();
    private ShaderMaterial? _vorrak;

    private static ShaderMaterial VorrakPaint()
    {
        var material = StructurePaint(new Color("2c302b"));
        material.SetShaderParameter("plate", new Color("4b4f40"));
        material.SetShaderParameter("lamp", new Color("ff0500"));
        material.SetShaderParameter("matte", 1f);
        return material;
    }

    private static ShaderMaterial StructurePaint(Color color)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/mapa/pintura.gdshader") };
        material.SetShaderParameter("team", color);
        material.SetShaderParameter("albedo_map", GD.Load<Texture2D>("res://assets/texturas/green_metal_rust_diffuse.jpg"));
        material.SetShaderParameter("normal_map", GD.Load<Texture2D>("res://assets/texturas/green_metal_rust_nor_gl.jpg"));
        material.SetShaderParameter("arm_map", GD.Load<Texture2D>("res://assets/texturas/green_metal_rust_arm.jpg"));
        material.SetShaderParameter("grime_map", GD.Load<Texture2D>("res://assets/texturas/rock_face_03_diffuse.jpg"));
        material.SetShaderParameter("team_fade", 0f);
        return material;
    }

    private static StandardMaterial3D Emissive(Color color, float energy) => new()
    {
        AlbedoColor = Colors.Black, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = energy,
    };

}
