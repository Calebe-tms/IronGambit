using System;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Barra de vida de cada unidade, na cor do lado dela.</summary>
public static class Bars
{
    public static void Draw(Control canvas, Camera3D camera, Battle battle)
    {
        foreach (var u in battle.Units)
        {
            if (!u.Alive) continue;
            var at = new Vector3(u.Pos.X, u.Def.Flying ? 5.6f : 2.9f, u.Pos.Y);
            if (camera.IsPositionBehind(at)) continue;
            var corner = camera.UnprojectPosition(at) - new Vector2(20, 0);
            canvas.DrawRect(new Rect2(corner - Vector2.One, new Vector2(42, 8)), new Color(0, 0, 0, 0.7f));
            canvas.DrawRect(new Rect2(corner, new Vector2(40 * Math.Clamp(u.Hp / u.Def.MaxHp, 0, 1), 6)), TestField.TeamColors[u.Team].Lightened(0.25f));
        }
    }
}
