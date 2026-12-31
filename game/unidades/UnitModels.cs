using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>Liga o id de uma unidade ao modelo dela. Unidade nova entra aqui.</summary>
public static class UnitModels
{
    public static IUnitView Create(Node parent, string id, Vector3 position, Vector3 facing, float altitude = 1)
    {
        Node3D node = id switch
        {
            "rifleman" or "guard" => new RiflemanView(position, facing),
            // Provisório: o herói é o Rifleman, maior.
            "hero" => new RiflemanView(position, facing) { Scale = Vector3.One * 1.35f },
            "medic" or "skitterling" or "looter" or "shield" => new SimpleView(id, position, facing),
            "core" or "tower" or "wall" or "nest" => new BuildingView(id, position),
            "stingwing" => altitude < 1 ? new StingwingView(position, facing, altitude) : new StingwingView(position, facing),
            _ => throw new KeyNotFoundException($"Unidade sem modelo: {id}"),
        };
        parent.AddChild(node);
        return (IUnitView)node;
    }
}
