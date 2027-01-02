using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// O território: de dia, sem inimigos, o Corredor explora a partir da base.
/// Automação: [--mapa-aberto] [--revelar] [--colmeia=n] [--ordem=x,y] [--velocidade=n] e as de <see cref="BattleScreen"/>
/// </summary>
public partial class TerritoryScreen : BattleScreen
{
    private const float Pitch = 58, Near = 55;
    /// <summary>De mais longe que isso, em metros, o nome de um lugar não aparece.</summary>
    private const float NameReach = 320;

    private Territory _land = null!;
    private Explore _walk = null!;
    private FogTexture _fog = null!;
    private MeshInstance3D _heroRing = null!, _goal = null!;
    private TerritoryMap _full = null!;

    protected override void Build()
    {
        _land = GameFiles.Data.Territory;
        // Cada visita sorteia onde fica o coração da colmeia.
        ulong seed = Automation.Argument("--colmeia=") is { } hive ? (ulong)Automation.Numbers(hive)[0]
            : Automation.Running ? 1 : (ulong)Time.GetTicksUsec();
        _walk = new Explore(GameFiles.Data.Units[GameData.Lead], _land, seed);
        _fog = new FogTexture(_walk);
        World.AddLighting(this);
        AddChild(FlatMap.Of(_land, _walk.Hive, _fog));
        Camera.PanLimit = Vector2.One * 720;
        Camera.Hero = () => At(_walk.Hero.Pos);
        Camera.ToggleMap = ToggleMap;
        Camera.Ordered += point => Order(new Vec2(point.X, point.Z));
        Begin(_walk);
        AddChild(_heroRing = Ring(1.4f, Palette.Highlight));
        AddChild(_goal = Ring(0.9f, Palette.Mark.Order));
        _goal.Visible = false;
        BuildInterface();
        Camera.SetView(0, Pitch, Near, At(_walk.Hero.Pos));
        Camera.Follow();

        if (Automation.Argument("--velocidade=") is { } speed) Speed = Automation.Numbers(speed)[0];
        if (Automation.Has("--revelar")) _walk.RevealAll();
        if (Automation.Argument("--ordem=") is { } order)
        {
            float[] p = Automation.Numbers(order);
            Order(new Vec2(p[0], p[1]));
        }
        _full.Visible = Automation.Has("--mapa-aberto");
    }

    /// <summary>Anel no chão, desenhado por cima de tudo: atrás de uma rocha ainda se vê onde o herói está.</summary>
    private static MeshInstance3D Ring(float radius, Color color) => new()
    {
        Mesh = new TorusMesh { InnerRadius = radius - 0.15f, OuterRadius = radius },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = true, RenderPriority = 10 },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    private static Vector3 At(Vec2 p, float lift = 0) => new(p.X, lift, p.Y);

    private void Order(Vec2 point) => _goal.Position = At(_walk.MoveTo(point), 0.2f);

    private void Look(Vec2 point) => Camera.FocusOn(At(point));
    protected override void GoHome() => Look(_land.Base);
    private void ToggleMap() => _full.Visible = !_full.Visible;

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) _full.Visible = false;
    }

    protected override void Refresh(float dt)
    {
        _fog.Refresh();
        var hero = At(_walk.Hero.Pos);
        _heroRing.Position = hero + Vector3.Up * 0.2f;
        // De longe os anéis crescem para continuar visíveis.
        float size = Mathf.Max(1, Camera.Position.DistanceTo(hero) / 70);
        _heroRing.Scale = _goal.Scale = new Vector3(size, 1, size);
        _goal.Visible = _walk.Walking;
    }

    private void BuildInterface()
    {
        var ground = ImageTexture.CreateFromImage(FlatMap.Paint(_land));
        var side = Ui.TopRight(Interface);
        var small = NewMap(ground, names: false);
        small.CustomMinimumSize = new Vector2(300, 300);
        side.AddChild(small);
        side.AddChild(Ui.Push("Mapa grande [M]", ToggleMap));
        side.AddChild(Ui.Push("Ver a base [B]", GoHome));
        side.AddChild(Ui.Push("Seguir o Corredor [espaço]", Camera.Follow));
        side.AddChild(Ui.Push("Norte para cima [N]", Camera.FaceNorth));
        side.AddChild(Ui.Text(Camera.Help, 15));
        Interface.AddChild(_full = Ui.Fill(NewMap(ground, names: true), 60, Ui.Top, 340, Ui.Edge));
    }

    private TerritoryMap NewMap(Texture2D ground, bool names)
    {
        var map = new TerritoryMap(_land, _walk, ground, _fog) { Names = names, CameraAt = () => new Vector2(Camera.Focus.X, Camera.Focus.Z) };
        map.Look += Look;
        map.Order += Order;
        return map;
    }

    /// <summary>Os nomes dos lugares já vistos. De dia não há luta, por isso sem barras de vida.</summary>
    protected override void DrawOverlay()
    {
        if (_full.Visible) return;
        foreach (var (name, at) in _land.Places.Select(p => (p.Name, Territory.LandmarkAt(p))).Append(("Base", _land.Base)))
        {
            var on = At(at, 1);
            if (_walk.SeenAt(at) == Explore.Unseen || Camera.IsPositionBehind(on) || Camera.Position.DistanceTo(on) > NameReach) continue;
            Ui.MapLabel(Overlay, Camera.UnprojectPosition(on), name, 20);
        }
    }
}
