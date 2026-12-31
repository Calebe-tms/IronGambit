using Godot;

namespace IronGambit;

/// <summary>A planta do mapa grande no Lab: só o desenho, para discutir o traçado. Refeita por tools/planta.ps1.</summary>
public partial class PlanScreen : CanvasLayer
{
    private const float MaxZoom = 2;
    private Sprite2D _plan = null!;
    private bool _dragging;

    public override void _Ready()
    {
        var back = new ColorRect { Color = new Color("14100d"), MouseFilter = Control.MouseFilterEnum.Ignore };
        back.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(back);
        // Níveis reduzidos, para os textos não serrilharem com a planta inteira na tela.
        var image = GD.Load<Texture2D>("res://assets/plantas/planta-territorio.png").GetImage();
        if (image.IsCompressed()) image.Decompress();
        image.GenerateMipmaps();
        AddChild(_plan = new Sprite2D { Texture = ImageTexture.CreateFromImage(image), TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps });
        var help = Ui.Text("Roda: aproximar. Arraste para mover. F: ver tudo.", 16);
        help.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 16);
        help.GrowHorizontal = Control.GrowDirection.Begin;
        help.GrowVertical = Control.GrowDirection.Begin;
        AddChild(help);
        Fit();
    }

    private Vector2 Screen => _plan.GetViewportRect().Size;
    private float Fitted => Mathf.Min(Screen.X / _plan.Texture.GetWidth(), (Screen.Y - 90) / _plan.Texture.GetHeight());

    /// <summary>A planta inteira, abaixo das abas.</summary>
    private void Fit()
    {
        _plan.Scale = Vector2.One * Fitted;
        _plan.Position = new Vector2(Screen.X / 2, (Screen.Y + 90) / 2);
    }

    private void Zoom(float factor, Vector2 around)
    {
        float scale = Mathf.Clamp(_plan.Scale.X * factor, Fitted, MaxZoom);
        _plan.Position = around + (_plan.Position - around) * (scale / _plan.Scale.X);
        _plan.Scale = Vector2.One * scale;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton button)
        {
            if (button.ButtonIndex == MouseButton.WheelUp && button.Pressed) Zoom(1.2f, button.Position);
            else if (button.ButtonIndex == MouseButton.WheelDown && button.Pressed) Zoom(1 / 1.2f, button.Position);
            else if (button.ButtonIndex is MouseButton.Left or MouseButton.Middle or MouseButton.Right) _dragging = button.Pressed;
        }
        // Espaço segurado também arrasta, sem precisar de botão.
        else if (e is InputEventMouseMotion motion && (_dragging || Input.IsKeyPressed(Key.Space))) _plan.Position += motion.Relative;
        else if (e is InputEventKey { Pressed: true, Keycode: Key.F }) Fit();
    }
}
