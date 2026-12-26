using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Mostra a simulação. Não decide nada do combate.</summary>
public partial class Main : Node3D
{
    public static readonly Color[] TeamColors = [new("2f74e6"), new("cc3a20")];
    public static readonly string[] TeamNames = ["Azul", "Vermelho"];

    private sealed record Scene(string Name, Func<IReadOnlyDictionary<string, UnitDef>, ulong, Battle> Create);

    private static readonly Scene[] Scenes =
    [
        new("Batalha pequena", Scenarios.SwarmVsGiants),
        new("Batalha das aranhas", Scenarios.SpidersVsMixed),
        new("Batalha grande", Scenarios.LargeBattle),
        new("Teste do Bastião", Scenarios.BastionVsGiants),
    ];

    private sealed record Shot(Projectile Projectile, MeshInstance3D Node, Vector3 Muzzle)
    {
        public bool Heavy => Projectile.Source.Def.SplashRadius > 0;
        public Vector3 Origin { get; } = Ground(Projectile.PrevPos);
        public float TrailLeft { get; set; }
    }

    private sealed class Dying { public required IHeavyView Mech; public required Color Team; public float Age, NextBurst; }

    private readonly TeamLook[] _teams = [new(TeamColors[0]), new(TeamColors[1])];
    private readonly BoxMesh _tracerMesh = new() { Size = new Vector3(0.07f, 0.07f, 1.1f) };
    private readonly BoxMesh _shellMesh = new() { Size = new Vector3(0.22f, 0.22f, 0.9f) };
    private readonly Dictionary<int, IUnitView> _views = [];
    private readonly Dictionary<int, Shot> _shots = [];
    private readonly SwarmRenderer?[] _swarms = new SwarmRenderer?[2];
    private readonly HashSet<int> _dead = [];
    private readonly List<Dying> _dying = [];
    private readonly RtsCamera _camera = new();
    private Effects _effects = null!;
    private Dictionary<string, UnitDef> _defs = [];
    private Battle _battle = null!;
    private Node3D _world = null!;
    private readonly Hud _hud = new();
    private Lab _lab = null!;
    private readonly ResultPanel _result = new();
    private float _sinceEnd;
    private float _speed = 1, _speedBeforePause = 1;
    private int _scene = Scenes.Length - 1; // a primeira depois do laboratório é a 0
    private ulong _seed = 1;
    private double _accumulator;

    // Além das opções de Automation: [--small|--spiders|--large|--bastion] [--seed=N] [--view=giro,inclinação,distância,x,z]. Sem escolher batalha, abre o laboratório.

    public override void _Ready()
    {
        _defs = UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/units.json"));
        BuildEnvironment();
        int scene = Array.FindIndex(["--small", "--spiders", "--large", "--bastion"], OS.GetCmdlineUserArgs().Contains);
        if (scene >= 0) _scene = scene;
        else
        {
            _lab.Show(true, true);
            _camera.ShowLab();
        }
        if (Automation.Argument("--view=") is { } view)
        {
            float[] v = Automation.Numbers(view);
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
        if (Automation.Argument("--seed=") is { } seed) _seed = ulong.Parse(seed);
        StartBattle();
        if (Automation.Running && GetParent() is Window)
            AddChild(new Automation(() => _battle.Finished, () => $"vencedor={_battle.Winner} ticks={_battle.Tick} hash={_battle.StateHash():x16}"));
    }

    /// <summary>Monta uma luta no laboratório e já começa.</summary>
    public void Simulate(IEnumerable<Lab.Placement> placements)
    {
        _lab.Fill(placements);
        _lab.Show(true, false);
        _camera.ShowLab();
        SetSpeed(1);
        StartBattle();
    }

    private void BuildEnvironment()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky
                {
                    SkyMaterial = new ProceduralSkyMaterial // céu encoberto
                    {
                        SkyTopColor = new Color("8b96a0"), SkyHorizonColor = new Color("b4b8b6"),
                        GroundHorizonColor = new Color("9a9b95"), GroundBottomColor = new Color("55564f"),
                    },
                },
                AmbientLightEnergy = 0.9f,
                TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6, TonemapExposure = 0.95f,
                GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.02f, GlowHdrThreshold = 1.3f,
                SsaoEnabled = true, SsaoRadius = 1.2f, SsaoIntensity = 2.5f,
                FogEnabled = true, FogLightColor = new Color("9ea29c"), FogDensity = 0.0042f, FogSkyAffect = 0.4f, FogSunScatter = 0.05f,
                AdjustmentEnabled = true, AdjustmentContrast = 1.06f, AdjustmentSaturation = 0.88f,
            },
        });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-38, -36, 0), LightColor = new Color("e8ebee"), LightEnergy = 1.5f, LightAngularDistance = 2.5f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 130,
        });
        AddChild(new Terrain());
        AddChild(new Village());
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));

        AddChild(_hud);
        _hud.SpeedChosen += SetSpeed;
        _hud.Repeat += StartBattle;
        _hud.Next += NextBattle;
        _hud.SceneToggled += NextScene;
        _hud.LabChosen += OpenLab;
        AddChild(_result);
        _result.AgainPressed += NextBattle; // outra semente: a mesma daria a mesma luta
        _result.BuildPressed += OpenLab;
        AddChild(_lab = new Lab(_defs.Values, TeamColors, TeamNames));
        _lab.Added += p => AddUnit(p);
        _lab.Removed += StartBattle;
        _lab.FightPressed += ToggleLabFight;
        SetSpeed(1);
    }

    private void StartBattle()
    {
        _world?.QueueFree();
        _views.Clear();
        _shots.Clear();
        _dead.Clear();
        _dying.Clear();
        _effects.Clear();
        _accumulator = 0;
        _sinceEnd = 0;
        _result.Visible = false;
        _world = new Node3D();
        AddChild(_world);
        _battle = _lab.Active ? new Battle(_seed) : Scenes[_scene].Create(_defs, _seed);
        _hud.ShowNextScene(Scenes[(_scene + 1) % Scenes.Length].Name);
        for (int t = 0; t < 2; t++)
        {
            int count = _lab.Active ? Lab.MaxPerTeam : _battle.Units.Count(u => u.Team == t && u.Def.Id == "swarm");
            _swarms[t] = count > 0 ? new SwarmRenderer(_teams[t], count) : null;
            if (_swarms[t] is { } swarm) _world.AddChild(swarm);
        }
        foreach (var u in _battle.Units) _views[u.Id] = CreateView(u);
        if (_lab.Active)
            foreach (var p in _lab.Placed) AddUnit(p);
    }

    private void AddUnit(Lab.Placement p)
    {
        var unit = _battle.AddUnit(p.Def, p.Team, p.Pos);
        _views[unit.Id] = CreateView(unit);
    }

    private void OpenLab()
    {
        if (!_lab.Active) _camera.ShowLab();
        _lab.Show(true, true);
        StartBattle();
    }

    private void ToggleLabFight()
    {
        if (!_lab.Active || _lab.Editing && !_lab.CanFight) return;
        _lab.Show(true, !_lab.Editing);
        StartBattle();
    }

    private IUnitView CreateView(Unit u)
    {
        switch (u.Def.Id)
        {
            case "swarm":
                return _swarms[u.Team]!.Add(Ground(u.Pos), Ground(u.Facing));
            case "giant":
                var giant = new GiantView(_teams[u.Team], Ground(u.Pos), Ground(u.Facing));
                _world.AddChild(giant);
                return giant;
            case "bastion":
                var bastion = new BastionView(_teams[u.Team], Ground(u.Pos), Ground(u.Facing));
                _world.AddChild(bastion);
                return bastion;
            case "tarantula":
                var tarantula = new TarantulaView(_teams[u.Team], Ground(u.Pos), Ground(u.Facing));
                _world.AddChild(tarantula);
                return tarantula;
            case "spider":
                var spider = new SpiderView(_teams[u.Team], Ground(u.Pos), Ground(u.Facing));
                _world.AddChild(spider);
                return spider;
            default:
                throw new KeyNotFoundException($"Unidade sem modelo: {u.Def.Id}");
        }
    }

    public override void _Process(double delta)
    {
        // Limite evita que um travamento gere uma avalanche de passos.
        float realDt = (float)Mathf.Min(delta, 0.25), dt = realDt * _speed;
        if (!_lab.Editing) _accumulator += dt;
        while (_accumulator >= Battle.Dt)
        {
            _accumulator -= Battle.Dt;
            _battle.Step();
        }
        Draw(_battle.Finished ? 1f : (float)(_accumulator / Battle.Dt), dt);
        // Deixa a última explosão aparecer antes do resumo.
        if (_battle.Finished && !_result.Visible && (_sinceEnd += realDt) > 1.5f) _result.Display(_battle, _lab.Active);
    }

    private void Draw(float alpha, float dt)
    {
        foreach (var u in _battle.Units)
        {
            var mech = _views[u.Id];
            if (!u.Alive)
            {
                if (_dead.Add(u.Id)) StartDeath(u, mech);
                continue;
            }
            Vector3 velocity = _battle.Finished ? Vector3.Zero : Ground(u.Pos - u.PrevPos) / Battle.Dt;
            mech.Animate(Ground(u.PrevPos).Lerp(Ground(u.Pos), alpha), velocity, Ground(u.Facing), dt);
            foreach (var foot in mech.Footfalls) _effects.FootDust(foot, mech.StepWeight);
        }
        foreach (var swarm in _swarms) swarm?.Flush();
        DrawShots(alpha);
        DrawDying(dt);

        if (_lab.Editing)
        {
            _hud.ShowStatus($"Laboratório   Azul {_lab.Count(0)}  x  {_lab.Count(1)} Vermelho"
                + "\n[Clique] adicionar  [Arrastar] fileira\n[WASD] mover  [Roda] zoom  [Botão direito] girar");
            return;
        }
        _hud.ShowStatus($"Azul {_battle.AliveCount(0)}  x  {_battle.AliveCount(1)} Vermelho   {_battle.Tick * Battle.Dt:F1}s"
            + "\n[WASD] mover  [Roda] zoom  [Botão direito] girar");
    }

    private void StartDeath(Unit u, IUnitView view)
    {
        if (view is IHeavyView heavy)
        {
            heavy.StartFall();
            _dying.Add(new Dying { Mech = heavy, Team = _teams[u.Team].Color });
            return;
        }
        view.Hide();
        _effects.SmallDeath(Ground(u.Pos), _teams[u.Team].Color);
    }

    /// <summary>Unidades grandes caem com explosões menores antes da principal.</summary>
    private void DrawDying(float dt)
    {
        foreach (var d in _dying)
        {
            d.Age += dt;
            d.Mech.AdvanceFall(dt);
            if (d.Age >= d.Mech.FallTime)
            {
                d.Mech.BecomeWreck();
                _effects.BigDeath(d.Mech.Position, d.Team);
            }
            else if (d.Age >= d.NextBurst)
            {
                d.NextBurst += 0.22f;
                var offset = new Vector3((float)GD.RandRange(-1.2, 1.2), (float)GD.RandRange(-1.0, 1.4), (float)GD.RandRange(-1.2, 1.2));
                _effects.Rupture(d.Mech.Position + Vector3.Up * d.Mech.CenterHeight + offset, d.Team);
            }
        }
        _dying.RemoveAll(d => d.Age >= d.Mech.FallTime);
    }

    private void DrawShots(float alpha)
    {
        var live = new HashSet<int>();
        // Ao fim da luta a simulação para; sem isto os tiros ficariam congelados no ar.
        foreach (var p in _battle.Finished ? [] : _battle.Projectiles)
        {
            live.Add(p.Id);
            if (!_shots.TryGetValue(p.Id, out var shot)) _shots[p.Id] = shot = Launch(p);

            Vector3 before = shot.Node.Position;
            Vector3 now = ShotPosition(shot, Ground(p.PrevPos).Lerp(Ground(p.Pos), alpha));
            shot.Node.Position = now;
            Vector3 path = now - before;
            if (path.LengthSquared() > 0.0001f) shot.Node.Basis = Basis.LookingAt(path);
            if (!shot.Heavy) continue;
            // Rastro por distância, para não depender do FPS.
            const float spacing = 0.35f;
            shot.TrailLeft += path.Length();
            for (; shot.TrailLeft >= spacing; shot.TrailLeft -= spacing)
                _effects.ShellTrail(now - path.Normalized() * shot.TrailLeft);
        }
        foreach (int id in _shots.Keys.Where(id => !live.Contains(id)).ToList())
        {
            var shot = _shots[id];
            shot.Node.QueueFree();
            _shots.Remove(id);
            if (_battle.Finished && _battle.Projectiles.Contains(shot.Projectile)) continue; // não chegou a acertar
            Vector3 hit = ShotPosition(shot, Ground(shot.Projectile.Pos));
            if (shot.Heavy) _effects.ShellHit(hit);
            else
            {
                // O tiro acerta a superfície do alvo, não o centro.
                Vector3 back = (shot.Muzzle - hit).Normalized();
                float r = shot.Projectile.Target.Def.Radius * 0.7f;
                var spread = new Vector3((float)GD.RandRange(-r, r), (float)GD.RandRange(-r, r), (float)GD.RandRange(-r, r)) * 0.6f;
                _effects.BulletHit(hit + back * r + spread, back);
            }
        }
    }

    private Shot Launch(Projectile p)
    {
        bool heavy = p.Source.Def.SplashRadius > 0;
        var look = _teams[p.Source.Team];
        Vector3 muzzle = _views[p.Source.Id].Fire();
        var node = new MeshInstance3D
        {
            Mesh = heavy ? _shellMesh : _tracerMesh, MaterialOverride = heavy ? look.Shell : look.Tracer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = muzzle,
        };
        _world.AddChild(node);
        _effects.MuzzleFlash(muzzle, Ground(p.Source.Facing), heavy ? new Color("ffa050") : look.Color.Lightened(0.3f), heavy);
        return new Shot(p, node, muzzle);
    }

    /// <summary>A simulação é plana: o desvio leva o tiro da boca do cano até a altura do alvo.</summary>
    private Vector3 ShotPosition(Shot shot, Vector3 flat)
    {
        var target = shot.Projectile.Target;
        float done = flat.DistanceTo(shot.Origin), left = flat.DistanceTo(Ground(target.Pos));
        Vector3 start = shot.Muzzle - shot.Origin, end = Vector3.Up * _views[target.Id].CenterHeight;
        return flat + start.Lerp(end, done / Mathf.Max(done + left, 0.001f));
    }

    private static Vector3 Ground(Vec2 v) => new(v.X, 0, v.Y);

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Automation.Running || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.R: StartBattle(); break;
            case Key.N: NextBattle(); break;
            case Key.T: NextScene(); break;
            case Key.L: OpenLab(); break;
            case Key.Enter or Key.KpEnter: ToggleLabFight(); break;
            case Key.Space: SetSpeed(0); break;
            case Key.Key1: SetSpeed(1); break;
            case Key.Key2: SetSpeed(2); break;
            case Key.Key4: SetSpeed(4); break;
        }
    }

    /// <summary>Pausar de novo retoma a velocidade anterior.</summary>
    private void SetSpeed(float speed)
    {
        if (speed > 0) _speedBeforePause = speed;
        else if (_speed == 0) speed = _speedBeforePause;
        _speed = _effects.Speed = speed;
        _hud.ShowSpeed(speed);
    }

    private void NextBattle()
    {
        _seed++;
        StartBattle();
    }

    private void NextScene()
    {
        if (_lab.Active) _camera.ShowBattle();
        _lab.Show(false, false);
        _scene = (_scene + 1) % Scenes.Length;
        StartBattle();
    }
}
