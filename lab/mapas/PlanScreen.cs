using Godot;

namespace IronGambit;

/// <summary>A planta do mapa grande no Lab: só o desenho, para discutir o traçado. Refeita por tools/planta.ps1.</summary>
public partial class PlanScreen : CanvasLayer
{
    private const float MaxZoom = 2;
    private readonly MapControls _controls = new() { AnyButtonDrags = true };
    private Sprite2D _plan = null!;

    public override void _Ready()
    {
        AddChild(_controls);
        _controls.Home = Fit;
        AddChild(Ui.Fill(new ColorRect { Color = Palette.Plan, MouseFilter = Control.MouseFilterEnum.Ignore }));
        // Níveis reduzidos, para os textos não serrilharem com a planta inteira na tela.
        var image = GD.Load<Texture2D>("res://assets/plantas/planta-territorio.png").GetImage();
        if (image.IsCompressed()) image.Decompress();
        image.GenerateMipmaps();
        AddChild(_plan = new Sprite2D { Texture = ImageTexture.CreateFromImage(image), TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps });
        Ui.Hint(this, "Roda: zoom. Borda, setas, WASD, arrastar ou espaço + mouse: mover. B: ver tudo. F11: tela cheia.");
        Fit();
    }

    private Vector2 Screen => _plan.GetViewportRect().Size;
    private float Fitted => Mathf.Min(Screen.X / _plan.Texture.GetWidth(), (Screen.Y - Ui.Top) / _plan.Texture.GetHeight());

    /// <summary>A planta inteira, abaixo das abas.</summary>
    private void Fit()
    {
        _plan.Scale = Vector2.One * Fitted;
        _plan.Position = new Vector2(Screen.X / 2, (Screen.Y + Ui.Top) / 2);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton button)
        {
            // Aproximar da planta é aumentar o desenho, em volta do mouse.
            float scale = Mathf.Clamp(_plan.Scale.X / MapControls.Zoom(button), Fitted, MaxZoom);
            _plan.Position = button.Position + (_plan.Position - button.Position) * (scale / _plan.Scale.X);
            _plan.Scale = Vector2.One * scale;
        }
        else if (e is InputEventMouseMotion motion && _controls.Drags(motion)) _plan.Position += motion.Relative;
    }

    public override void _Process(double delta) => _plan.Position -= _controls.Pan() * Screen.Y * MapControls.PanSpeed * (float)delta;
}
