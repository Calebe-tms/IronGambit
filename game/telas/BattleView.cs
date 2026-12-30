using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Desenha uma batalha: unidades, tiros e quedas. Não decide nada do combate.</summary>
public partial class BattleView : Node3D
{
    private sealed record Shot(Projectile Projectile, MeshInstance3D Node, Vector3 Muzzle)
    {
        public bool Missile => Projectile.Source.Def.Id == "stingwing";
        public bool Heavy => Projectile.Source.Def.SplashRadius > 0 || Projectile.Source.Def.Damage >= 60;
        public Vector3 Origin { get; } = Ground(Projectile.PrevPos);
        public float TrailLeft { get; set; }
    }

    private sealed class Dying { public required IHeavyView View; public required Color Team; public float Age, NextBurst; }

    private readonly Battle _battle;
    private readonly TeamLook[] _teams;
    private readonly Effects _effects;
    private readonly BoxMesh _tracerMesh = new() { Size = new Vector3(0.07f, 0.07f, 1.1f) };
    private readonly BoxMesh _shellMesh = new() { Size = new Vector3(0.22f, 0.22f, 0.9f) };
    private readonly Dictionary<int, (Unit Unit, IUnitView View)> _live = [];
    private readonly Dictionary<int, IUnitView> _views = []; // inclui os mortos, para os tiros em voo
    private readonly Dictionary<int, Shot> _shots = [];
    private readonly SwarmRenderer[] _swarms = new SwarmRenderer[2];
    private readonly List<Dying> _dying = [];
    private readonly SkitterRenderer _skitters;
    private readonly List<(Node3D Node, float Left)> _wrecks = [];

    /// <summary>Quanto tempo uma carcaça fica no campo.</summary>
    public float WreckSeconds { get; init; } = float.PositiveInfinity;

    public BattleView(Battle battle, TeamLook[] teams, Effects effects, int swarmCapacity)
    {
        (_battle, _teams, _effects) = (battle, teams, effects);
        for (int t = 0; t < 2; t++) AddChild(_swarms[t] = new SwarmRenderer(teams[t], swarmCapacity));
        AddChild(_skitters = new SkitterRenderer(swarmCapacity * 2));
        Sync();
    }

    /// <summary>Chamar depois de cada passo da simulação: cria quem chegou e derruba quem morreu.</summary>
    public void Sync()
    {
        foreach (var (id, (unit, view)) in _live.ToArray())
        {
            if (unit.Alive) continue;
            _live.Remove(id);
            if (unit.Hp > 0) Discard(view); // vendida
            else Die(unit, view);
        }
        foreach (var u in _battle.Units)
        {
            if (!u.Alive || _views.ContainsKey(u.Id)) continue;
            var view = CreateView(u);
            _views[u.Id] = view;
            _live[u.Id] = (u, view);
        }
    }

    private static void Discard(IUnitView view)
    {
        view.Hide();
        if (view is Node node) node.QueueFree();
    }

    private IUnitView CreateView(Unit u)
    {
        var look = _teams[u.Team];
        Vector3 position = Ground(u.Pos), facing = Ground(u.Facing);
        if (u.Structure != null) return Added(new StructureView(look, u));
        return u.Def.Id switch
        {
            "swarm" => _swarms[u.Team].Add(position, facing),
            "giant" => Added(new GiantView(look, position, facing)),
            "spider" => Added(new SpiderView(look, position, facing)),
            "bastion" => Added(new BastionView(look, position, facing)),
            "tarantula" => Added(new TarantulaView(look, position, facing)),
            "soldier" => Added(new SoldierView(look, position, facing)),
            "rifleman" => Added(new RiflemanView(position, facing)),
            "skitterling" => _skitters.Add(position, facing),
            "stingwing" => Added(new StingwingView(position, facing)),
            "boomstrider" => Added(new BoomstriderView(position, facing)),
            "collector" => Added(new CollectorView(look, u)),
            _ => throw new KeyNotFoundException($"Unidade sem modelo: {u.Def.Id}"),
        };

        IUnitView Added<T>(T node) where T : Node3D, IUnitView
        {
            AddChild(node);
            return node;
        }
    }

    public void Draw(float alpha, float dt)
    {
        foreach (var (u, view) in _live.Values)
        {
            Vector3 velocity = _battle.Finished ? Vector3.Zero : Ground(u.Pos - u.PrevPos) / Battle.Dt;
            if (view is RiflemanView rifleman) rifleman.Kneeling = u.Anchoring > 0;
            if (view is StingwingView stingwing) stingwing.Charging = u.Windup > 0;
            if (view is BoomstriderView strider) strider.Prepare(u.Bracing > 0, u.Charging > 0);
            view.Animate(Ground(u.PrevPos).Lerp(Ground(u.Pos), alpha), velocity, Ground(u.Facing), dt);
            (view as BoomstriderView)?.Blow(_effects, dt);
            foreach (var foot in view.Footfalls) _effects.FootDust(foot, view.StepWeight);
        }
        foreach (var swarm in _swarms) swarm.Flush();
        _skitters.Flush();
        DrawShots(alpha);
        DrawDying(dt);
    }

    private void Die(Unit u, IUnitView view)
    {
        if (view is IHeavyView heavy && u.Structure?.Kind != StructureKind.Wall)
        {
            heavy.StartFall();
            if (heavy.Light) _effects.BulletHit(heavy.Position + Vector3.Up * heavy.CenterHeight, Vector3.Up);
            _dying.Add(new Dying { View = heavy, Team = _teams[u.Team].Color });
            return;
        }
        _effects.SmallDeath(Ground(u.Pos), u.Def.Id == "skitterling" ? SkitterRenderer.Acid : _teams[u.Team].Color);
        Discard(view);
    }

    /// <summary>Unidades grandes caem com explosões menores antes da principal.</summary>
    private void DrawDying(float dt)
    {
        foreach (var d in _dying)
        {
            d.Age += dt;
            d.View.AdvanceFall(dt);
            if (d.Age >= d.View.FallTime)
            {
                d.View.BecomeWreck();
                if (d.View.Light)
                {
                    _effects.SmallDeath(d.View.Position, SkitterRenderer.Acid);
                    Discard(d.View);
                    continue;
                }
                _effects.BigDeath(d.View.Position, d.Team);
                if (d.View is Node3D node) _wrecks.Add((node, WreckSeconds));
            }
            else if (d.View.Light)
            {
                for (; d.NextBurst <= d.Age; d.NextBurst += 0.04f)
                    if (d.View.Burns) _effects.ShellTrail(d.View.Position + Vector3.Up * d.View.CenterHeight);
            }
            else if (d.Age >= d.NextBurst)
            {
                d.NextBurst += 0.22f;
                var offset = new Vector3((float)GD.RandRange(-1.2, 1.2), (float)GD.RandRange(-1.0, 1.4), (float)GD.RandRange(-1.2, 1.2));
                _effects.Rupture(d.View.Position + Vector3.Up * d.View.CenterHeight + offset, d.Team);
            }
        }
        _dying.RemoveAll(d => d.Age >= d.View.FallTime);
        for (int i = _wrecks.Count - 1; i >= 0; i--)
        {
            var (node, left) = _wrecks[i];
            _wrecks[i] = (node, left - dt);
            if (left > dt) continue;
            node.QueueFree();
            _wrecks.RemoveAt(i);
        }
    }

    private void DrawShots(float alpha)
    {
        var flying = new HashSet<int>();
        // Ao fim da luta a simulação para; sem isto os tiros ficariam congelados no ar.
        foreach (var p in _battle.Finished ? [] : _battle.Projectiles)
        {
            flying.Add(p.Id);
            if (!_shots.TryGetValue(p.Id, out var shot)) _shots[p.Id] = shot = Launch(p);

            Vector3 before = shot.Node.Position;
            Vector3 now = ShotPosition(shot, Ground(p.PrevPos).Lerp(Ground(p.Pos), alpha));
            shot.Node.Position = now;
            Vector3 path = now - before;
            if (shot.Missile) MissileFlight.Aim(shot.Node, path);
            else if (path.LengthSquared() > 0.0001f) shot.Node.Basis = Basis.LookingAt(path);
            // Rastro por distância, para não depender do FPS.
            if (p.Source.Def.Melee) continue;
            float spacing = shot.Missile ? 0.13f : shot.Heavy ? 0.35f : 0.9f;
            shot.TrailLeft += path.Length();
            for (; shot.TrailLeft >= spacing; shot.TrailLeft -= spacing)
            {
                Vector3 at = now - path.Normalized() * shot.TrailLeft;
                if (shot.Missile) _effects.MissileTrail(at - path.Normalized() * 0.2f, SkitterRenderer.Acid);
                else if (shot.Heavy) _effects.ShellTrail(at);
                else _effects.Tracer(at, path.Normalized(), _teams[p.Source.Team].Color);
            }
        }
        foreach (int id in _shots.Keys.Where(id => !flying.Contains(id)).ToList())
        {
            var shot = _shots[id];
            shot.Node.QueueFree();
            _shots.Remove(id);
            if (_battle.Finished && _battle.Projectiles.Contains(shot.Projectile)) continue; // não chegou a acertar
            Vector3 hit = ShotPosition(shot, Ground(shot.Projectile.Pos));
            if (shot.Projectile.Factor > 0 && shot.Projectile.Target.Alive && _views.GetValueOrDefault(shot.Projectile.Target.Id) is StingwingView struck)
                struck.Hit(hit - shot.Muzzle, shot.Projectile.Source.Def.Damage);
            if (shot.Projectile.Source.Def.Melee) continue;
            if (shot.Missile) _effects.MissileHit(hit, SkitterRenderer.Acid);
            else if (shot.Heavy) _effects.ShellHit(hit);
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
        var look = _teams[p.Source.Team];
        Vector3 muzzle = _views.TryGetValue(p.Source.Id, out var view) && p.Source.Alive ? view.Fire()
            : Ground(p.PrevPos) + Vector3.Up * (view?.CenterHeight ?? 1);
        if (p.Source.Def.Id == "stingwing")
        {
            var missile = new Shot(p, MissileFlight.Create(muzzle), muzzle);
            AddChild(missile.Node);
            MissileFlight.Aim(missile.Node, Ground(p.Source.Facing));
            _effects.MissileLaunch(muzzle, Ground(p.Source.Facing), SkitterRenderer.Acid);
            return missile;
        }
        var shot = new Shot(p, new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = muzzle }, muzzle);
        // Mordida: só o bote de quem ataca, sem bala nem clarão.
        shot.Node.Visible = !p.Source.Def.Melee;
        shot.Node.Mesh = shot.Heavy ? _shellMesh : _tracerMesh;
        shot.Node.MaterialOverride = shot.Heavy ? look.Shell : look.Tracer;
        AddChild(shot.Node);
        if (!p.Source.Def.Melee) _effects.MuzzleFlash(muzzle, Ground(p.Source.Facing), shot.Heavy ? new Color("ffa050") : look.Color.Lightened(0.3f), shot.Heavy);
        return shot;
    }

    /// <summary>A simulação é plana: o desvio leva o tiro da boca do cano até a altura do alvo.</summary>
    private Vector3 ShotPosition(Shot shot, Vector3 flat)
    {
        var target = shot.Projectile.Target;
        float done = flat.DistanceTo(shot.Origin), left = flat.DistanceTo(Ground(target.Pos));
        float height = _views.TryGetValue(target.Id, out var view) ? view.CenterHeight : 1;
        Vector3 start = shot.Muzzle - shot.Origin, end = Vector3.Up * height;
        float share = done / Mathf.Max(done + left, 0.001f);
        Vector3 at = flat + start.Lerp(end, share);
        return shot.Missile ? at + MissileFlight.Offset(share, Ground(target.Pos) - shot.Origin, shot.Projectile.Id) : at;
    }

    public static Vector3 Ground(Vec2 v) => new(v.X, 0, v.Y);
}
