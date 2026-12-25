using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using RobotChess.Sim;

namespace RobotChess;

/// <summary>Mostra a simulação. Não decide nada do combate.</summary>
public partial class Main : Node3D
{
    private static readonly Color[] TeamColors = [new("2f74e6"), new("cc3a20")];
    private static readonly string[] TeamNames = ["Azul", "Vermelho"];

    private sealed record Shot(Projectile Projectile, MeshInstance3D Node, Vector3 Muzzle)
    {
        public bool Heavy => Projectile.Source.Def.SplashRadius > 0;
        public Vector3 Origin { get; } = Ground(Projectile.PrevPos);
        public float TrailLeft { get; set; }
    }

    private sealed class Dying { public required GiantView Mech; public required Color Team; public float Age, NextBurst; }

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
    private float _speed = 1, _speedBeforePause = 1;
    private bool _large;
    private ulong _seed = 1;
    private double _accumulator;

    // Verificação automática: godot -- --capture=PASTA [--view=giro,inclinação,distância,x,z] [--every=segundos] [--seed=N] [--large] [--stop=segundos]
    private string? _captureDir;
    private double _worstFrame, _clock, _endClock, _nextCapture, _captureEvery = 3, _stopAfter = double.MaxValue;

    public override void _Ready()
    {
        _defs = UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/units.json"));
        _large = OS.GetCmdlineUserArgs().Contains("--large");
        BuildEnvironment();
        _captureDir = Argument("--capture=");
        if (_captureDir != null) GetWindow().Unfocusable = true; // não rouba o teclado de quem está usando o PC
        if (Argument("--view=") is { } view)
        {
            float[] v = [.. view.Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture))];
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
        if (Argument("--every=") is { } every) _captureEvery = double.Parse(every, CultureInfo.InvariantCulture);
        if (Argument("--stop=") is { } stop) _stopAfter = double.Parse(stop, CultureInfo.InvariantCulture);
        if (Argument("--seed=") is { } seed) _seed = ulong.Parse(seed);
        StartBattle();
    }

    private static string? Argument(string prefix) =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(prefix))?[prefix.Length..];

    private void BuildEnvironment()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky
                {
                    SkyMaterial = new PanoramaSkyMaterial { Panorama = GD.Load<Texture2D>("res://assets/polyhaven/goegap_road.hdr") },
                },
                AmbientLightEnergy = 0.5f,
                TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6, TonemapExposure = 0.95f,
                GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.02f, GlowHdrThreshold = 1.3f,
                SsaoEnabled = true, SsaoRadius = 1.2f, SsaoIntensity = 2.5f,
                FogEnabled = true, FogLightColor = new Color("d2b08c"), FogDensity = 0.0035f, FogSkyAffect = 0.4f, FogSunScatter = 0.25f,
                AdjustmentEnabled = true, AdjustmentContrast = 1.06f, AdjustmentSaturation = 1f,
            },
        });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-26, -36, 0), LightColor = new Color("ffe0bd"), LightEnergy = 2.6f, LightAngularDistance = 0.6f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 130,
        });
        AddChild(new Desert());
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));

        AddChild(_hud);
        _hud.SpeedChosen += SetSpeed;
        _hud.Repeat += StartBattle;
        _hud.Next += NextBattle;
        _hud.SizeToggled += ToggleSize;
        _hud.ShowSize(_large);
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
        _world = new Node3D();
        AddChild(_world);
        _battle = _large ? Scenarios.LargeBattle(_defs, _seed) : Scenarios.SwarmVsGiants(_defs, _seed);
        for (int t = 0; t < 2; t++)
        {
            int count = _battle.Units.Count(u => u.Team == t && u.Def.Id == "swarm");
            _swarms[t] = count > 0 ? new SwarmRenderer(_teams[t], count) : null;
            if (_swarms[t] is { } swarm) _world.AddChild(swarm);
        }
        foreach (var u in _battle.Units) _views[u.Id] = CreateView(u);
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
            default:
                throw new KeyNotFoundException($"Unidade sem modelo: {u.Def.Id}");
        }
    }

    public override void _Process(double delta)
    {
        // Limite evita que um travamento gere uma avalanche de passos.
        float realDt = (float)Mathf.Min(delta, 0.25), dt = realDt * _speed;
        _accumulator += dt;
        while (_accumulator >= Battle.Dt)
        {
            _accumulator -= Battle.Dt;
            _battle.Step();
        }
        Draw(_battle.Finished ? 1f : (float)(_accumulator / Battle.Dt), dt);
        if (_captureDir != null) Capture(realDt);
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
            foreach (var foot in mech.Footfalls) _effects.FootDust(foot);
        }
        foreach (var swarm in _swarms) swarm?.Flush();
        DrawShots(alpha);
        DrawDying(dt);

        string result = !_battle.Finished ? ""
            : _battle.Winner == Battle.Draw ? "\nEmpate" : $"\n{TeamNames[_battle.Winner]} venceu";
        _hud.ShowStatus($"Azul {_battle.AliveCount(0)}  x  {_battle.AliveCount(1)} Vermelho   {_battle.Tick * Battle.Dt:F1}s{result}"
            + "\n[WASD] mover  [Roda] zoom  [Botão direito ou Q/E] girar");
    }

    private void StartDeath(Unit u, IUnitView view)
    {
        if (view is GiantView giant)
        {
            giant.StartFall();
            _dying.Add(new Dying { Mech = giant, Team = _teams[u.Team].Color });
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
        if (_captureDir != null || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.R: StartBattle(); break;
            case Key.N: NextBattle(); break;
            case Key.T: ToggleSize(); break;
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

    private void ToggleSize()
    {
        _large = !_large;
        _hud.ShowSize(_large);
        StartBattle();
    }

    /// <summary>Salva imagens em intervalos e fecha 3 s após o fim, para incluir as últimas explosões.</summary>
    private async void Capture(float dt)
    {
        _clock += dt;
        if (_clock > 1 && _clock - dt > 1) _worstFrame = Mathf.Max(_worstFrame, dt);
        if (_battle.Finished) _endClock += dt;
        bool last = _endClock > 3 || _clock > _stopAfter;
        if (_clock < _nextCapture && !last) return;
        _nextCapture = _clock + _captureEvery;
        string file = $"{_captureDir}/{(int)(_clock * 100):D5}.png";
        if (last) _captureDir = null;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(file);
        if (!last) return;
        GD.Print($"pior quadro {_worstFrame * 1000:F1} ms\nFIM vencedor={_battle.Winner} ticks={_battle.Tick} hash={_battle.StateHash():x16}");
        GetTree().Quit();
    }
}
