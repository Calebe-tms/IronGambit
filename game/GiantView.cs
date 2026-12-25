using System.Collections.Generic;
using System.Linq;
using Godot;

namespace RobotChess;

/// <summary>Mecha pesado com esqueleto: anda, gira o tronco para mirar e lança mísseis dos ombros.</summary>
public partial class GiantView : Node3D, IUnitView
{
    private const float ModelScale = 0.32f;
    private const string Idle = "a4IdlePose", Walk = "a5WalkCycle", Fall = "b2DeathFallDown1";
    // Bocas dos lançadores na pose de repouso do modelo.
    private static readonly Vector3[] Launchers = [new(1.79f, 13.9f, 2.1f), new(-1.79f, 13.4f, 2.0f)];

    private readonly Skeleton3D _skeleton;
    private readonly AnimationPlayer _player;
    private readonly List<ShaderMaterial> _materials = [];
    private readonly int _torso;
    private readonly (int Bone, float Ground)[] _feet;
    private readonly bool[] _raised = new bool[2];
    private readonly List<Vector3> _footfalls = [];
    private readonly float _walkSpeed;
    private Vector3 _velocity;
    private float _heading, _aim, _recoil;
    private int _nextLauncher;

    public float CenterHeight => 3.1f;
    public IEnumerable<Vector3> Footfalls => _footfalls;
    /// <summary>Duração da queda, em segundos.</summary>
    public float FallTime { get; }

    public GiantView(TeamLook look, Vector3 position, Vector3 facing)
    {
        var model = GD.Load<PackedScene>("res://assets/models/medium_mech_striker.glb").Instantiate<Node3D>();
        model.Scale = Vector3.One * ModelScale;
        model.RotationDegrees = new Vector3(0, 180, 0); // o modelo olha para +Z
        AddChild(model);
        foreach (var mesh in model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
        {
            var material = look.Repaint("giant", mesh.Mesh.SurfaceGetMaterial(0));
            mesh.MaterialOverride = material;
            _materials.Add(material);
        }
        _skeleton = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0];
        _torso = Bone("UpperTorso");
        _feet = [.. new[] { "Foot_L", "Foot_R" }.Select(Bone).Select(b => (b, _skeleton.GetBoneGlobalRest(b).Origin.Y))];

        _player = (AnimationPlayer)model.FindChildren("*", "AnimationPlayer", true, false)[0];
        _player.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual;
        _player.PlaybackDefaultBlendTime = 0.25;
        foreach (string name in (string[])[Idle, Walk]) _player.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear;
        FallTime = (float)_player.GetAnimation(Fall).Length;
        _walkSpeed = MeasureWalkSpeed();
        _player.Play(Idle);
        _player.Seek(GD.Randf() * 8, true); // cada um respira em um momento diferente

        _heading = _aim = Motion.Yaw(facing);
        Animate(position, Vector3.Zero, facing, 0);
    }

    private int Bone(string prefix) =>
        Enumerable.Range(0, _skeleton.GetBoneCount()).First(i => _skeleton.GetBoneName(i).ToString().StartsWith(prefix));

    /// <summary>Velocidade em que os pés não deslizam, medida na versão da caminhada que desloca o modelo.</summary>
    private float MeasureWalkSpeed()
    {
        var walk = _player.GetAnimation(Walk + "RootMotion");
        float distance = 0;
        for (int t = 0; t < walk.GetTrackCount(); t++)
        {
            if (walk.TrackGetType(t) != Animation.TrackType.Position3D || walk.TrackGetKeyCount(t) < 2) continue;
            Vector3 first = walk.TrackGetKeyValue(t, 0).AsVector3(), last = walk.TrackGetKeyValue(t, walk.TrackGetKeyCount(t) - 1).AsVector3();
            distance = Mathf.Max(distance, first.DistanceTo(last));
        }
        return Mathf.Max(0.5f, distance * ModelScale / (float)walk.Length);
    }

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        _velocity = _velocity.Lerp(velocity, Motion.Smooth(8, dt));
        float speed = _velocity.Length();
        bool walking = speed > 0.3f;
        _heading = Mathf.LerpAngle(_heading, Motion.Yaw(walking ? _velocity : facing), Motion.Smooth(2.5f, dt));
        _aim = Mathf.LerpAngle(_aim, Motion.Yaw(facing), Motion.Smooth(5, dt));
        _recoil *= 1 - Motion.Smooth(5, dt);
        Transform = new Transform3D(new Basis(Vector3.Up, _heading), position);

        string wanted = walking ? Walk : Idle;
        if (_player.CurrentAnimation != wanted) _player.Play(wanted);
        _player.Advance(dt * (walking ? speed / _walkSpeed : 1));
        TurnTorso(Mathf.Wrap(_aim - _heading, -Mathf.Pi, Mathf.Pi), _recoil * -0.12f);
        FindFootfalls(walking);
    }

    /// <summary>Gira o tronco por cima da animação, em volta do eixo vertical do modelo.</summary>
    private void TurnTorso(float yaw, float pitch)
    {
        var parent = _skeleton.GetBoneGlobalPose(_skeleton.GetBoneParent(_torso)).Basis.GetRotationQuaternion();
        var turn = new Quaternion(Vector3.Up, yaw) * new Quaternion(Vector3.Right, pitch);
        _skeleton.SetBonePoseRotation(_torso, parent.Inverse() * turn * parent * _skeleton.GetBonePoseRotation(_torso));
    }

    private void FindFootfalls(bool walking)
    {
        _footfalls.Clear();
        for (int i = 0; i < _feet.Length; i++)
        {
            Vector3 foot = _skeleton.GetBoneGlobalPose(_feet[i].Bone).Origin;
            float lift = foot.Y - _feet[i].Ground;
            if (lift > 0.6f) _raised[i] = true;
            else if (_raised[i] && lift < 0.2f)
            {
                _raised[i] = false;
                if (walking) _footfalls.Add((_skeleton.GlobalTransform * foot) with { Y = 0 });
            }
        }
    }

    public Vector3 Fire()
    {
        Vector3 rest = Launchers[_nextLauncher];
        _nextLauncher = (_nextLauncher + 1) % Launchers.Length;
        _recoil = 1;
        return _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_torso) * _skeleton.GetBoneGlobalRest(_torso).AffineInverse() * rest;
    }

    public void StartFall() => _player.Play(Fall, 0.1);

    public void AdvanceFall(float dt) => _player.Advance(dt);

    /// <summary>Deixa a carcaça queimada no campo.</summary>
    public void BecomeWreck()
    {
        foreach (var material in _materials) material.SetShaderParameter("burn", 1);
    }
}
