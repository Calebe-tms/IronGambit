using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>
/// Boomstrider dos Nhar'ek: corre sobre lâminas, agacha enchendo os dois jatos das costas e investe rompendo a barreira do som.
/// Modelo, texturas e animações são gerados por tools/blender/boomstrider.py.
/// </summary>
public partial class BoomstriderView : Node3D, IHeavyView
{
    private const float RunStride = 4.2f; // m/s em que o pé apoiado não desliza, impresso pelo script
    private const float DashFrom = 9;
    private static readonly StringName Heat = "heat";
    private static readonly string[] LegBones = ["root", "hips", "thigh", "shin", "foot"];
    private static ShaderMaterial? _paint;

    private readonly AnimationTree _tree;
    private readonly Skeleton3D _skeleton;
    private readonly MeshInstance3D _skin;
    private readonly int[] _pods, _tails;
    private float _heading, _move, _dash, _brace, _heat, _blow, _fallAge;
    private bool _bracing, _charging, _boom, _landed;
    private Vector3 _velocity;

    public float CenterHeight => 1.5f;
    public IEnumerable<Vector3> Footfalls => [];
    public bool Light => true;
    public bool Burns => false;
    public float FallTime => 1.6f;

    public BoomstriderView(Vector3 position, Vector3 facing)
    {
        var model = GD.Load<PackedScene>("res://assets/personagens/boomstrider/boomstrider.glb").Instantiate<Node3D>();
        AddChild(model);
        _skin = Find<MeshInstance3D>(model);
        _skin.MaterialOverride = _paint ??= Paint(_skin);
        _skeleton = Find<Skeleton3D>(model);
        _pods = [_skeleton.FindBone("pod_L"), _skeleton.FindBone("pod_R")];
        _tails = [_skeleton.FindBone("pod_tail_L"), _skeleton.FindBone("pod_tail_R")];
        _tree = BuildTree(model);
        Position = position;
        _heading = Motion.Yaw(facing);
        Rotation = Vector3.Up * _heading;
        Scale = Vector3.One * (float)GD.RandRange(0.95, 1.06);
    }

    /// <summary>Cada um respira e pisa em um tempo diferente.</summary>
    public override void _Ready() => _tree.Advance(GD.Randf() * 3);

    private static T Find<T>(Node root) where T : Node => (T)root.FindChildren("*", typeof(T).Name, true, false)[0];

    private static ShaderMaterial Paint(MeshInstance3D skin)
    {
        var source = (BaseMaterial3D)skin.Mesh.SurfaceGetMaterial(0);
        var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/unidades/boomstrider.gdshader") };
        paint.SetShaderParameter("albedo", source.AlbedoTexture);
        paint.SetShaderParameter("normals", source.NormalTexture);
        paint.SetShaderParameter("orm", source.RoughnessTexture);
        return paint;
    }

    private static AnimationTree BuildTree(Node3D model)
    {
        var player = Find<AnimationPlayer>(model);
        AnimationNodeAnimation Clip(string name, bool loop)
        {
            player.GetAnimation(name).LoopMode = loop ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
            return new AnimationNodeAnimation { Animation = name };
        }
        // Só o tronco golpeia: as pernas seguem com o que faziam.
        var slash = new AnimationNodeOneShot { FilterEnabled = true, FadeInTime = 0.05f, FadeOutTime = 0.15f };
        var clip = player.GetAnimation("Slash");
        for (int t = 0; t < clip.GetTrackCount(); t++)
        {
            string bone = clip.TrackGetPath(t).GetConcatenatedSubNames();
            if (!System.Array.Exists(LegBones, bone.StartsWith)) slash.SetFilterPath(clip.TrackGetPath(t), true);
        }
        var root = new AnimationNodeBlendTree();
        void Add(string name, AnimationNode node, params string[] inputs)
        {
            root.AddNode(name, node);
            for (int i = 0; i < inputs.Length; i++) root.ConnectNode(name, i, inputs[i]);
        }
        Add("idle", Clip("Idle", true));
        Add("run", Clip("Run", true));
        Add("dash", Clip("Dash", true));
        Add("brace", Clip("Brace", false));
        Add("slash", Clip("Slash", false));
        Add("fall", Clip("Fall", false));
        Add("pace", new AnimationNodeTimeScale(), "run");
        Add("move", new AnimationNodeBlend2(), "idle", "pace");
        Add("rush", new AnimationNodeBlend2(), "move", "dash");
        // Agachar toca desde o começo a cada vez; a mistura cuida da entrada e da saída.
        Add("brace_seek", new AnimationNodeTimeSeek(), "brace");
        Add("crouch", new AnimationNodeBlend2(), "rush", "brace_seek");
        Add("strike", slash, "crouch", "slash");
        Add("fall_seek", new AnimationNodeTimeSeek(), "fall");
        Add("die", new AnimationNodeBlend2(), "strike", "fall_seek");
        root.ConnectNode("output", 0, "die");
        // Avança junto com a batalha: pausa e acelera com ela.
        var tree = new AnimationTree { TreeRoot = root, CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual };
        model.AddChild(tree);
        tree.AnimPlayer = tree.GetPathTo(player);
        tree.Active = true;
        return tree;
    }

    /// <summary>O que a batalha diz neste quadro; chamar antes de <see cref="Animate"/>.</summary>
    public void Prepare(bool bracing, bool charging)
    {
        if (bracing && !_bracing) _tree.Set("parameters/brace_seek/seek_request", 0.0);
        if (charging && !_charging) _boom = true;
        if (!charging && _charging) _landed = true;
        (_bracing, _charging) = (bracing, charging);
    }

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Position = position;
        _velocity = velocity;
        float speed = velocity.Length();
        _move = Mathf.Lerp(_move, speed > 0.3f ? 1 : 0, Motion.Smooth(9, dt));
        _dash = Mathf.Lerp(_dash, _charging || speed > DashFrom ? 1 : 0, Motion.Smooth(_charging ? 22 : 7, dt));
        _brace = Mathf.Lerp(_brace, _bracing ? 1 : 0, Motion.Smooth(_bracing ? 14 : 20, dt));
        _heat = Mathf.Lerp(_heat, _charging ? 1.6f : _bracing ? 1 : 0, Motion.Smooth(_bracing ? 4 : 7, dt));
        _heading = Mathf.LerpAngle(_heading, Motion.Yaw(speed > 0.6f ? velocity : facing), Motion.Smooth(_charging ? 25 : 9, dt));
        Rotation = Vector3.Up * _heading;
        _tree.Set("parameters/move/blend_amount", _move);
        _tree.Set("parameters/pace/scale", Mathf.Clamp(speed / RunStride, 0.5f, 2));
        _tree.Set("parameters/rush/blend_amount", _dash);
        _tree.Set("parameters/crouch/blend_amount", _brace);
        _tree.Advance(dt);
        _skin.SetInstanceShaderParameter(Heat, _heat);
    }

    /// <summary>Ar e poeira: suga ao agachar, estoura na largada e deixa rastro. <paramref name="origin"/> desloca quem anda sem sair do palco.</summary>
    public void Blow(Effects effects, float dt, Vector3 origin = default)
    {
        Vector3 ahead = Vector3.Forward.Rotated(Vector3.Up, _heading), at = Position - origin;
        if (_boom) effects.SonicBoom(at, ahead);
        if (_landed) effects.FootDust(at, 1.2f);
        _boom = _landed = false;
        if (!_bracing && !_charging) return;
        for (_blow += dt; _blow > 0; _blow -= 0.02f)
        {
            // Rápido demais para um rastro por quadro: espalha no caminho andado.
            Vector3 back = _charging && origin == default ? _velocity * (_blow - 0.02f) : Vector3.Zero;
            for (int i = 0; i < 2; i++)
            {
                Vector3 bone = _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_charging ? _tails[i] : _pods[i]).Origin;
                if (_charging) effects.JetTrail(bone - back - ahead * 0.6f, ahead);
                else effects.Inhale(bone + ahead * 0.2f, ahead);
            }
        }
    }

    public Vector3 Fire()
    {
        _tree.Set("parameters/strike/request", (int)AnimationNodeOneShot.OneShotRequest.Fire);
        return Position + new Vector3(0, 1.3f, -0.9f).Rotated(Vector3.Up, _heading);
    }

    // ---------- queda ----------

    public void StartFall()
    {
        (_bracing, _charging, _fallAge) = (false, false, 0);
        _tree.Set("parameters/fall_seek/seek_request", 0.0);
        _tree.Set("parameters/strike/request", (int)AnimationNodeOneShot.OneShotRequest.FadeOut);
    }

    /// <summary>Tropeça com a velocidade que tinha e desliza até parar.</summary>
    public void AdvanceFall(float dt)
    {
        _fallAge += dt;
        _heat = Mathf.Lerp(_heat, 0, Motion.Smooth(6, dt));
        _velocity = _velocity.Lerp(Vector3.Zero, Motion.Smooth(3, dt));
        Position += _velocity * dt;
        _tree.Set("parameters/die/blend_amount", Mathf.Min(1, _fallAge * 7));
        _tree.Advance(dt);
        _skin.SetInstanceShaderParameter(Heat, _heat);
    }

    public void BecomeWreck() => Hide();
    public new void Hide() => Visible = false;
}
