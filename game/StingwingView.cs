using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>
/// Stingwing dos Nhar'ek: voa, segura o punho e dispara a própria mão, que vira um míssil e depois se refaz.
/// Modelo, esqueleto e animações saem de tools/blender/stingwing.py; as asas são batidas aqui.
/// </summary>
public partial class StingwingView : Node3D, IUnitView
{
    /// <summary>Altura dos pés em batalha.</summary>
    public const float FlightHeight = 3;
    private const float Pivot = 1.1f; // o corpo inclina em volta da cintura
    // Míssil pronto no punho, impresso pelo script do modelo.
    private static readonly Vector3 Muzzle = new(0.05f, 1.51f, -0.75f);
    // No espaço dos ossos valem os eixos do Blender: frente em +Y e alto em +Z.
    private static readonly Vector3 BoneUp = Vector3.Back;
    // Do cotovelo ao punho: para onde o míssil aponta no osso dele.
    private static readonly Vector3 WristWay = new Vector3(0.059f, 0.07f, -0.265f).Normalized();
    private static readonly string[] CalmBones = ["hips", "thigh", "shin", "foot", "toe"];
    private static readonly (string Bone, float Side, float Swing, float Lag)[] Wings =
        [("wing_up_L", -1, 0.42f, 0), ("wing_up_R", 1, 0.42f, 0), ("wing_low_L", -1, 0.34f, 1.2f), ("wing_low_R", 1, 0.34f, 1.2f)];

    private static PackedScene? _scene;
    private static ShaderMaterial? _paint;
    private static Mesh? _missile;

    private readonly Node3D _body = new(), _loaded;
    private readonly AnimationTree _tree;
    private readonly Skeleton3D _skeleton;
    private readonly int[] _wings;
    private readonly int _tail;
    private readonly float _altitude;
    private float _heading, _move, _beat, _pitch, _roll, _speed, _kick, _kickSpeed;
    private bool _charging;

    /// <summary>O míssil sozinho, de bico para -Z.</summary>
    public static Mesh Missile { get { Load(); return _missile!; } }

    /// <summary>Segurando o punho enquanto a mão vira míssil.</summary>
    public bool Charging
    {
        set
        {
            if (value == _charging) return;
            _charging = value;
            if (value) _loaded.Visible = true;
            // Perdeu o alvo no meio: baixa os braços.
            Request(value ? AnimationNodeOneShot.OneShotRequest.Fire : AnimationNodeOneShot.OneShotRequest.FadeOut);
        }
    }

    public float CenterHeight => _altitude + 1.2f;
    public IEnumerable<Vector3> Footfalls => [];

    public StingwingView(Vector3 position, Vector3 facing, float altitude = FlightHeight)
    {
        _altitude = altitude;
        Load();
        var model = _scene!.Instantiate<Node3D>();
        Find<MeshInstance3D>(model, "missil").Free();
        model.Position = Vector3.Down * Pivot;
        AddChild(_body);
        _body.AddChild(model);
        Find<MeshInstance3D>(model, "stingwing").MaterialOverride = _paint;
        _skeleton = Find<Skeleton3D>(model, "*");
        _wings = [.. Wings.Select(w => _skeleton.FindBone(w.Bone))];
        _tail = _skeleton.FindBone("tail");

        var wrist = new BoneAttachment3D { BoneName = "missile" };
        _skeleton.AddChild(wrist);
        wrist.AddChild(_loaded = new MeshInstance3D
        {
            Mesh = _missile, Position = WristWay * 0.1f, Basis = Basis.LookingAt(WristWay, Vector3.Up), Visible = false,
        });

        _tree = BuildTree(model);
        _beat = GD.Randf() * Mathf.Tau;
        Position = position;
        _heading = Motion.Yaw(facing);
        Animate(position, Vector3.Zero, facing, 0);
    }

    /// <summary>Cada uma começa em um ponto diferente do balanço.</summary>
    public override void _Ready() => _tree.Advance(GD.Randf() * 3.6);

    private static T Find<T>(Node root, string name) where T : Node => (T)root.FindChildren(name, typeof(T).Name, true, false)[0];

    private static void Load()
    {
        if (_scene != null) return;
        _scene = GD.Load<PackedScene>("res://assets/models/stingwing.glb");
        var model = _scene.Instantiate<Node3D>();
        var source = (BaseMaterial3D)Find<MeshInstance3D>(model, "stingwing").Mesh.SurfaceGetMaterial(0);
        _paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/stingwing.gdshader") };
        _paint.SetShaderParameter("albedo", source.AlbedoTexture);
        _paint.SetShaderParameter("normals", source.NormalTexture);
        _paint.SetShaderParameter("orm", source.RoughnessTexture);
        _missile = Find<MeshInstance3D>(model, "missil").Mesh;
        // As asas são movidas por código; as faixas paradas delas atrapalhariam.
        var player = Find<AnimationPlayer>(model, "*");
        foreach (string name in player.GetAnimationList())
        {
            var clip = player.GetAnimation(name);
            clip.LoopMode = name == "Shoot" ? Animation.LoopModeEnum.None : Animation.LoopModeEnum.Linear;
            for (int t = clip.GetTrackCount() - 1; t >= 0; t--)
                if (clip.TrackGetPath(t).GetConcatenatedSubNames().ToString() is var bone && (bone.StartsWith("wing") || bone == "tail")) clip.RemoveTrack(t);
        }
        model.Free();
    }

    private static AnimationTree BuildTree(Node3D model)
    {
        var player = Find<AnimationPlayer>(model, "*");
        // Quadril e pernas continuam boiando durante o tiro.
        var shot = new AnimationNodeOneShot { FilterEnabled = true, FadeInTime = 0.12f, FadeOutTime = 0.25f };
        var clip = player.GetAnimation("Shoot");
        for (int t = 0; t < clip.GetTrackCount(); t++)
            if (!CalmBones.Any(clip.TrackGetPath(t).GetConcatenatedSubNames().ToString().StartsWith)) shot.SetFilterPath(clip.TrackGetPath(t), true);

        var root = new AnimationNodeBlendTree();
        root.AddNode("hover", new AnimationNodeAnimation { Animation = "Hover" });
        root.AddNode("fly", new AnimationNodeAnimation { Animation = "Fly" });
        root.AddNode("shoot", new AnimationNodeAnimation { Animation = "Shoot" });
        root.AddNode("move", new AnimationNodeBlend2());
        root.AddNode("shot", shot);
        root.ConnectNode("move", 0, "hover");
        root.ConnectNode("move", 1, "fly");
        root.ConnectNode("shot", 0, "move");
        root.ConnectNode("shot", 1, "shoot");
        root.ConnectNode("output", 0, "shot");
        // Avança junto com a batalha: pausa e acelera com ela, e o disparo cai no quadro certo.
        var tree = new AnimationTree { TreeRoot = root, CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual };
        model.AddChild(tree);
        tree.AnimPlayer = tree.GetPathTo(player);
        tree.Active = true;
        return tree;
    }

    private void Request(AnimationNodeOneShot.OneShotRequest request) => _tree.Set("parameters/shot/request", (int)request);

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Position = position;
        float speed = velocity.Length();
        float before = _heading, was = _speed;
        _heading = Mathf.LerpAngle(_heading, Motion.Yaw(speed > 0.6f && !_charging ? velocity : facing), Motion.Smooth(6, dt));
        _speed = Mathf.Lerp(_speed, speed, Motion.Smooth(5, dt));
        _move = Mathf.Lerp(_move, Mathf.Min(1, speed / 2.5f), Motion.Smooth(3.5f, dt));
        if (dt > 0)
        {
            // Tomba para dentro da curva, deita ao arrancar e empina ao frear.
            float turning = Mathf.AngleDifference(before, _heading) / dt, push = (_speed - was) / dt;
            _roll = Mathf.Lerp(_roll, Mathf.Clamp(turning * 0.22f, -0.5f, 0.5f), Motion.Smooth(5, dt));
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(-push * 0.07f, -0.3f, 0.45f), Motion.Smooth(4, dt));
        }
        // Tranco do disparo: mola amortecida, em passos curtos para não explodir em 4x.
        for (float left = dt; left > 0; left -= 0.01f)
        {
            float step = Mathf.Min(left, 0.01f);
            _kickSpeed += (-_kick * 90 - _kickSpeed * 11) * step;
            _kick += _kickSpeed * step;
        }
        Rotation = Vector3.Up * _heading;
        _body.Position = new Vector3(0, _altitude + Pivot + _kick * 0.15f, _kick);
        _body.Rotation = new Vector3(_pitch + _kick * 0.9f, 0, _roll);
        _tree.Set("parameters/move/blend_amount", _move);
        _tree.Advance(dt);
        BeatWings(dt);
    }

    /// <summary>Oito batidas por segundo; as de baixo vêm atrasadas, e a ponta gira no fim de cada batida.</summary>
    private void BeatWings(float dt)
    {
        _beat = Mathf.PosMod(_beat + dt * Mathf.Tau * (8 + 2.5f * _move), Mathf.Tau * 8);
        for (int i = 0; i < Wings.Length; i++)
        {
            var (_, side, swing, lag) = Wings[i];
            float angle = _beat - lag;
            var sweep = new Quaternion(BoneUp, side * (0.16f + swing * Mathf.Sin(angle)));
            var twist = new Quaternion(Vector3.Right, 0.13f * Mathf.Cos(angle));
            _skeleton.SetBonePoseRotation(_wings[i], sweep * twist);
        }
        _skeleton.SetBonePoseRotation(_tail, new Quaternion(Vector3.Right, 0.09f * Mathf.Sin(_beat / 8 * 3) - _pitch * 0.4f));
    }

    public Vector3 Fire()
    {
        _loaded.Visible = false;
        _charging = false; // a animação segue sozinha até a mão se refazer
        _kickSpeed += 2.6f;
        return Position + (Muzzle + Vector3.Up * _altitude).Rotated(Vector3.Up, _heading);
    }

    public new void Hide() => Visible = false;
}

/// <summary>O voo do míssil da Stingwing: sai de lado, faz a curva e fecha no alvo.</summary>
public static class MissileFlight
{
    private const float Size = 1.35f;

    public static MeshInstance3D Create(Vector3 position) => new()
    {
        Mesh = StingwingView.Missile, Position = position, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    /// <summary>Desvio em relação à linha reta. done vai de 0 a 1; o número do tiro escolhe o lado e o tamanho da curva.</summary>
    public static Vector3 Offset(float done, Vector3 line, int shot)
    {
        float length = line.Length();
        if (length < 0.01f) return Vector3.Zero;
        Vector3 side = line.Cross(Vector3.Up).Normalized() * (shot % 2 == 0 ? 1 : -1);
        float wide = Mathf.Min(2.6f, length * 0.3f) * (0.75f + shot * 7 % 5 * 0.12f);
        float arc = Mathf.Sin(Mathf.Pi * Mathf.Pow(done, 0.8f)), calm = done * (1 - done) * 4;
        // Além do arco, uma ondulação que some perto do alvo.
        return side * (wide * arc + 0.22f * calm * Mathf.Sin(done * 15)) + Vector3.Up * (0.45f * wide * arc + 0.22f * calm * Mathf.Cos(done * 15));
    }

    public static void Aim(MeshInstance3D node, Vector3 path)
    {
        if (path.LengthSquared() < 1e-6f) return;
        Vector3 up = Mathf.Abs(path.Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up;
        node.Basis = Basis.LookingAt(path, up).Scaled(Vector3.One * Size);
    }
}
