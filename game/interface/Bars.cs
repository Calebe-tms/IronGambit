using System;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Barra de vida em quem está ferido e barra de obra no que está sendo montado.</summary>
public static class Bars
{
    public static void Draw(Control canvas, Camera3D camera, Battle battle)
    {
        foreach (var u in battle.Units)
        {
            bool building = u.BuildLeft > 0;
            if (!u.Alive || (u.Hp >= u.Def.MaxHp && !building) || u.Def.Id is "swarm" or "skitterling") continue;
            var at = new Vector3(u.Pos.X, Height(u), u.Pos.Y);
            if (camera.IsPositionBehind(at)) continue;
            Vector2 screen = camera.UnprojectPosition(at);
            float width = u.Structure != null ? 56 : 40;
            float part = building ? 1 - u.BuildLeft / (u.Structure!.BuildSeconds * Battle.TicksPerSecond) : Math.Clamp(u.Hp / u.Def.MaxHp, 0, 1);
            var corner = screen - new Vector2(width / 2, 0);
            canvas.DrawRect(new Rect2(corner - Vector2.One, new Vector2(width + 2, 8)), new Color(0, 0, 0, 0.7f));
            canvas.DrawRect(new Rect2(corner, new Vector2(width * part, 6)), building ? Ui.Highlight : Main.TeamColors[u.Team].Lightened(0.25f));
        }
    }

    /// <summary>Altura logo acima da unidade.</summary>
    public static float Height(Unit u) => u.Structure != null ? StructureModels.Get(u.Structure).Height + 0.6f
        : u.Def.Id switch { "giant" => 6.5f, "tarantula" => 7, "bastion" => 5, "collector" => 2.2f, "stingwing" => 5.6f, "boomstrider" => 3.3f, "soldier" or "rifleman" => 2.6f, _ => 3.4f };
}
