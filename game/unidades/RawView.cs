using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>
/// Um modelo só com as animações que vieram no arquivo, sem o código próprio do boneco.
/// Serve para ver cada animação no Lab e para abrir versões que o código atual não entende mais.
/// </summary>
public partial class RawView : Node3D, IUnitView
{
    private readonly AnimationPlayer? _player;
    private readonly string[] _clips;
    private float _attack;

    public float CenterHeight { get; }
    public IEnumerable<Vector3> Footfalls => [];
    public string Clip { get; private set; } = "";
    public float Length { get; private set; }
    public float Time { get; private set; }
    public bool Loop { get; set; } = true;

    public RawView(string key, Vector3 position, Vector3 facing)
    {
        var model = GD.Load<PackedScene>(UnitModels.ModelPath(key)).Instantiate<Node3D>();
        AddChild(model);
        _player = Player(model);
        if (_player != null) _player.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual;
        _clips = Names(_player);
        CenterHeight = 0.65f;
        Position = position;
        Rotation = Vector3.Up * Motion.Yaw(facing);
    }

    private static AnimationPlayer? Player(Node3D model) => model.FindChildren("*", "AnimationPlayer", true, false).Cast<AnimationPlayer>().FirstOrDefault();

    private static string[] Names(AnimationPlayer? player) => player == null ? [] : [.. player.GetAnimationList().Where(n => n != "RESET")];

    /// <summary>As animações que existem no arquivo do modelo.</summary>
    public static string[] Clips(string key)
    {
        var model = GD.Load<PackedScene>(UnitModels.ModelPath(key)).Instantiate<Node3D>();
        string[] names = Names(Player(model));
        model.Free();
        return names;
    }

    public void Play(string clip, float at = 0)
    {
        if (_player == null || !_clips.Contains(clip)) return;
        if (Clip != clip) _player.Play(clip);
        (Clip, Length) = (clip, (float)_player.GetAnimation(clip).Length);
        Seek(at);
    }

    /// <summary>Vai a um ponto da animação. O relógio é daqui: o ajuste de repetição do recurso é dividido com o jogo.</summary>
    public void Seek(float at)
    {
        if (Clip.Length == 0) return;
        if (_player!.CurrentAnimation != Clip) _player.Play(Clip);
        Time = Mathf.Clamp(at, 0, Length - 0.0005f);
        _player.Seek(Time, true);
    }

    public void Advance(float dt) => Seek(Loop && Length > 0 ? Mathf.PosMod(Time + dt, Length) : Time + dt);

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Position = position;
        Rotation = Vector3.Up * Motion.Yaw(facing);
        _attack -= dt;
        if (_attack <= 0 && Pick(velocity.Length() > 0.3f ? ["Run", "Fly", "Walk"] : ["Idle", "Hover"]) is { } clip && clip != Clip) Play(clip);
        Advance(dt);
    }

    private string? Pick(string[] names) => names.FirstOrDefault(_clips.Contains);

    public Vector3 Fire()
    {
        if (Pick(["Attack", "Fire", "Shoot"]) is { } clip)
        {
            Play(clip);
            _attack = Length;
        }
        return Position + Vector3.Up * CenterHeight;
    }

    public new void Hide() => Visible = false;
}
