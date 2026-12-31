using System;
using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>Boneco provisório de formas simples, para testar o jogo antes de haver arte.</summary>
public partial class SimpleView : Node3D, IUnitView
{
    private readonly Node3D _body = new();
    private readonly float _bob, _height;
    private float _time, _lunge;

    public float CenterHeight => _height;
    public IEnumerable<Vector3> Footfalls => [];

    public SimpleView(string id, Vector3 position, Vector3 facing)
    {
        AddChild(_body);
        switch (id)
        {
            case "medic":
                (_height, _bob) = (1.1f, 0.05f);
                Part(new CapsuleMesh { Radius = 0.45f, Height = 1.6f }, "e8e4da", new(0, 0.85f, 0));
                Part(new SphereMesh { Radius = 0.3f, Height = 0.6f }, "5a6a78", new(0, 1.85f, 0));
                Part(new BoxMesh { Size = new(0.55f, 0.16f, 0.1f) }, "37d46a", new(0, 1.1f, -0.44f), 1.5f);
                Part(new BoxMesh { Size = new(0.16f, 0.55f, 0.1f) }, "37d46a", new(0, 1.1f, -0.44f), 1.5f);
                break;
            case "shield":
                (_height, _bob) = (1.2f, 0.06f);
                Part(new SphereMesh { Radius = 0.9f, Height = 1.6f }, "4a2c56", new(0, 1, 0.1f));
                // O escudo: tudo o que vem por este lado quase não fere.
                Part(new BoxMesh { Size = new(2.3f, 1.9f, 0.3f) }, "b9a06a", new(0, 1.1f, -0.95f));
                Part(new BoxMesh { Size = new(1.7f, 0.2f, 0.12f) }, "ff4a2a", new(0, 1.5f, -1.13f), 2);
                Legs(0.8f, "2c1a34");
                break;
            default:
                bool looter = id == "looter";
                (_height, _bob) = (0.6f, 0.09f);
                Part(new SphereMesh { Radius = 0.45f, Height = 0.6f }, looter ? "7a5a20" : "3a2244", new(0, 0.55f, 0.1f));
                Part(new SphereMesh { Radius = 0.26f, Height = 0.45f }, looter ? "c79a30" : "5a3568", new(0, 0.6f, -0.45f));
                Part(new BoxMesh { Size = new(0.28f, 0.07f, 0.07f) }, "8cff3a", new(0, 0.66f, -0.69f), 2);
                if (looter) Part(new BoxMesh { Size = new(0.45f, 0.4f, 0.45f) }, "ffd23c", new(0, 1, 0.2f), 0.8f);
                Legs(0.45f, "241530");
                break;
        }
        Position = position;
        _time = GD.Randf() * 10;
        Rotation = Vector3.Up * Motion.Yaw(facing);
    }

    private void Legs(float reach, string color)
    {
        foreach (int side in (int[])[-1, 1])
            for (int i = -1; i <= 1; i++)
                Part(new BoxMesh { Size = new(reach, 0.1f, 0.1f) }, color, new(side * reach * 0.85f, 0.35f, i * reach * 0.55f))
                    .Rotation = new(0, i * 0.3f * side, -side * 0.6f);
    }

    private MeshInstance3D Part(Mesh mesh, string color, Vector3 at, float glow = 0)
    {
        var material = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = 0.6f, Metallic = 0.2f };
        if (glow > 0) (material.EmissionEnabled, material.Emission, material.EmissionEnergyMultiplier) = (true, new Color(color), glow);
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = at };
        _body.AddChild(part);
        return part;
    }

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Position = position;
        float speed = velocity.Length();
        _time += dt * (2 + speed * 2.5f);
        _lunge = Mathf.Max(0, _lunge - dt * 4);
        _body.Position = new Vector3(0, speed > 0.2f ? Mathf.Abs(Mathf.Sin(_time)) * _bob : 0, -_lunge * 0.5f);
        Rotation = Vector3.Up * Mathf.LerpAngle(Rotation.Y, Motion.Yaw(facing), Motion.Smooth(10, dt));
    }

    public Vector3 Fire()
    {
        _lunge = 1;
        return ToGlobal(new Vector3(0, _height, -0.6f));
    }
}
