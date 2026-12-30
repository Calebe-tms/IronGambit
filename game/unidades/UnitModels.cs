using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>Um robô avulso, fora de uma batalha: para o palco do hangar e os retratos.</summary>
public static class UnitModels
{
    public static (IUnitView View, SwarmRenderer? Swarm) Create(Node parent, string id, TeamLook look, Vector3 facing)
    {
        if (id == "swarm")
        {
            var swarm = new SwarmRenderer(look, 1);
            parent.AddChild(swarm);
            return (swarm.Add(Vector3.Zero, facing), swarm);
        }
        Node3D node = id switch
        {
            "giant" => new GiantView(look, Vector3.Zero, facing),
            "bastion" => new BastionView(look, Vector3.Zero, facing),
            "tarantula" => new TarantulaView(look, Vector3.Zero, facing),
            "spider" => new SpiderView(look, Vector3.Zero, facing),
            "soldier" => new SoldierView(look, Vector3.Zero, facing),
            "rifleman" => new RiflemanView(Vector3.Zero, facing),
            "stingwing" => new StingwingView(Vector3.Zero, facing, altitude: 0.25f),
            "boomstrider" => new BoomstriderView(Vector3.Zero, facing),
            _ => throw new KeyNotFoundException($"Unidade sem modelo: {id}"),
        };
        parent.AddChild(node);
        return ((IUnitView)node, null);
    }
}
