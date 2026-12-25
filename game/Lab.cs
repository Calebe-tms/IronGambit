using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Laboratório: cada clique no chão coloca um robô ou um grupo; depois eles lutam e o campo volta como estava.</summary>
public partial class Lab : Node3D
{
    public sealed record Placement(UnitDef Def, int Team, Vec2 Pos);

    public const int MaxPerTeam = 100;
    private const int MaxGroup = 10, MaxHistory = 100;
    private static readonly Vector2 FieldHalf = new(34, 23);
    private static readonly Color Blocked = new("ff4030");

    private readonly IReadOnlyList<UnitDef> _defs;
    private readonly IReadOnlyList<Color> _teamColors;
    private readonly List<Placement> _placed = [];
    private readonly StandardMaterial3D _markerPaint = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
    private readonly MeshInstance3D[] _markers = new MeshInstance3D[MaxGroup];
    private readonly Stack<Placement[]> _history = [];
    private readonly CanvasLayer _layer = new();
    private readonly VBoxContainer _tools = Ui.Column();
    private readonly Button _fight, _undo, _mirror;
    private readonly IReadOnlyList<string> _teamNames;
    private UnitDef _def;
    private int _team;
    private int _group = 1;
    private bool _erase;

    /// <summary>Robôs no campo, na ordem em que entram na batalha.</summary>
    public IReadOnlyList<Placement> Placed => _placed;
    public bool Active { get; private set; }
    public bool Editing { get; private set; }
    public bool CanFight => Enumerable.Range(0, 2).All(t => Count(t) > 0);

    public event Action<Placement>? Added;
    /// <summary>Algo saiu do campo; é preciso refazer a cena.</summary>
    public event Action? Removed;
    public event Action? FightPressed;

    public Lab(IEnumerable<UnitDef> defs, IReadOnlyList<Color> teamColors, IReadOnlyList<string> teamNames)
    {
        _defs = [.. defs];
        (_teamColors, _teamNames) = (teamColors, teamNames);
        _def = _defs[^1];
        _markerPaint.NoDepthTest = true;
        var ring = new TorusMesh { InnerRadius = 0.93f, OuterRadius = 1.03f, Rings = 48, RingSegments = 6 };
        for (int i = 0; i < MaxGroup; i++)
            AddChild(_markers[i] = new MeshInstance3D
            {
                Mesh = ring, MaterialOverride = _markerPaint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
            });

        AddChild(_layer);
        var (panel, column) = Ui.Panel(280);
        panel.Position = new Vector2(32, 190);
        _layer.AddChild(panel);
        column.AddChild(_tools);

        var robots = new ButtonGroup();
        _tools.AddChild(Ui.Text("Robô"));
        foreach (var def in _defs)
            _tools.AddChild(Ui.Toggle(def.Name, robots, def == _def, () => (_def, _erase) = (def, false)));
        _tools.AddChild(Ui.Toggle("Apagar", robots, false, () => _erase = true));
        _tools.AddChild(Ui.Text("Quantos por clique"));
        var sizes = new ButtonGroup();
        var sizeRow = Ui.Row();
        _tools.AddChild(sizeRow);
        foreach (int size in (int[])[1, 5, MaxGroup])
            sizeRow.AddChild(Ui.Toggle($"{size}", sizes, size == 1, () => _group = size));
        var teams = new ButtonGroup();
        _tools.AddChild(Ui.Text("Time"));
        var teamRow = Ui.Row();
        _tools.AddChild(teamRow);
        for (int t = 0; t < teamNames.Count; t++)
        {
            int team = t;
            teamRow.AddChild(Ui.TeamToggle(teamNames[t], teamColors[t], teams, t == 0, () =>
            {
                _team = team;
                Refresh();
            }));
        }
        foreach (var button in sizeRow.GetChildren().Concat(teamRow.GetChildren()).Cast<Button>())
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _tools.AddChild(Ui.Text("Campo"));
        _tools.AddChild(_undo = Ui.Push("Desfazer [Ctrl+Z]", Undo));
        _tools.AddChild(_mirror = Ui.Push("", Mirror));
        _tools.AddChild(Ui.Push("Limpar tudo", () => Change([])));
        column.AddChild(_fight = Ui.Push("", () => FightPressed?.Invoke()));
        _fight.CustomMinimumSize = new Vector2(0, 60);
        // Um exemplo para a tela não abrir vazia.
        _placed.Add(new Placement(_def, 0, new Vec2(-5, 0)));
        Show(false, false);
    }

    public int Count(int team) => _placed.Count(p => p.Team == team);

    /// <summary>Troca tudo o que está no campo; dá para desfazer.</summary>
    public void Fill(IEnumerable<Placement> placements)
    {
        Remember();
        _placed.Clear();
        _placed.AddRange(placements);
    }

    public void Show(bool active, bool editing)
    {
        (Active, Editing) = (active, active && editing);
        _layer.Visible = active;
        _tools.Visible = Editing;
        Refresh();
    }

    private void Refresh()
    {
        _undo.Disabled = _history.Count == 0;
        _mirror.Text = $"Espelhar {_teamNames[_team]}";
        _mirror.Disabled = Count(_team) == 0;
        _fight.Disabled = Editing && !CanFight;
        _fight.Text = !Editing ? "Voltar a montar [Enter]" : CanFight ? "Lutar! [Enter]" : "Coloque os dois times";
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Editing) return;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            if (_erase) Erase(click.Position);
            else PlaceGroup(click.Position);
        }
        else if (!_erase && _group == 1 && e is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Left) != 0)
            TryPlace(GroundAt(motion.Position), 1.4f); // arrastar pinta uma fileira, com folga entre os robôs
    }

    private void PlaceGroup(Vector2 mouse)
    {
        if (GroundAt(mouse) is not { } center) return;
        Remember(); // um clique, ou a fileira arrastada a partir dele, é um só passo do desfazer
        foreach (var pos in GroupAt(center)) TryPlace(pos, 1);
        if (_history.Peek().Length == _placed.Count) _history.Pop();
        Refresh();
    }

    /// <summary>Posições de um grupo em volta do ponto, em colunas de até cinco.</summary>
    private IEnumerable<Vec2> GroupAt(Vec2 center)
    {
        int rows = Math.Min(_group, 5), columns = _group / rows;
        float gap = _def.Radius * 2.7f;
        for (int i = 0; i < _group; i++)
            yield return center + new Vec2((i / rows - (columns - 1) / 2f) * gap, (i % rows - (rows - 1) / 2f) * gap);
    }

    private void TryPlace(Vec2? at, float spacing)
    {
        if (at is not { } pos || !Fits(pos, spacing)) return;
        var placement = new Placement(_def, _team, pos);
        _placed.Add(placement);
        Added?.Invoke(placement);
        Refresh();
    }

    private bool Fits(Vec2 pos, float spacing) =>
        Mathf.Abs(pos.X) <= FieldHalf.X && Mathf.Abs(pos.Y) <= FieldHalf.Y && Count(_team) < MaxPerTeam
        && _placed.All(p => (p.Pos - pos).Length >= (p.Def.Radius + _def.Radius) * spacing);

    private void Erase(Vector2 mouse)
    {
        if (Under(mouse) is { } target) Change([.. _placed.Where(p => p != target)]);
    }

    private void Change(Placement[] next)
    {
        if (next.SequenceEqual(_placed)) return;
        Remember();
        Restore(next);
    }

    private void Remember()
    {
        if (_history.Count == MaxHistory)
        {
            var recent = _history.Take(MaxHistory / 2).Reverse().ToArray();
            _history.Clear();
            foreach (var old in recent) _history.Push(old);
        }
        _history.Push([.. _placed]);
    }

    private void Undo()
    {
        if (_history.TryPop(out var previous)) Restore(previous);
    }

    private void Restore(Placement[] placements)
    {
        _placed.Clear();
        _placed.AddRange(placements);
        Removed?.Invoke();
        Refresh();
    }

    /// <summary>O outro time vira uma cópia espelhada do time escolhido.</summary>
    private void Mirror()
    {
        var own = _placed.Where(p => p.Team == _team).ToArray();
        // Quem está no meio do campo não tem espaço para o reflexo.
        var copies = own.Select(p => new Placement(p.Def, 1 - _team, new Vec2(-p.Pos.X, p.Pos.Y)))
            .Where(c => own.All(p => (p.Pos - c.Pos).Length >= p.Def.Radius + c.Def.Radius));
        if (own.Length > 0) Change([.. own, .. copies]);
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Editing && !Automation.Running && e is InputEventKey { Pressed: true, CtrlPressed: true, Keycode: Key.Z }) Undo();
    }

    private Vec2? GroundAt(Vector2 mouse)
    {
        var camera = GetViewport().GetCamera3D();
        return new Plane(Vector3.Up, 0).IntersectsRay(camera.ProjectRayOrigin(mouse), camera.ProjectRayNormal(mouse)) is { } hit
            ? new Vec2(hit.X, hit.Z) : null;
    }

    /// <summary>Robô sob o mouse, clicando no corpo ou no chão embaixo dele.</summary>
    private Placement? Under(Vector2 mouse)
    {
        var camera = GetViewport().GetCamera3D();
        Vector3 origin = camera.ProjectRayOrigin(mouse), ray = camera.ProjectRayNormal(mouse);
        float Miss(Placement p)
        {
            Vector3 foot = new(p.Pos.X, 0, p.Pos.Y);
            float Distance(Vector3 point) => (point - origin).Cross(ray).Length();
            return Mathf.Min(Distance(foot), Distance(foot + Vector3.Up * p.Def.Radius * 1.3f)) - p.Def.Radius;
        }
        return _placed.Where(p => Miss(p) < 0.3f).MinBy(Miss);
    }

    public override void _Process(double delta)
    {
        foreach (var marker in _markers) marker.Visible = false;
        if (!Editing || GetViewport().GuiGetHoveredControl() != null) return;
        Vector2 mouse = GetViewport().GetMousePosition();
        if (_erase)
        {
            if (Under(mouse) is { } target) Mark([target.Pos], target.Def.Radius, Ui.Highlight);
        }
        else if (GroundAt(mouse) is { } center)
        {
            Vec2[] group = [.. GroupAt(center)];
            Mark(group, _def.Radius, group.All(pos => Fits(pos, 1)) ? _teamColors[_team].Lightened(0.3f) : Blocked);
        }
    }

    private void Mark(Vec2[] places, float radius, Color color)
    {
        foreach (var (marker, pos) in _markers.Zip(places))
        {
            marker.Visible = true;
            marker.Position = new Vector3(pos.X, 0.05f, pos.Y);
            marker.Scale = new Vector3(radius, 0.3f, radius);
        }
        _markerPaint.AlbedoColor = color;
    }
}
