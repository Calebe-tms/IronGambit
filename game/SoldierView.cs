using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static IronGambit.HullBuilder;

namespace IronGambit;

/// <summary>
/// Soldado em armadura mecânica. O esqueleto e as animações (captura de movimento) são do pacote
/// Universal Animation Library; as placas são feitas aqui e cada uma segue um osso, sem deformar.
/// </summary>
public partial class SoldierView : Node3D, IUnitView
{
    private const float Size = 1.2f;       // o manequim tem 1,83 m
    private const float WalkStride = 0.84f; // metros por segundo da animação de andar, sem escala
    // Na corrida vale mais o ritmo das pernas: casar o pé com o chão (4,8) parecia câmera lenta.
    private const float RunStride = 3.75f;
    /// <summary>Passo de caminhada; acima de <see cref="RunFrom"/> ele corre.</summary>
    public const float WalkSpeed = 1.6f;
    private const float RunFrom = 2.8f;
    private const float AimHold = 1.6f;    // segundos com a arma erguida depois do último tiro
    private static readonly string[] LegBones = ["root", "hips", "thigh", "shin", "foot", "toe"];
    private static readonly Dictionary<string, ArrayMesh> Armor = BuildArmor(), VorrakArmor = VorrakMech.Build();
    private static readonly StandardMaterial3D Suit = new() { AlbedoColor = new Color("17191c"), Roughness = 0.75f, Metallic = 0.2f };

    private readonly AnimationTree _tree;
    private readonly bool _vorrak;
    private float _heading, _move, _run, _aim, _aimTime, _kneel;
    /// <summary>Modo cerco: ajoelha para atirar.</summary>
    public bool Kneeling { get; set; }

    public float CenterHeight => 1.45f;
    public IEnumerable<Vector3> Footfalls => [];

    /// <param name="vorrak">O mecha dos Vorrak no lugar do soldado de armadura.</param>
    public SoldierView(TeamLook look, Vector3 position, Vector3 facing, bool vorrak = false)
    {
        _vorrak = vorrak;
        var model = GD.Load<PackedScene>("res://assets/models/soldado.glb").Instantiate<Node3D>();
        // O modelo olha para +Z; o jogo usa -Z.
        model.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi).Scaled((vorrak ? new Vector3(1.12f, 1, 1.12f) : Vector3.One) * Size), Vector3.Zero);
        AddChild(model);
        foreach (var mesh in model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
        {
            mesh.MaterialOverride = Suit;
            mesh.Visible = !vorrak; // o mecha não tem corpo por baixo das peças
        }

        var skeleton = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0];
        var toModel = Transform3D.Identity;
        for (Node node = skeleton; node != model; node = node.GetParent())
            if (node is Node3D spatial) toModel = spatial.Transform * toModel;
        foreach (var (bone, armor) in vorrak ? VorrakArmor : Armor)
        {
            int index = Enumerable.Range(0, skeleton.GetBoneCount())
                .First(i => Plain(skeleton.GetBoneName(i)) == Plain("DEF-" + bone));
            var holder = new BoneAttachment3D { BoneName = skeleton.GetBoneName(index) };
            skeleton.AddChild(holder);
            // As placas foram desenhadas no espaço do modelo parado, de braços abertos.
            holder.AddChild(new MeshInstance3D
            {
                Mesh = armor, MaterialOverride = vorrak ? look.Vorrak : look.Structure, Transform = (toModel * skeleton.GetBoneGlobalRest(index)).AffineInverse(),
            });
        }

        _tree = BuildTree(model);
        Position = position;
        _heading = Motion.Yaw(facing);
        Rotation = Vector3.Up * _heading;
    }

    /// <summary>O Godot troca os pontos dos nomes ao importar; compara sem eles.</summary>
    private static string Plain(string name) => name.Replace(".", "").Replace("_", "").Replace("-", "").ToLowerInvariant();

    private static AnimationTree BuildTree(Node3D model)
    {
        var player = (AnimationPlayer)model.FindChildren("*", "AnimationPlayer", true, false)[0];
        string[] names = player.GetAnimationList();
        AnimationNodeAnimation Clip(string name, bool loop = true)
        {
            string found = names.First(n => Plain(n) == Plain(name) || Plain(n) + "loop" == Plain(name));
            player.GetAnimation(found).LoopMode = loop ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
            return new AnimationNodeAnimation { Animation = found };
        }

        var aim = Clip("Pistol_Idle_Loop");
        var upper = new AnimationNodeBlend2 { FilterEnabled = true };
        var fire = new AnimationNodeOneShot { FilterEnabled = true, FadeInTime = 0.04f, FadeOutTime = 0.15f };
        // Mira e coice mexem só do tronco para cima; as pernas continuam andando.
        var animation = player.GetAnimation(aim.Animation);
        for (int t = 0; t < animation.GetTrackCount(); t++)
        {
            NodePath path = animation.TrackGetPath(t);
            string bone = path.GetConcatenatedSubNames();
            if (LegBones.Any(leg => Plain(bone).StartsWith(Plain("DEF-" + leg)) || Plain(bone) == leg)) continue;
            upper.SetFilterPath(path, true);
            fire.SetFilterPath(path, true);
        }

        var root = new AnimationNodeBlendTree();
        root.AddNode("idle", Clip("Idle_Loop"));
        root.AddNode("walk", Clip("Walk_Loop"));
        root.AddNode("pace", new AnimationNodeTimeScale());
        root.AddNode("jog", Clip("Jog_Fwd_Loop"));
        root.AddNode("stride", new AnimationNodeTimeScale());
        root.AddNode("gait", new AnimationNodeBlend2());
        root.AddNode("move", new AnimationNodeBlend2());
        root.AddNode("crouch", Clip("Crouch_Idle_Loop"));
        root.AddNode("kneel", new AnimationNodeBlend2());
        root.AddNode("aim", aim);
        root.AddNode("upper", upper);
        root.AddNode("shot", Clip("Pistol_Shoot", loop: false));
        root.AddNode("fire", fire);
        root.ConnectNode("pace", 0, "walk");
        root.ConnectNode("move", 0, "idle");
        root.ConnectNode("stride", 0, "jog");
        root.ConnectNode("gait", 0, "pace");
        root.ConnectNode("gait", 1, "stride");
        root.ConnectNode("move", 1, "gait");
        root.ConnectNode("kneel", 0, "move");
        root.ConnectNode("kneel", 1, "crouch");
        root.ConnectNode("upper", 0, "kneel");
        root.ConnectNode("upper", 1, "aim");
        root.ConnectNode("fire", 0, "upper");
        root.ConnectNode("fire", 1, "shot");
        root.ConnectNode("output", 0, "fire");

        var tree = new AnimationTree { TreeRoot = root };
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
        _aim = Mathf.Lerp(_aim, _aimTime > 0 ? 1 : 0, Motion.Smooth(12, dt));
        _heading = Mathf.LerpAngle(_heading, Motion.Yaw(walking && _aimTime <= 0 ? velocity : facing), Motion.Smooth(8, dt));
        Rotation = Vector3.Up * _heading;
        _tree.Set("parameters/move/blend_amount", _move);
        _tree.Set("parameters/gait/blend_amount", _run);
        _tree.Set("parameters/upper/blend_amount", _aim);
        _kneel = Mathf.Lerp(_kneel, Kneeling ? 1 : 0, Motion.Smooth(9, dt));
        _tree.Set("parameters/kneel/blend_amount", _kneel);
        // O passo acompanha a velocidade, para o pé não deslizar.
        if (!walking) return;
        _tree.Set("parameters/pace/scale", speed / (WalkStride * Size));
        _tree.Set("parameters/stride/scale", speed / (RunStride * Size));
    }

    public Vector3 Fire()
    {
        _aimTime = AimHold;
        _tree.Set("parameters/fire/request", (int)AnimationNodeOneShot.OneShotRequest.Fire);
        // Onde o cano fica com o braço erguido; o esqueleto só chega lá no próximo quadro.
        return Position + new Vector3(0.19f, 1.42f - 0.4f * _kneel, _vorrak ? -1.05f : -0.75f).Rotated(Vector3.Up, _heading) * Size;
    }

    public new void Hide() => Visible = false;

    /// <summary>Placas de cada osso, nas medidas do manequim: Y para cima, frente em +Z, braço direito em -X.</summary>
    private static Dictionary<string, ArrayMesh> BuildArmor()
    {
        var parts = new Dictionary<string, HullBuilder>();
        HullBuilder On(string bone) => parts.TryGetValue(bone, out var part) ? part : parts[bone] = new HullBuilder();
        // Caixa chanfrada; taper encolhe a face de cima.
        void Box(string bone, Paint paint, Vector3 center, Vector3 size, float taper = 1, float bevel = 0.018f)
        {
            var points = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                bool top = (i & 2) != 0;
                float shrink = top ? taper : 1;
                points[i] = center + new Vector3(((i & 1) != 0 ? 0.5f : -0.5f) * size.X * shrink,
                    (top ? 0.5f : -0.5f) * size.Y, ((i & 4) != 0 ? 0.5f : -0.5f) * size.Z * shrink);
            }
            On(bone).Hull(paint, bevel, points);
        }

        // Capacete com visor aceso e respirador.
        Box("head", Paint.Armor, new(0, 1.73f, 0.005f), new(0.25f, 0.2f, 0.27f), 0.7f, 0.04f);
        Box("head", Paint.Armor, new(0, 1.6f, 0.04f), new(0.19f, 0.09f, 0.2f), 1.15f);
        Box("head", Paint.Glow, new(0, 1.675f, 0.138f), new(0.17f, 0.032f, 0.02f), 1, 0.004f);
        Box("head", Paint.Accent, new(0, 1.836f, -0.01f), new(0.05f, 0.03f, 0.2f), 0.7f, 0.008f);
        // Peitoral, gola e mochila de energia.
        Box("spine.003", Paint.Armor, new(0, 1.35f, 0.075f), new(0.34f, 0.23f, 0.15f), 1.15f, 0.035f);
        Box("spine.003", Paint.Accent, new(0, 1.39f, 0.158f), new(0.2f, 0.1f, 0.03f), 1.2f, 0.01f);
        Box("spine.003", Paint.Glow, new(0, 1.3f, 0.155f), new(0.05f, 0.04f, 0.02f), 1, 0.006f);
        Box("spine.003", Paint.Metal, new(0, 1.49f, -0.01f), new(0.24f, 0.05f, 0.2f), 0.85f);
        Box("spine.003", Paint.Armor, new(0, 1.35f, -0.17f), new(0.29f, 0.32f, 0.13f), 0.85f, 0.03f);
        foreach (float side in (float[])[-1, 1])
        {
            On("spine.003").Rod(Paint.Steel, new(side * 0.09f, 1.45f, -0.2f), new(side * 0.09f, 1.62f, -0.2f), 0.04f, 0.033f);
            Box("spine.003", Paint.Glow, new(side * 0.07f, 1.3f, -0.237f), new(0.035f, 0.11f, 0.012f), 1, 0.003f);
        }
        Box("spine.001", Paint.Metal, new(0, 1.11f, 0.05f), new(0.21f, 0.15f, 0.14f), 1.15f);
        // Cinturão e placas do quadril.
        Box("hips", Paint.Armor, new(0, 0.98f, -0.01f), new(0.32f, 0.09f, 0.25f), 0.95f);
        Box("hips", Paint.Armor, new(0, 0.88f, 0.09f), new(0.12f, 0.13f, 0.07f), 1.35f);
        foreach (var (s, x) in (ReadOnlySpan<(string, float)>)[("L", 1), ("R", -1)])
        {
            Box("hips", Paint.Armor, new(x * 0.175f, 0.91f, -0.01f), new(0.06f, 0.17f, 0.19f), 0.8f);
            // Ombreira grande: é o que mais se lê de longe.
            Box("upper_arm." + s, Paint.Accent, new(x * 0.235f, 1.505f, -0.06f), new(0.2f, 0.11f, 0.24f), 0.65f, 0.035f);
            Box("upper_arm." + s, Paint.Armor, new(x * 0.24f, 1.44f, -0.06f), new(0.19f, 0.07f, 0.22f), 1, 0.02f);
            Box("upper_arm." + s, Paint.Armor, new(x * 0.37f, 1.445f, -0.065f), new(0.13f, 0.13f, 0.13f));
            Box("forearm." + s, Paint.Armor, new(x * 0.62f, 1.445f, -0.068f), new(0.2f, 0.13f, 0.13f), 0.9f, 0.025f);
            Box("forearm." + s, Paint.Accent, new(x * 0.63f, 1.516f, -0.068f), new(0.14f, 0.022f, 0.08f), 1, 0.006f);
            Box("hand." + s, Paint.Metal, new(x * 0.79f, 1.472f, -0.064f), new(0.09f, 0.035f, 0.1f), 0.85f, 0.008f);
            Box("thigh." + s, Paint.Armor, new(x * 0.105f, 0.74f, 0.025f), new(0.16f, 0.28f, 0.17f), 1.15f, 0.03f);
            Box("shin." + s, Paint.Armor, new(x * 0.095f, 0.3f, 0.01f), new(0.135f, 0.32f, 0.16f), 1.12f, 0.03f);
            Box("shin." + s, Paint.Accent, new(x * 0.095f, 0.52f, 0.075f), new(0.11f, 0.12f, 0.06f), 0.75f, 0.015f);
            Box("foot." + s, Paint.Armor, new(x * 0.092f, 0.07f, 0.02f), new(0.15f, 0.13f, 0.2f), 0.8f, 0.02f);
            Box("toe." + s, Paint.Metal, new(x * 0.092f, 0.04f, 0.16f), new(0.14f, 0.075f, 0.1f), 0.85f, 0.015f);
        }
        // Fuzil na mão direita. No modelo parado o cano segue o braço, e o alto da arma é +Z.
        Box("hand.R", Paint.Armor, new(-0.86f, 1.41f, -0.01f), new(0.3f, 0.07f, 0.11f), 1, 0.012f);
        Box("hand.R", Paint.Metal, new(-0.8f, 1.41f, -0.075f), new(0.055f, 0.05f, 0.08f), 1, 0.008f);
        On("hand.R").Rod(Paint.Steel, new(-0.98f, 1.41f, 0), new(-1.17f, 1.41f, 0), 0.028f, 0.024f);
        Box("hand.R", Paint.Glow, new(-0.9f, 1.41f, 0.047f), new(0.12f, 0.025f, 0.01f), 1, 0.003f);

        return parts.ToDictionary(p => p.Key, p => p.Value.Build());
    }
}
