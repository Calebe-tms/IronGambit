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
            bool building = u.Def.Speed <= 0, big = u.Def.Id is "core" or "nest";
            // Construção inteira não precisa de barra.
            if (!u.Alive || (building && u.Hp >= u.Def.MaxHp && !big)) continue;
            var at = new Vector3(u.Pos.X, big ? 9 : building ? 4.5f : u.Def.Flying ? 5.6f : u.Def.Id == "hero" ? 3.6f : 2.9f, u.Pos.Y);
            if (camera.IsPositionBehind(at)) continue;
            float width = big ? 120 : u.Def.Id == "hero" ? 56 : 40;
            var corner = camera.UnprojectPosition(at) - new Vector2(width / 2, 0);
            canvas.DrawRect(new Rect2(corner - Vector2.One, new Vector2(width + 2, 8)), new Color(0, 0, 0, 0.7f));
            canvas.DrawRect(new Rect2(corner, new Vector2(width * Math.Clamp(u.Hp / u.Def.MaxHp, 0, 1), 6)), TestField.TeamColors[u.Team].Lightened(0.25f));
        }
    }
}
