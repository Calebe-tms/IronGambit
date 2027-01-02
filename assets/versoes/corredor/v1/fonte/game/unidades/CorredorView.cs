using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>
/// Corredor dos Nhar'ek: quadrúpede de metal líquido endurecido, que galopa até o alvo e dá o bote.
/// Modelo, esqueleto e animações são gerados por tools/blender/corredor.py.
/// </summary>
public partial class CorredorView : Node3D, IUnitView
{
    private const float RunStride = 3.8f;                 // velocidade em que a pata apoiada não desliza, a mesma do script
    private const float AttackTime = 0.8f, Blend = 0.12f; // segundos

    private readonly AnimationPlayer _player;
    private string _clip = "";
    private float _attack, _heading;

    public float CenterHeight => 0.65f;
    public float Extent => 1.4f;
    public IEnumerable<Vector3> Footfalls => [];

    public CorredorView(Vector3 position, Vector3 facing, string path = "res://assets/personagens/corredor/corredor.glb")
    {
        var model = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        // Cada um de um tamanho, para o bando não parecer carimbado.
        model.Scale = Vector3.One * (float)GD.RandRange(0.94, 1.06);
        AddChild(model);
        _player = (AnimationPlayer)model.FindChildren("*", "AnimationPlayer", true, false)[0];
        _player.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual; // segue o relógio da batalha
        foreach (string loop in (string[])["Idle", "Run"]) _player.GetAnimation(loop).LoopMode = Animation.LoopModeEnum.Linear;
        Position = position;
        _heading = Motion.Yaw(facing);
        Rotation = Vector3.Up * _heading;
    }

    public override void _Ready()
    {
        Play("Idle");
        _player.Advance(GD.Randf() * 2);
    }

    private void Play(string clip)
    {
        if (_clip == clip) return;
        _player.Play(_clip = clip, Blend);
    }

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Position = position;
        float speed = velocity.Length();
        _attack = Mathf.Max(0, _attack - dt);
        bool running = speed > 0.3f && _attack <= 0;
        if (_attack <= 0) Play(running ? "Run" : "Idle");
        // O galope acompanha a velocidade, para a pata não deslizar.
        _player.Advance(dt * (running ? speed / RunStride : 1));
        _heading = Mathf.LerpAngle(_heading, Motion.Yaw(running ? velocity : facing), Motion.Smooth(12, dt));
        Rotation = Vector3.Up * _heading;
    }

    public Vector3 Fire()
    {
        _attack = AttackTime;
        _clip = "";
        Play("Attack");
        _player.Seek(0.1, true); // o dano já saiu: começa perto do bote
        return ToGlobal(new Vector3(0, 0.75f, -1.2f));
    }

    public new void Hide() => Visible = false;
}
