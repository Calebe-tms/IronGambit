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
            "rifleman" => new RiflemanView(position, facing),
            "stingwing" => altitude < 1 ? new StingwingView(position, facing, altitude) : new StingwingView(position, facing),
            _ => throw new KeyNotFoundException($"Unidade sem modelo: {id}"),
        };
        parent.AddChild(node);
        return (IUnitView)node;
    }
}
