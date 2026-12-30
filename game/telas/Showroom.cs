using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Hangar: escolhe o robô como um personagem, monta cor, apelido e tecnologias e vê cada ação no palco.</summary>
public partial class Showroom : Node3D
{
    private enum Act { Idle, Walk, Run, Fire, Siege, Charge, Destroy }

    private const float WreckTime = 5; // tempo para ver a carcaça antes de o robô voltar
    private const float ShotReach = 14;
    private static readonly Color Background = new("20262f"), Accent = new("3f8cff");
    private static readonly Vector3 Facing = Vector3.Back;

    private readonly IReadOnlyList<UnitDef> _defs;
    private readonly IReadOnlyList<TechDef> _techs;
    private readonly Loadout _loadout;
    private TeamLook _look;
    private readonly OrbitCamera _camera = new();
    private readonly Effects _effects;
    private readonly ShaderMaterial _stage = new() { Shader = GD.Load<Shader>("res://game/telas/stage.gdshader") };
    private readonly BoxMesh _tracerMesh = new() { Size = new Vector3(0.07f, 0.07f, 1.1f) };
    private readonly BoxMesh _shellMesh = new() { Size = new Vector3(0.22f, 0.22f, 0.9f) };
    private readonly List<(MeshInstance3D Node, float Speed)> _shots = [];
    private readonly List<(MeshInstance3D Node, Vector3 From, int Number, float[] State)> _missiles = []; // State: metros andados e rastro
    private int _launched;
    private readonly CanvasLayer _layer = new();
    private readonly Label _name = Ui.Text("", 32);
    private readonly List<(ProgressBar Bar, Label Value, Func<UnitDef, float> Stat)> _stats = [];
    private readonly Label _role = Ui.Text("", 16), _slots = Ui.Text("", 16);
    private readonly VBoxContainer _techList = Ui.Column(6);
    private readonly LineEdit _nickname = new() { MaxLength = 18, CustomMinimumSize = new Vector2(0, 42) };
    private readonly Dictionary<string, (Label Name, TextureRect Picture, Portrait? Render)> _cards = [];
    private readonly Dictionary<string, Button> _picks = [];
    private readonly Dictionary<Act, Button> _acts = [];
    private readonly Button _autoTurn;

    // Quem anda desloca este nó para trás: o robô caminha de verdade sem sair do palco.
    private Node3D _carrier = new();
    private IUnitView _view = null!;
    private SwarmRenderer? _swarm;
    private UnitDef _def;
    private Act _act;
    private float _time, _walked, _nextShot, _nextBurst;
    private bool _wrecked;

    public event Action<UnitDef>? SimulatePressed;
    public IReadOnlyList<UnitDef> Defs => _defs;

    public Showroom(IEnumerable<UnitDef> defs, IReadOnlyList<TechDef> techs, Loadout loadout)
    {
        _defs = [.. defs];
        (_techs, _loadout) = (techs, loadout);
        _look = new TeamLook(loadout.Paint);
        _def = _defs[^1];
        BuildStage();
        AddChild(_carrier);
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));
        AddChild(_layer);

        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(root);
        BuildRoster(root);
        BuildSheet(root);
        BuildCreator(root);

        var views = Bar(root, Control.LayoutPreset.CenterTop, 104);
        foreach (var (name, yaw, pitch) in ((string, float, float)[])[("Frente", 0, 6), ("Lado", 90, 6), ("Verso", 180, 6), ("Cima", 0, 88)])
            views.AddChild(Ui.Push(name, () =>
            {
                StopTurning();
                _camera.LookFrom(yaw, pitch);
            }));
        views.AddChild(_autoTurn = Ui.Toggle("Giro automático", null, true, () => _camera.AutoTurn = _autoTurn!.ButtonPressed));
        _camera.Dragged += StopTurning;

        var acts = Bar(root, Control.LayoutPreset.CenterBottom, -262);
        var group = new ButtonGroup();
        foreach (var (act, name) in ((Act, string)[])[(Act.Idle, "Parado"), (Act.Walk, "Andar"), (Act.Run, "Correr"), (Act.Fire, "Atirar"), (Act.Siege, "Cerco"), (Act.Charge, "Investida"), (Act.Destroy, "Destruir")])
            acts.AddChild(_acts[act] = Ui.Toggle(name, group, act == Act.Idle, () => Play(act)));
        RenderPortraits();
        Choose(_def);
    }

    public LabState.HangarState State => new(_def.Id, (int)_act, _camera.View, _camera.AutoTurn);

    public void Restore(LabState.HangarState state)
    {
        if (_defs.FirstOrDefault(d => d.Id == state.Unit) is not { } def) return;
        Ui.Mark(_picks[def.Id]);
        Choose(def);
        var act = (Act)state.Act;
        if (_acts.TryGetValue(act, out var button) && button.Visible) Play(act);
        _camera.View = state.View;
        _camera.AutoTurn = state.AutoTurn;
        _autoTurn.SetPressedNoSignal(state.AutoTurn);
    }

    private void StopTurning()
    {
        _camera.AutoTurn = false;
        _autoTurn.SetPressedNoSignal(false);
    }

    private static HBoxContainer Bar(Control root, Control.LayoutPreset preset, float offset)
    {
        var bar = Ui.Row(10);
        bar.SetAnchorsPreset(preset);
        bar.GrowHorizontal = Control.GrowDirection.Both;
        if (offset < 0) bar.GrowVertical = Control.GrowDirection.Begin;
        bar.OffsetTop = bar.OffsetBottom = offset;
        root.AddChild(bar);
        bar.ChildEnteredTree += child => ((Control)child).CustomMinimumSize = new Vector2(110, 46);
        return bar;
    }

    private void BuildStage()
    {
        var air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Background,
            Sky = new Sky { SkyMaterial = new PanoramaSkyMaterial { Panorama = GD.Load<Texture2D>("res://assets/texturas/goegap_road.hdr") } },
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("aebfd8"), AmbientLightEnergy = 0.45f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6,
            GlowEnabled = true, GlowIntensity = 0.6f, GlowBloom = 0.02f, GlowHdrThreshold = 1.3f,
            SsaoEnabled = true, SsaoRadius = 0.8f, SsaoIntensity = 2,
        };
        AddChild(new WorldEnvironment { Environment = air });
        AddChild(new LightFinish(air, 0.3f));
        // Luz principal, preenchimento frio e contraluz que recorta a silhueta.
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-48, 40, 0), LightColor = new Color("fff1de"), LightEnergy = 1.5f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 24, LightAngularDistance = 0.6f, ShadowBias = 0.06f, ShadowNormalBias = 3,
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-15, -60, 0), LightColor = new Color("9dbdff"), LightEnergy = 0.5f });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 190, 0), LightColor = new Color("cfe0ff"), LightEnergy = 1.1f });
        _stage.SetShaderParameter("background", Background);
        _stage.SetShaderParameter("accent", Accent);
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(80, 80) }, MaterialOverride = _stage });
    }

    /// <summary>Os cartões dos robôs, como a seleção de personagens.</summary>
    private void BuildRoster(Control root)
    {
        var cards = Ui.Row(12);
        cards.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        cards.GrowHorizontal = Control.GrowDirection.Both;
        cards.GrowVertical = Control.GrowDirection.Begin;
        cards.OffsetTop = cards.OffsetBottom = -20;
        root.AddChild(cards);
        var group = new ButtonGroup();
        foreach (var def in _defs)
        {
            var card = Ui.Toggle("", group, def == _def, () => Choose(def));
            card.CustomMinimumSize = new Vector2(190, 215);
            var column = Ui.Column(2);
            column.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            column.MouseFilter = Control.MouseFilterEnum.Ignore;
            var picture = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            var name = Ui.Text(def.Name);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.ClipText = true;
            column.AddChild(picture);
            column.AddChild(name);
            column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
            card.AddChild(column);
            cards.AddChild(card);
            _cards[def.Id] = (name, picture, null);
            _picks[def.Id] = card;
        }
    }

    private void RenderPortraits()
    {
        foreach (var def in _defs)
        {
            var (name, picture, old) = _cards[def.Id];
            old?.QueueFree();
            var render = new Portrait(def.Id, _look, def.Radius);
            AddChild(render);
            picture.Texture = render.GetTexture();
            _cards[def.Id] = (name, picture, render);
        }
    }

    /// <summary>A ficha: papel, atributos e tecnologias.</summary>
    private void BuildSheet(Control root)
    {
        var (panel, sheet) = Ui.Panel(360);
        panel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        panel.OffsetLeft = panel.OffsetRight = -32;
        panel.OffsetTop = 104;
        root.AddChild(panel);
        sheet.AddChild(_name);
        _role.Modulate = new Color(1, 1, 1, 0.65f);
        sheet.AddChild(_role);
        foreach (var (label, stat) in ((string, Func<UnitDef, float>)[])
            [("Vida", d => d.MaxHp), ("Dano por tiro", d => d.Damage), ("Dano por segundo", DamagePerSecond), ("Alcance", d => d.Range), ("Velocidade", d => d.Speed)])
        {
            var row = Ui.Row();
            var title = Ui.Text(label, 16);
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var value = Ui.Text("", 16);
            row.AddChild(title);
            row.AddChild(value);
            sheet.AddChild(row);
            // A barra cheia é o maior valor entre todos os robôs, já com alguma folga para as tecnologias.
            var bar = new ProgressBar { MaxValue = _defs.Max(stat) * 1.3f, Step = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8) };
            bar.AddThemeStyleboxOverride("fill", Ui.Box(Accent));
            sheet.AddChild(bar);
            _stats.Add((bar, value, stat));
        }
        sheet.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        sheet.AddChild(_slots);
        sheet.AddChild(_techList);
    }

    /// <summary>A criação: o que é do jogador, não do robô.</summary>
    private void BuildCreator(Control root)
    {
        var (panel, column) = Ui.Panel(300);
        panel.Position = new Vector2(32, 104);
        root.AddChild(panel);
        column.AddChild(Ui.Text("Apelido"));
        _nickname.AddThemeFontSizeOverride("font_size", 20);
        _nickname.TextChanged += text =>
        {
            _loadout.Names[_def.Id] = text;
            ShowName();
            _loadout.Save();
        };
        // Enter devolve o teclado ao jogo.
        _nickname.TextSubmitted += _ => _nickname.ReleaseFocus();
        column.AddChild(_nickname);
        column.AddChild(Ui.Text("Cor do esquadrão"));
        var grid = new GridContainer { Columns = 3 };
        var group = new ButtonGroup();
        for (int i = 0; i < Loadout.Colors.Length; i++)
        {
            int index = i;
            var (name, color) = Loadout.Colors[i];
            var swatch = Ui.TeamToggle(name, color, group, i == _loadout.Color, () =>
            {
                _loadout.Color = index;
                _look = new TeamLook(_loadout.Paint);
                _loadout.Save();
                RenderPortraits();
                Play(_act);
            });
            swatch.CustomMinimumSize = new Vector2(88, 46);
            swatch.AddThemeFontSizeOverride("font_size", 16);
            grid.AddChild(swatch);
        }
        column.AddChild(grid);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        column.AddChild(Ui.Primary("Testar na arena", () => SimulatePressed?.Invoke(_def)));
    }

    private static float DamagePerSecond(UnitDef d) => d.Damage * Battle.TicksPerSecond / d.ShotTicks;

    private static string Role(string id) => id switch
    {
        "swarm" => "Enxame  ·  muitos e frágeis",
        "giant" => "Artilharia  ·  explosões em área",
        "bastion" => "Linha de fogo  ·  longo alcance",
        "tarantula" => "Colosso  ·  canhões pesados",
        "soldier" => "Infantaria  ·  versátil",
        "spider" => "Caçadora  ·  forte contra gigantes",
        "rifleman" => "Vorrak  ·  unidade básica",
        "boomstrider" => "Nhar'ek  ·  investe à velocidade do som",
        "stingwing" => "Nhar'ek  ·  voa e dispara a própria mão",
        _ => "",
    };

    private void ShowName()
    {
        string nickname = _loadout.Names.GetValueOrDefault(_def.Id, "").Trim();
        _name.Text = nickname.Length > 0 ? nickname : _def.Name;
        _cards[_def.Id].Name.Text = _name.Text;
        _role.Text = nickname.Length > 0 ? $"{_def.Name}  ·  {Role(_def.Id)}" : Role(_def.Id);
    }

    private void ShowStats()
    {
        UnitDef tuned = _loadout.Apply(_def, _techs);
        foreach (var (bar, value, stat) in _stats)
        {
            bar.Value = stat(tuned);
            float change = stat(tuned) - stat(_def);
            value.Text = Number(stat(tuned)) + (Mathf.Abs(change) < 0.05f ? "" : $"  ({(change > 0 ? "+" : "")}{Number(change)})");
        }
        foreach (var child in _techList.GetChildren()) child.QueueFree();
        var own = _techs.Where(t => t.Unit == _def.Id).ToArray();
        _slots.Text = $"Tecnologias  {own.Count(_loadout.Has)}/{TechDef.Slots}";
        foreach (var tech in own)
        {
            var button = Ui.Toggle($"{tech.Name}\n{tech.Hint}", null, _loadout.Has(tech), () =>
            {
                _loadout.Toggle(tech);
                _loadout.Save();
                ShowStats();
            });
            button.AddThemeFontSizeOverride("font_size", 15);
            button.CustomMinimumSize = new Vector2(0, 52);
            _techList.AddChild(button);
        }
    }

    private static string Number(float value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

    private void Choose(UnitDef def)
    {
        _def = def;
        _acts[Act.Run].Visible = def.Id is "soldier" or "rifleman"; // os outros só têm um passo
        _acts[Act.Siege].Visible = def.AnchorRange > 0;
        _acts[Act.Charge].Visible = def.ChargeRange > 0;
        _nickname.Text = _loadout.Names.GetValueOrDefault(def.Id, "");
        _nickname.PlaceholderText = def.Name;
        ShowName();
        ShowStats();
        Play(Act.Idle);
        // Quem voa fica acima do palco e precisa de mais folga para não entrar atrás dos botões.
        float size = Mathf.Max(_view.CenterHeight, def.Radius * 1.9f) * (def.Flying ? 1.25f : _view is BoomstriderView ? 1.4f : 1); // a crista dele passa bem do centro
        // Mira abaixo do centro: o robô sobe na tela e não fica atrás dos cartões.
        _camera.Fit(Vector3.Up * (_view.CenterHeight * 0.85f - size * 0.35f), size * 4.6f);
        _stage.SetShaderParameter("radius", size * 1.25f);
    }

    /// <summary>Põe um robô novo no palco e começa a ação.</summary>
    private void Play(Act act)
    {
        (_act, _time, _walked, _nextShot, _nextBurst, _wrecked) = (act, 0, 0, 0.3f + _def.WindupTicks * Battle.Dt, 0, false);
        Ui.Mark(_acts[act]);
        _effects.Clear();
        foreach (var (node, _) in _shots) node.QueueFree();
        _shots.Clear();
        foreach (var missile in _missiles) missile.Node.QueueFree();
        _missiles.Clear();
        _carrier.QueueFree();
        AddChild(_carrier = new Node3D());
        _swarm = null;
        (_view, _swarm) = UnitModels.Create(_carrier, _def.Id, _look, Facing);
        if (_view is RiflemanView rifleman) rifleman.Kneeling = act == Act.Siege;
        if (act == Act.Destroy && _view is IHeavyView heavy) heavy.StartFall();
    }

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.1f);
        _time += dt;
        if (_act == Act.Destroy) Destroy(dt);
        else
        {
            // Agacha, dispara e trota até a próxima.
            float brace = _def.ChargeWindupTicks * Battle.Dt, cycle = _time % (brace + 3.2f);
            bool bracing = _act == Act.Charge && cycle < brace, charging = _act == Act.Charge && cycle >= brace && cycle < brace + 1.1f;
            float speed = _act switch
            {
                Act.Charge => bracing ? 0 : charging ? _def.ChargeSpeed : cycle < brace + 2.6f ? _def.Speed : 0,
                Act.Walk or Act.Run when _def.Flying => _def.Speed * (0.72f + 0.28f * Mathf.Sin(_time * 1.9f)), // em arrancadas
                Act.Walk => _view is SoldierView or RiflemanView ? SoldierView.WalkSpeed : _def.Speed,
                Act.Run => _def.Speed,
                Act.Fire when _def.Flying => _def.Speed * 0.5f, // atira sem parar de voar
                _ => 0,
            };
            _walked += speed * dt;
            Vector3 position = Facing * _walked;
            _carrier.Position = -position;
            if (_view is StingwingView stingwing) stingwing.Charging = _act == Act.Fire && _time >= _nextShot - _def.WindupTicks * Battle.Dt;
            var strider = _view as BoomstriderView;
            strider?.Prepare(bracing, charging);
            _view.Animate(position, Facing * speed, Facing, dt);
            strider?.Blow(_effects, dt, position);
            // O gigante informa os passos no mundo; os outros, no próprio espaço em que andam.
            foreach (var foot in _view.Footfalls) _effects.FootDust(_view is GiantView ? foot : foot - position, _view.StepWeight * 0.4f);
            if (_swarm != null) _swarm.CustomAabb = new Aabb(position - Vector3.One * 3, Vector3.One * 6);
        }
        _stage.SetShaderParameter("walked", _walked);
        if (_act is Act.Fire or Act.Siege && _time >= _nextShot) Shoot();
        _swarm?.Flush();
        MoveShots(dt);
    }

    private void Shoot()
    {
        _nextShot = _time + _def.ShotTicks * Battle.Dt;
        bool heavy = _def.SplashRadius > 0;
        var look = _look;
        Vector3 muzzle = _view.Fire();
        if (_def.Melee) return;
        if (_view is StingwingView)
        {
            var missile = MissileFlight.Create(muzzle);
            AddChild(missile);
            _missiles.Add((missile, muzzle, _launched++, new float[2]));
            _effects.MissileLaunch(muzzle, Facing, SkitterRenderer.Acid);
            return;
        }
        var node = new MeshInstance3D
        {
            Mesh = heavy ? _shellMesh : _tracerMesh, MaterialOverride = heavy ? look.Shell : look.Tracer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = muzzle, Basis = Basis.LookingAt(Facing),
        };
        AddChild(node);
        _shots.Add((node, _def.ProjectileSpeed));
        _effects.MuzzleFlash(muzzle, Facing, heavy ? new Color("ffa050") : look.Color.Lightened(0.3f), heavy);
    }

    private void MoveShots(float dt)
    {
        foreach (var (node, from, number, state) in _missiles)
        {
            // Um alvo imaginário a 9 m, o alcance da Stingwing.
            Vector3 line = Facing * _def.Range, before = node.Position;
            state[0] += _def.ProjectileSpeed * dt;
            float done = Mathf.Min(1, state[0] / _def.Range);
            node.Position = from + line * done + MissileFlight.Offset(done, line, number);
            Vector3 path = node.Position - before;
            MissileFlight.Aim(node, path);
            for (state[1] += path.Length(); state[1] >= 0.13f; state[1] -= 0.13f)
                _effects.MissileTrail(node.Position - path.Normalized() * (state[1] + 0.2f), SkitterRenderer.Acid);
            if (done < 1) continue;
            _effects.MissileHit(node.Position, SkitterRenderer.Acid);
            node.QueueFree();
        }
        _missiles.RemoveAll(m => m.State[0] >= _def.Range);
        foreach (var (node, speed) in _shots) node.Position += Facing * speed * dt;
        foreach (var (node, _) in _shots.Where(s => s.Node.Position.Z > ShotReach)) node.QueueFree();
        _shots.RemoveAll(s => s.Node.Position.Z > ShotReach);
    }

    private void Destroy(float dt)
    {
        Color team = _look.Color;
        if (!_wrecked && _view is not IHeavyView)
        {
            _wrecked = true;
            _view.Hide();
            _effects.SmallDeath(Vector3.Zero, team);
        }
        else if (!_wrecked && _view is IHeavyView heavy)
        {
            heavy.AdvanceFall(dt);
            if (_time >= heavy.FallTime)
            {
                _wrecked = true;
                heavy.BecomeWreck();
                if (heavy.Light) _effects.SmallDeath(Vector3.Zero, SkitterRenderer.Acid);
                else _effects.BigDeath(Vector3.Zero, team);
            }
            else if (heavy.Light)
            {
                if (heavy.Burns) _effects.ShellTrail(Vector3.Up * heavy.CenterHeight);
            }
            else if (_time >= _nextBurst)
            {
                _nextBurst += 0.22f;
                var offset = new Vector3((float)GD.RandRange(-1.2, 1.2), (float)GD.RandRange(-1.0, 1.4), (float)GD.RandRange(-1.2, 1.2));
                _effects.Rupture(Vector3.Up * heavy.CenterHeight + offset, team);
            }
        }
        float end = _view is IHeavyView fallen ? fallen.FallTime + WreckTime : 2.5f;
        if (_time >= end) Play(Act.Idle);
    }
}
