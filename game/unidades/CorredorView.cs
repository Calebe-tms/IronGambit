using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>
/// Corredor dos Nhar'ek: quadrúpede de metal líquido endurecido, que galopa até o alvo e dá o bote.
/// Modelo, esqueleto e animações são gerados por tools/blender/corredor.py.
/// </summary>
public partial class CorredorView : Node3D, IUnitView
{
    /// <summary>Velocidades em que a pata apoiada não desliza, as mesmas do script.</summary>
    public const float WalkStride = 3, RunStride = 7;
    private const float TrotUpTo = 3.2f, Blend = 0.12f; // metros por segundo e segundos
    private const float LandTime = 0.6f, BiteContact = 0.2f;

    private readonly AnimationPlayer _player;
    private readonly Skeleton3D _skeleton;
    private readonly int[] _tail = new int[5];
    // Versões guardadas antes do bote só têm parado, corrida (a 3,8) e ataque.
    private readonly bool _full;
    private string _clip = "";
    private float _busy, _heading, _turn, _lean;
    private bool _leaping, _biting;

    public float CenterHeight => 0.65f;
    public float Extent => 1.4f;
    public float WalkSpeed => WalkStride;
    public IEnumerable<Vector3> Footfalls => [];

    /// <summary>No ar, no meio do bote.</summary>
    public bool Leaping { set => _leaping = value && _full; }
    /// <summary>Preparando a mordida: a animação começa antes do dano, para a boca fechar junto com ele.</summary>
    public bool WindingUp { set => _biting = value && _full; }

    public CorredorView(Vector3 position, Vector3 facing, string path = "res://assets/personagens/corredor/corredor.glb")
    {
        var model = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        // Cada um de um tamanho, para o bando não parecer carimbado.
        model.Scale = Vector3.One * (float)GD.RandRange(0.94, 1.06);
        AddChild(model);
        _player = (AnimationPlayer)model.FindChildren("*", "AnimationPlayer", true, false)[0];
        _player.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual; // segue o relógio da batalha
        _full = _player.HasAnimation("Leap");
        foreach (string loop in (string[])["Idle", "Walk", "Run"])
            if (_player.HasAnimation(loop)) _player.GetAnimation(loop).LoopMode = Animation.LoopModeEnum.Linear;
        _skeleton = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0];
        for (int i = 0; i < _tail.Length; i++) _tail[i] = _skeleton.FindBone($"tail{i + 1}");
        Position = position;
        _heading = Motion.Yaw(facing);
        Rotation = Vector3.Up * _heading;
    }

    public override void _Ready()
    {
        Play("Idle");
        _player.Advance(GD.Randf() * 2);
    }

    private void Play(string clip, float blend = Blend)
    {
        if (_clip == clip) return;
        _player.Play(_clip = clip, blend);
    }

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        float speed = velocity.Length(), rate = 1;
        _busy = Mathf.Max(0, _busy - dt);
        bool moving = false;
        if (_leaping) Play("Leap", 0.08f); // sai direto da corrida
        else if (_clip == "Leap")
        {
            Play("Land", 0.03f);
            _busy = LandTime;
        }
        else if (_biting)
        {
            if (_clip != "Attack")
            {
                Play("Attack", 0.06f);
                _busy = (float)_player.GetAnimation("Attack").Length;
            }
        }
        // Quem tem para onde ir não espera o fim da aterrissagem.
        else if (_busy <= 0 || (_clip == "Land" && speed > 1 && _busy < LandTime - 0.3f))
        {
            _busy = 0;
            moving = speed > 0.3f;
            bool trot = _full && speed < TrotUpTo;
            if (!moving) Play("Idle", 0.18f);
            else
            {
                // A corrida toca no ritmo do modelo, ou mais rápido; devagar ela viraria câmera lenta.
                rate = trot ? speed / WalkStride : _full ? Mathf.Clamp(speed / RunStride, 1, 1.3f) : speed / 3.8f;
                string gait = trot ? "Walk" : "Run";
                if (_clip != gait)
                {
                    // Cada um começa o passo num ponto, para o bando não galopar junto.
                    Play(gait, 0.15f);
                    _player.Seek(GD.Randf() * 0.5f, true);
                }
            }
        }
        _player.Advance(dt * rate);

        Position = position; // a altura do salto já está na animação

        float before = _heading;
        _heading = Mathf.LerpAngle(_heading, Motion.Yaw(moving ? velocity : facing), Motion.Smooth(12, dt));
        if (dt > 0) _turn = Mathf.Lerp(_turn, Mathf.AngleDifference(before, _heading) / dt, Motion.Smooth(8, dt));
        // Deita para dentro da curva.
        _lean = Mathf.Lerp(_lean, moving ? Mathf.Clamp(_turn * speed * 0.035f, -0.3f, 0.3f) : 0, Motion.Smooth(8, dt));
        Rotation = new Vector3(0, _heading, _lean);
        if (dt > 0) SwingTail();
    }

    /// <summary>A cauda sai para fora da curva, como contrapeso; a ponta mais que a raiz.</summary>
    private void SwingTail()
    {
        float swing = Mathf.Clamp(_turn * 0.09f, -0.22f, 0.22f);
        if (Mathf.Abs(swing) < 0.005f) return;
        foreach (int bone in _tail)
        {
            if (bone < 0) return;
            Vector3 up = (_skeleton.GetBoneGlobalPose(_skeleton.GetBoneParent(bone)).Basis.Inverse() * Vector3.Up).Normalized();
            _skeleton.SetBonePoseRotation(bone, new Quaternion(up, swing) * _skeleton.GetBonePoseRotation(bone));
        }
    }

    public Vector3 Fire()
    {
        // Se o preparo já abriu a boca, a mordida segue; senão, começa perto do fechamento.
        if (_clip != "Attack")
        {
            _clip = "";
            Play("Attack", 0.06f);
            _player.Seek(_full ? BiteContact : 0.1f, true);
            _busy = (float)_player.GetAnimation("Attack").Length - BiteContact;
        }
        return ToGlobal(new Vector3(0, 0.75f, -1.2f));
    }

    public new void Hide() => Visible = false;
}
