using System.Collections.Generic;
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

    /// <summary>Pintura das aranhas.</summary>
    public ShaderMaterial Spider { get; } = SpiderPaint(color);

    /// <summary>A mesma pintura nas construções, que mantêm o grafite mesmo vistas de longe.</summary>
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
        var material = SpiderPaint(color);
        material.SetShaderParameter("team_fade", 0f);
        return material;
    }

    private static ShaderMaterial SpiderPaint(Color color)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/unidades/spider.gdshader") };
        material.SetShaderParameter("team", color);
        material.SetShaderParameter("albedo_map", GD.Load<Texture2D>("res://assets/texturas/green_metal_rust_diffuse.jpg"));
        material.SetShaderParameter("normal_map", GD.Load<Texture2D>("res://assets/texturas/green_metal_rust_nor_gl.jpg"));
        material.SetShaderParameter("arm_map", GD.Load<Texture2D>("res://assets/texturas/green_metal_rust_arm.jpg"));
        material.SetShaderParameter("grime_map", GD.Load<Texture2D>("res://assets/texturas/rock_face_03_diffuse.jpg"));
        return material;
    }

    private readonly Dictionary<string, ShaderMaterial> _armor = [];
    private readonly Dictionary<string, ShaderMaterial> _livery = [];

    /// <summary>Pintura do Bastião; o nome vem do material feito no Blender.</summary>
    public ShaderMaterial Armor(string part)
    {
        if (_armor.TryGetValue(part, out var material)) return material;
        return _armor[part] = part switch
        {
            "paint" => Painted(Color.Darkened(0.12f), 0.2f, 0.48f),
            "armor" => Painted(new Color("3a3d42"), 0.55f, 0.5f),
            "metal" => Painted(new Color("65635f"), 0.85f, 0.36f),
            _ => Painted(new Color("ffb347"), 0, 0.4f, glow: 1.8f),
        };
    }

    /// <summary>Preto e mostarda foscos da Tarântula; o time aparece nas luzes e em poucas faixas.</summary>
    public ShaderMaterial Livery(string part)
    {
        if (_livery.TryGetValue(part, out var material)) return material;
        return _livery[part] = part switch
        {
            "paint" => Painted(new Color("8c6a22"), 0, 0.86f, specular: 0.15f, grime: 1),
            "armor" => Painted(new Color("1a1918"), 0.1f, 0.8f, specular: 0.25f, grime: 1),
            "metal" => Painted(new Color("34322f"), 0.55f, 0.6f, specular: 0.3f, grime: 1),
            "trim" => Painted(new Color("75591f"), 0.3f, 0.65f, specular: 0.3f, grime: 1),
            "team" => Painted(Color.Darkened(0.15f), 0, 0.7f, specular: 0.25f),
            _ => Painted(Color.Lightened(0.2f), 0, 0.4f, glow: 2.2f),
        };
    }

    private static ShaderMaterial Painted(Color tint, float metal, float rough, float glow = 0, float specular = 0.5f, float grime = 0)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/unidades/bastion.gdshader") };
        material.SetShaderParameter("tint", tint);
        material.SetShaderParameter("metal", metal);
        material.SetShaderParameter("rough", rough);
        material.SetShaderParameter("glow", glow);
        material.SetShaderParameter("specular", specular);
        material.SetShaderParameter("grime", grime);
        material.SetShaderParameter("albedo_map", GD.Load<Texture2D>("res://assets/texturas/green_metal_rust_diffuse.jpg"));
        material.SetShaderParameter("arm_map", GD.Load<Texture2D>("res://assets/texturas/green_metal_rust_arm.jpg"));
        return material;
    }

    private static StandardMaterial3D Emissive(Color color, float energy) => new()
    {
        AlbedoColor = Colors.Black, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = energy,
    };

    /// <summary>Troca o material de um modelo por um shader que repinta com a cor do time.</summary>
    public ShaderMaterial Repaint(string shader, Material source)
    {
        var original = (BaseMaterial3D)source;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/unidades/{shader}.gdshader") };
        material.SetShaderParameter("team", Color);
        material.SetShaderParameter("albedo_map", original.AlbedoTexture);
        material.SetShaderParameter("normal_map", original.NormalTexture);
        material.SetShaderParameter("orm_map", original.MetallicTexture);
        if (original.EmissionTexture is { } emission) material.SetShaderParameter("emission_map", emission);
        return material;
    }
}
