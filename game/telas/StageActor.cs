using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

public enum Act { Idle, Walk, Run, Fire, Pounce, Destroy, Clip }

/// <summary>Um boneco no palco: faz uma ação do jogo ou toca uma animação do arquivo, sem sair do lugar.</summary>
public partial class StageActor : Node3D
{
    private const float ShotReach = 14;
    private static readonly Vector3 Facing = Vector3.Back;

    private readonly Effects _effects;
    private readonly BoxMesh _tracerMesh = new() { Size = new Vector3(0.07f, 0.07f, 1.1f) };
    private readonly BoxMesh _shellMesh = new() { Size = new Vector3(0.22f, 0.22f, 0.9f) };
    private readonly List<(MeshInstance3D Node, float Speed)> _shots = [];
    // Quem anda desloca este nó para trás: o boneco caminha de verdade sem sair do palco.
    private Node3D _carrier = new();
    private IUnitView _view = null!;
    private readonly UnitDef _def;
    private Act _act;
    private float _time, _nextShot;
    private bool _wrecked;

    public Edition Edition { get; }
    public TeamLook Look { get; set; }
    /// <summary>Lugar no palco. Muda com a câmera, para dois bonecos ficarem sempre lado a lado na tela.</summary>
    public Vector3 Spot { get; set; }
    public float Walked { get; private set; }
    public RawView? Raw => _view as RawView;
    public float CenterHeight => _view.CenterHeight;
    /// <summary>Tamanho usado para enquadrar.</summary>
    public float Size => Mathf.Max(Mathf.Max(_view.CenterHeight, _def.Radius * 1.9f), _view.Extent);

    public StageActor(Edition edition, TeamLook look, Effects effects)
    {
        (Edition, _def, Look, _effects) = (edition, edition.Def, look, effects);
        AddChild(_carrier);
    }

    private Aabb? _box;

    /// <summary>O tamanho do arquivo do modelo: no jogo cada boneco varia um pouco, e a medida mudaria a cada vez.</summary>
    public Aabb Measure()
    {
        if (_box is { } known) return known;
        var raw = new RawView(Edition.Key, Vector3.Zero, Vector3.Forward);
        AddChild(raw);
        _box = Stage.Measure(raw);
        raw.Free();
        return _box.Value;
    }

    public void Play(Act act, string clip = "")
    {
        (_act, _time, Walked, _nextShot, _wrecked) = (act, 0, 0, 0.3f + _def.WindupTicks * Battle.Dt, false);
        foreach (var (node, _) in _shots) node.QueueFree();
        _shots.Clear();
        RemoveChild(_carrier);
        _carrier.QueueFree();
        AddChild(_carrier = new Node3D());
        if (act == Act.Clip)
        {
            var raw = new RawView(Edition.Key, Spot, Facing);
            _carrier.AddChild(raw);
            _view = raw;
            raw.Play(clip);
            return;
        }
        _view = UnitModels.Create(_carrier, _def.Id, Spot, Facing);
    }

    public void Advance(float dt)
    {
        _time += dt;
        if (_act == Act.Clip)
        {
            ((Node3D)_view).Position = Spot;
            Raw!.Advance(dt);
            return;
        }
        if (_act == Act.Destroy) Destroy(dt);
        else
        {
            float speed = _act switch
            {
                Act.Walk => _view is CorredorView ? CorredorView.WalkStride : _def.Speed,
                Act.Run => _def.Speed,
                Act.Pounce => Bounding(),
                _ => 0,
            };
            Walked += speed * dt;
            Vector3 position = Facing * Walked;
            _carrier.Position = -position;
            if (_view is CorredorView runner && _act == Act.Pounce)
                runner.Leaping = Beat is >= Charge and < Contact;
            bool windup = _act == Act.Fire && _time >= _nextShot - _def.WindupTicks * Battle.Dt;
            if (_view is CorredorView biter) biter.Biting = windup; // como na batalha: a mordida toca desde o começo
            _view.Animate(Spot + position, Facing * speed, Facing, dt);
            foreach (var foot in _view.Footfalls) _effects.FootDust(foot - position, _view.StepWeight * 0.4f);
        }
        if (_act == Act.Fire && _time >= _nextShot) Shoot();
        MoveShots(dt);
    }

    // O bote no palco, em segundos: corre, salta sem parar, aterrissa e recomeça.
    private const float Charge = 0.9f, Contact = Charge + 13 / 30f, Cycle = Contact + 1.2f;
    private float Beat => _time % Cycle;
    private float Bounding() => Beat < Contact ? _def.Speed : 0;

    private void Shoot()
    {
        _nextShot = _time + _def.ShotTicks * Battle.Dt;
        bool heavy = _def.SplashRadius > 0;
        Vector3 muzzle = _view.Fire();
        if (_def.Melee) return;
        var node = new MeshInstance3D
        {
            Mesh = heavy ? _shellMesh : _tracerMesh, MaterialOverride = heavy ? Look.Shell : Look.Tracer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = muzzle, Basis = Basis.LookingAt(Facing),
        };
        AddChild(node);
        _shots.Add((node, _def.ProjectileSpeed));
        _effects.MuzzleFlash(muzzle, Facing, heavy ? new Color("ffa050") : Look.Color.Lightened(0.3f), heavy);
    }

    private void MoveShots(float dt)
    {
        foreach (var (node, speed) in _shots) node.Position += Facing * speed * dt;
        foreach (var (node, _) in _shots.Where(s => s.Node.Position.Z > ShotReach)) node.QueueFree();
        _shots.RemoveAll(s => s.Node.Position.Z > ShotReach);
    }

    private void Destroy(float dt)
    {
        if (!_wrecked)
        {
            _wrecked = true;
            _view.Hide();
            _effects.SmallDeath(Spot, Look.Color);
        }
        // Repete a queda, para dar tempo de olhar com calma.
        if (_time >= 2.5f) Play(Act.Destroy);
    }
}
