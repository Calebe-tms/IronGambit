using System;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// O território visto de cima, no minimapa e na tela cheia: o terreno já explorado, a base, o herói e os pontos conhecidos.
/// Clicar leva a câmera; botão direito manda o herói.
/// </summary>
public partial class TerritoryMap : Control
{
    /// <summary>Quanto do território aparece, do centro até a borda do quadro.</summary>
    private const float Reach = 700;

    private readonly Territory _land;
    private readonly Explore _walk;
    private readonly ImageTexture _ground, _shade;
    private int _seen = -1;

    /// <summary>Com nomes nos pontos, para a tela cheia.</summary>
    public bool Names { get; init; }
    public Func<Vector2> CameraAt { get; init; } = () => Vector2.Zero;
    public event Action<Vec2>? Look, Order;

    public TerritoryMap(Territory land, Explore walk)
    {
        (_land, _walk) = (land, walk);
        _ground = ImageTexture.CreateFromImage(FlatMap.Paint(land));
        _shade = ImageTexture.CreateFromImage(Image.CreateEmpty(Explore.FogSize, Explore.FogSize, false, Image.Format.Rgba8));
        ClipContents = true;
    }

    private void Shade()
    {
        _seen = _walk.FogRevision;
        var bytes = new byte[_walk.Fog.Count * 4];
        for (int i = 0; i < _walk.Fog.Count; i++) bytes[i * 4 + 3] = _walk.Fog[i] switch { Explore.Unseen => 255, Explore.Explored => 120, _ => 0 };
        _shade.Update(Image.CreateFromData(Explore.FogSize, Explore.FogSize, false, Image.Format.Rgba8, bytes));
    }

    private float Scale_ => Mathf.Min(Size.X, Size.Y) / (2 * Reach);
    private Vector2 Spot(Vec2 p) => Size / 2 + new Vector2(p.X, p.Y) * Scale_;

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        if (_seen != _walk.FogRevision) Shade();
        QueueRedraw();
    }

    public override void _Draw()
    {
        float grid = Territory.Half * 2 * Scale_;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.03f, 0.025f, 0.02f, 0.96f));
        DrawTextureRect(_ground, new Rect2(Size / 2 - Vector2.One * grid / 2, Vector2.One * grid), false);
        DrawTextureRect(_shade, new Rect2(Size / 2 - Vector2.One * grid / 2, Vector2.One * grid), false);

        float dot = Names ? 9 : 4;
        var way = _walk.Hero.Pos;
        foreach (var next in _walk.Ahead)
        {
            DrawLine(Spot(way), Spot(next), new Color("7dff9a"), Names ? 3 : 1.5f);
            way = next;
        }
        foreach (var place in _land.Places)
        {
            if (_walk.SeenAt(place.At) == Explore.Unseen) continue;
            DrawRect(new Rect2(Spot(place.At) - Vector2.One * dot, Vector2.One * dot * 2), new Color("43c6d8"));
            if (Names) Label(Spot(place.At), place.Name);
        }
        foreach (var spawner in _land.Spawners)
        {
            if (_walk.SeenAt(spawner.At) == Explore.Unseen) continue;
            DrawCircle(Spot(spawner.At), dot * 1.1f, new Color("e0402a"));
            if (Names) Label(Spot(spawner.At), "Ninho");
        }
        if (_walk.SeenAt(_walk.Hive.At) != Explore.Unseen)
        {
            DrawCircle(Spot(_walk.Hive.At), dot * 1.6f, new Color("b04be0"));
            if (Names) Label(Spot(_walk.Hive.At), "Colmeia");
        }
        DrawCircle(Spot(_land.Base), dot * 1.4f, new Color("2f74e6"));
        if (Names) Label(Spot(_land.Base), "Base");
        DrawCircle(Spot(_walk.Hero.Pos), dot, Ui.Highlight);
        DrawArc(Spot(_walk.Hero.Pos), dot, 0, Mathf.Tau, 16, Colors.Black, 1.5f);
        var camera = CameraAt();
        DrawArc(Spot(new Vec2(camera.X, camera.Y)), dot * 2.2f, 0, Mathf.Tau, 24, Colors.White, 1.5f);
    }

    private void Label(Vector2 at, string text)
    {
        var font = ThemeDB.FallbackFont;
        var on = at - new Vector2(100, 16);
        DrawStringOutline(font, on, text, HorizontalAlignment.Center, 200, 18, 6, new Color(0, 0, 0, 0.85f));
        DrawString(font, on, text, HorizontalAlignment.Center, 200, 18, Colors.White);
    }

    public override void _GuiInput(InputEvent e)
    {
        bool drag = e is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left };
        if (e is not InputEventMouseButton { Pressed: true } && !drag) return;
        var at = (((InputEventMouse)e).Position - Size / 2) / Scale_;
        var point = new Vec2(at.X, at.Y);
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right }) Order?.Invoke(point);
        else if (drag || e is InputEventMouseButton { ButtonIndex: MouseButton.Left }) Look?.Invoke(point);
        AcceptEvent();
    }
}
