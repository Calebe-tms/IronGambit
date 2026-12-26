using System;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Visão do campo inteiro. Clicar ou arrastar leva a câmera até o ponto.</summary>
public partial class Minimap : Control
{
    private readonly MapDef _map;
    private readonly RtsCamera _camera;
    private readonly float _scale;

    public Battle? Battle { get; set; }

    public Minimap(MapDef map, RtsCamera camera, float Width = 312)
    {
        (_map, _camera) = (map, camera);
        _scale = Width / (map.HalfX * 2);
        CustomMinimumSize = new Vector2(Width, map.HalfY * 2 * _scale);
        ClipContents = true;
    }

    private Vector2 ToMap(float x, float y) => new Vector2(x + _map.HalfX, y + _map.HalfY) * _scale;

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        DrawRect(all, new Color("6f706a"));
        foreach (var o in _map.Obstacles)
            DrawCircle(ToMap(o.X, o.Y), Math.Max(2, o.Radius * _scale), new Color(o.Kind == ObstacleKind.Building ? "2c3036" : "46443e"));
        if (Battle is Siege siege)
        {
            Color center = siege.CenterOwner == Battle.Draw ? Colors.White : Main.TeamColors[siege.CenterOwner].Lightened(0.4f);
            DrawArc(ToMap(0, 0), _map.CenterRadius * _scale, 0, Mathf.Tau, 32, center, 1.5f, true);
        }
        if (Battle is Survival survival)
        {
            foreach (var d in survival.Deposits)
                if (d.Left > 0) DrawCircle(ToMap(d.Pos.X, d.Pos.Y), 2 + 3f * d.Left / 3000f, Ui.Highlight);
            if (survival.Wave < Survival.WaveCount)
                foreach (var entry in survival.NextEntries)
                    DrawArc(ToMap(entry.X, entry.Y), 7 + 2 * Mathf.Sin(Time.GetTicksMsec() / 150f), 0, Mathf.Tau, 24, new Color("ff4030"), 2.5f, true);
        }
        if (Battle != null)
        {
            foreach (var u in Battle.Units)
            {
                if (!u.Alive) continue;
                Color color = Main.TeamColors[u.Team].Lightened(u.Structure == null ? 0.45f : 0.1f);
                if (u.Structure is { } s)
                {
                    var size = new Vector2(s.SizeX, s.SizeY) * _scale;
                    var rect = new Rect2(ToMap(u.Pos.X, u.Pos.Y) - size / 2, size);
                    DrawRect(rect, color);
                    if (s.Kind == StructureKind.Core) DrawRect(rect.Grow(1), Colors.White, false, 1.5f);
                }
                else DrawCircle(ToMap(u.Pos.X, u.Pos.Y), u.Def.Id == "giant" ? 3.5f : u.Def.Id == "spider" ? 2.8f : 1.5f, color);
            }
        }
        DrawCameraView();
        DrawRect(all, new Color(0, 0, 0, 0.8f), false, 2);
    }

    /// <summary>Contorno do trecho de chão que aparece na tela.</summary>
    private void DrawCameraView()
    {
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        var outline = new Vector2[5];
        Vector2[] corners = [Vector2.Zero, new(screen.X, 0), screen, new(0, screen.Y)];
        for (int i = 0; i < 4; i++)
        {
            // Perto do horizonte o raio não chega ao chão; nesse caso vale um ponto distante nessa direção.
            Vector3 origin = _camera.ProjectRayOrigin(corners[i]), ray = _camera.ProjectRayNormal(corners[i]);
            float far = ray.Y < -0.02f ? Math.Min(-origin.Y / ray.Y, 400) : 400;
            Vector3 hit = origin + ray * far;
            outline[i] = ToMap(hit.X, hit.Z);
        }
        outline[4] = outline[0];
        DrawPolyline(outline, new Color(1, 1, 1, 0.8f), 1.5f, true);
    }

    public override void _GuiInput(InputEvent e)
    {
        Vector2 at;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click) at = click.Position;
        else if (e is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Left) != 0) at = motion.Position;
        else return;
        Vector2 ground = at / _scale - new Vector2(_map.HalfX, _map.HalfY);
        _camera.FocusOn(new Vector3(
            Mathf.Clamp(ground.X, -_camera.PanLimit.X, _camera.PanLimit.X), 0, Mathf.Clamp(ground.Y, -_camera.PanLimit.Y, _camera.PanLimit.Y)));
        AcceptEvent();
    }
}
