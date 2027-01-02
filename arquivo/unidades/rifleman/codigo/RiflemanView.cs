using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>
/// Rifleman dos Vorrak: mecha de placas angulosas e juntas à mostra. Parado, o fuzil fica abaixado na mão direita; andando e atirando, as duas mãos o seguram.
/// Modelo, texturas e animações são gerados por tools/blender/rifleman.py.
/// </summary>
public partial class RiflemanView : Node3D, IUnitView
{
    public const float WalkSpeed = 1.6f;
    // Metros por segundo em que o pé apoiado não desliza, impressos pelo script do modelo.
    private const float WalkStride = 1.52f, RunStride = 3.2f, RunFrom = 2.2f;
    private const float NearDistance = 15, FarDistance = 42; // metros até a câmera
    private const float AimHold = 1.6f; // segundos com a arma no ombro depois do último tiro
    // Boca do cano nas poses de tiro, também impressas pelo script.
    private static readonly Vector3 StandMuzzle = new(0.281f, 1.735f, -1.194f), KneelMuzzle = new(0.277f, 1.257f, -1.136f);
    private static readonly string[] LegBones = ["root", "hips", "thigh", "shin", "foot", "toe"];

    private readonly AnimationTree _tree;
    private float _heading, _move, _run, _aim, _aimTime, _kneel;

    /// <summary>Modo cerco: ajoelha para atirar.</summary>
    public bool Kneeling { get; set; }
    public float CenterHeight => 1.45f;
    public IEnumerable<Vector3> Footfalls => [];

    public RiflemanView(Vector3 position, Vector3 facing, string path = "res://assets/personagens/rifleman/rifleman.glb")
    {
        var model = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        model.Rotation = Vector3.Up * Mathf.Pi; // o modelo olha para +Z; o jogo usa -Z
        AddChild(model);
        SetDistances(model);
        _tree = BuildTree(model);
        Position = position;
        _heading = Motion.Yaw(facing);
        Rotation = Vector3.Up * _heading;
    }

    /// <summary>
    /// Já nasce animado: sem isto, o primeiro quadro mostra a pose de montagem, com o fuzil na horizontal.
    /// Cada um respira e pisa em um tempo diferente.
    /// </summary>
    public override void _Ready() => _tree.Advance(GD.Randf() * 3);

    /// <summary>De longe entram as malhas leves, e a sombra sai da mais leve.</summary>
    private static void SetDistances(Node3D model)
    {
        MeshInstance3D Mesh(string name) => (MeshInstance3D)model.FindChildren(name, "MeshInstance3D", true, false)[0];
        MeshInstance3D full = Mesh("rifleman"), middle = Mesh("rifleman_media"), light = Mesh("rifleman_leve");
        var shadow = (MeshInstance3D)light.Duplicate();
        light.GetParent().AddChild(shadow);
        full.VisibilityRangeEnd = middle.VisibilityRangeBegin = shadow.VisibilityRangeBegin = NearDistance;
        middle.VisibilityRangeEnd = light.VisibilityRangeBegin = FarDistance;
        middle.CastShadow = light.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        shadow.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
    }

    private static AnimationTree BuildTree(Node3D model)
    {
        var player = (AnimationPlayer)model.FindChildren("*", "AnimationPlayer", true, false)[0];
        AnimationNodeAnimation Clip(string name, bool loop = true)
        {
            player.GetAnimation(name).LoopMode = loop ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
            return new AnimationNodeAnimation { Animation = name };
        }
        static AnimationNodeOneShot Shot() => new() { FilterEnabled = true, FadeInTime = 0, FadeOutTime = 0.12f };

        // Andando com a arma no ombro, as pernas continuam com o passo.
        var upper = new AnimationNodeBlend2 { FilterEnabled = true };
        AnimationNodeOneShot fire = Shot(), low = Shot();
        var animation = player.GetAnimation("Aim");
        for (int t = 0; t < animation.GetTrackCount(); t++)
        {
            NodePath path = animation.TrackGetPath(t);
            if (LegBones.Any(path.GetConcatenatedSubNames().StartsWith)) continue;
            foreach (AnimationNode node in (AnimationNode[])[upper, fire, low]) node.SetFilterPath(path, true);
        }

        var root = new AnimationNodeBlendTree();
        void Add(string name, AnimationNode node, params string[] inputs)
        {
            root.AddNode(name, node);
            for (int i = 0; i < inputs.Length; i++) root.ConnectNode(name, i, inputs[i]);
        }
        Add("idle", Clip("Idle"));
        Add("walk", Clip("Walk"));
        Add("run", Clip("Run"));
        Add("aim", Clip("Aim"));
        Add("aim_upper", Clip("Aim"));
        Add("crouch", Clip("Kneel"));
        Add("shot", Clip("Fire", loop: false));
        Add("shot_low", Clip("FireKneel", loop: false));
        Add("pace", new AnimationNodeTimeScale(), "walk");
        Add("stride", new AnimationNodeTimeScale(), "run");
        Add("gait", new AnimationNodeBlend2(), "pace", "stride");
        Add("move", new AnimationNodeBlend2(), "idle", "gait");
        Add("stance", new AnimationNodeBlend2(), "move", "aim");
        Add("upper", upper, "stance", "aim_upper");
        Add("kneel", new AnimationNodeBlend2(), "upper", "crouch");
        Add("fire", fire, "kneel", "shot");
        Add("fire_low", low, "fire", "shot_low");
        root.ConnectNode("output", 0, "fire_low");

        // Avança junto com a batalha: pausa e acelera com ela.
        var tree = new AnimationTree { TreeRoot = root, CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual };
        model.AddChild(tree);
        tree.AnimPlayer = tree.GetPathTo(player);
        tree.Active = true;
        return tree;
    }

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Position = position;
        float speed = velocity.Length();
        bool walking = speed > 0.2f;
        _aimTime = Mathf.Max(0, _aimTime - dt);
        _move = Mathf.Lerp(_move, walking ? 1 : 0, Motion.Smooth(8, dt));
        _run = Mathf.Lerp(_run, speed > RunFrom ? 1 : 0, Motion.Smooth(6, dt));
        _aim = Mathf.Lerp(_aim, _aimTime > 0 || Kneeling ? 1 : 0, Motion.Smooth(12, dt));
        _kneel = Mathf.Lerp(_kneel, Kneeling && !walking ? 1 : 0, Motion.Smooth(9, dt));
        _heading = Mathf.LerpAngle(_heading, Motion.Yaw(walking && _aimTime <= 0 ? velocity : facing), Motion.Smooth(8, dt));
        Rotation = Vector3.Up * _heading;
        _tree.Set("parameters/move/blend_amount", _move);
        _tree.Set("parameters/gait/blend_amount", _run);
        _tree.Set("parameters/stance/blend_amount", _aim * (1 - _move));
        _tree.Set("parameters/upper/blend_amount", _aim);
        _tree.Set("parameters/kneel/blend_amount", _kneel);
        // O passo acompanha a velocidade, para o pé não deslizar.
        if (walking)
        {
            _tree.Set("parameters/pace/scale", speed / WalkStride);
            _tree.Set("parameters/stride/scale", speed / RunStride);
        }
        _tree.Advance(dt);
    }

    public Vector3 Fire()
    {
        _aimTime = AimHold;
        _tree.Set($"parameters/{(_kneel > 0.5f ? "fire_low" : "fire")}/request", (int)AnimationNodeOneShot.OneShotRequest.Fire);
        return Position + StandMuzzle.Lerp(KneelMuzzle, _kneel).Rotated(Vector3.Up, _heading);
    }

    public new void Hide() => Visible = false;
}
