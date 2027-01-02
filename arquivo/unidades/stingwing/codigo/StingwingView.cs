using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>
/// Stingwing dos Nhar'ek: voa, segura o punho e dispara a própria mão, que vira um míssil e depois se refaz.
/// Modelo, esqueleto e animações saem de tools/blender/stingwing.py; as asas são batidas aqui.
/// </summary>
public partial class StingwingView : Node3D, IHeavyView
{
    /// <summary>Verde-ácido dos Nhar'ek.</summary>
    public static readonly Color Acid = new("8cff3a");
    /// <summary>Altura dos pés em batalha.</summary>
    public const float FlightHeight = 3.4f;
    private const float Pivot = 1.1f; // o corpo inclina em volta da cintura
    // No espaço dos ossos valem os eixos do Blender: frente em +Y e alto em +Z.
    private static readonly Vector3 BoneUp = Vector3.Back;
    // Do cotovelo ao punho: para onde o míssil aponta no osso dele.
    private static readonly Vector3 WristWay = new Vector3(0.059f, 0.07f, -0.265f).Normalized();
    private static readonly string[] CalmBones = ["hips", "thigh", "shin", "foot", "toe"];
    // Bem de frente ela não atira de lado: o corpo desvia do alvo até aqui enquanto mira.
    private const float AimLimit = 0.9f;
    private static readonly (string Bone, float Side, float Swing, float Lag)[] Wings =
        [("wing_up_L", -1, 0.42f, 0), ("wing_up_R", 1, 0.42f, 0), ("wing_low_L", -1, 0.34f, 1.2f), ("wing_low_R", 1, 0.34f, 1.2f)];

    private const string Path = "res://assets/personagens/stingwing/stingwing.glb";
    private sealed record Parts(PackedScene Scene, ShaderMaterial Paint, Mesh Missile);
    // Um conjunto por arquivo: cada versão guardada tem o seu modelo.
    private static readonly Dictionary<string, Parts> Loaded = [];
    private static readonly StringName SmearPivot = "pivot", SmearAxis = "axis", SmearRight = "right", Smear = "smear";

    private readonly Node3D _body = new(), _loaded;
    private readonly AnimationTree _tree;
    private readonly Skeleton3D _skeleton;
    private readonly int[] _wings;
    private readonly int _tail, _wrist, _spine, _chest, _neck, _head;
    private readonly int[] _thighs, _shins, _feet, _arms, _forearms, _feelers;
    private readonly MeshInstance3D _skin;
    private readonly float _altitude;
    // O jeito de cada uma: ritmo, tamanho, quanto vagueia e em que ponto do vaivém começa.
    private readonly float _tempo = Vary(1, 0.16f), _wingRate = Vary(8.2f, 1.1f), _roam, _seed = GD.Randf() * 1000;
    private float _life;
    private float _heading, _move, _beat, _pitch, _roll, _kick, _kickSpeed;
    private bool _charging;
    // Mirando (0 a 1), quanto tempo ainda mira depois do tiro, força das asas e fase da ondulação do corpo.
    private float _aim, _aimLeft, _effort = 0.7f, _swim = GD.Randf() * Mathf.Tau, _hurt;
    private Vector3 _velocity;
    // Partes soltas: cada uma chega atrasada, passa do ponto e volta.
    private readonly Spring _legs = new(1.3f, 0.3f), _knees = new(1.7f, 0.3f), _loose = new(1.9f, 0.3f), _antennae = new(3.4f, 0.14f),
        _lift = new(0.7f, 0.5f), _flinch = new(2.2f, 0.28f);
    private Vector3 _drop;
    private float _fallAge, _fallFrom, _spin;
    private const float FallKick = 1.6f, FallPull = 9, Lying = 0.45f;

    /// <summary>Mola amortecida, em passos curtos para não explodir em 4x.</summary>
    private sealed class Spring(float frequency, float damping)
    {
        public Vector3 At, Speed;

        public void Step(Vector3 goal, float dt)
        {
            float w = frequency * Mathf.Tau;
            for (float left = dt; left > 0; left -= 0.01f)
            {
                float step = Mathf.Min(left, 0.01f);
                Speed += ((goal - At) * w * w - Speed * 2 * damping * w) * step;
                At += Speed * step;
            }
        }
    }

    /// <summary>O míssil sozinho, de bico para -Z.</summary>
    public static Mesh Missile => Load(Path).Missile;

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

    /// <summary>Guardada à parte: um tiro ainda a consulta depois que ela morre e o modelo sai de cena.</summary>
    public float CenterHeight { get; private set; }
    public IEnumerable<Vector3> Footfalls => [];

    public StingwingView(Vector3 position, Vector3 facing, float altitude = FlightHeight, string path = Path)
    {
        _altitude = altitude;
        CenterHeight = altitude + 1.2f;
        // No hangar ela quase não sai do lugar; em batalha, cada uma tem a sua altura e vagueia em volta dela.
        _roam = altitude < 1 ? 0.25f : 1;
        var parts = Load(path);
        var model = parts.Scene.Instantiate<Node3D>();
        Find<MeshInstance3D>(model, "missil").Free();
        model.Position = Vector3.Down * Pivot;
        _body.Scale = Vector3.One * Vary(1, 0.06f * _roam);
        AddChild(_body);
        _body.AddChild(model);
        _skin = Find<MeshInstance3D>(model, "stingwing");
        _skin.MaterialOverride = parts.Paint;
        _skeleton = Find<Skeleton3D>(model, "*");
        _wings = [.. Wings.Select(w => _skeleton.FindBone(w.Bone))];
        _tail = _skeleton.FindBone("tail");
        _wrist = _skeleton.FindBone("missile");
        (_spine, _chest, _neck, _head) = (_skeleton.FindBone("spine"), _skeleton.FindBone("chest"), _skeleton.FindBone("neck"), _skeleton.FindBone("head"));
        int[] Pair(string name) => [_skeleton.FindBone(name + "_L"), _skeleton.FindBone(name + "_R")];
        (_thighs, _shins, _feet) = (Pair("thigh"), Pair("shin"), Pair("foot"));
        (_arms, _forearms, _feelers) = (Pair("upper_arm"), Pair("forearm"), Pair("antenna"));

        var wrist = new BoneAttachment3D { BoneName = "missile" };
        _skeleton.AddChild(wrist);
        wrist.AddChild(_loaded = new MeshInstance3D
        {
            Mesh = parts.Missile, Position = WristWay * 0.1f, Basis = Basis.LookingAt(WristWay, Vector3.Up), Visible = false,
        });

        _tree = BuildTree(model);
        _beat = GD.Randf() * Mathf.Tau;
        Position = position;
        _heading = Motion.Yaw(facing);
        Animate(position, Vector3.Zero, facing, 0);
    }

    /// <summary>Cada uma começa em um ponto diferente do balanço.</summary>
    public override void _Ready() => _tree.Advance(GD.Randf() * 3.6);

    private static float Vary(float middle, float spread) => middle + (GD.Randf() * 2 - 1) * spread;

    /// <summary>Vaivém lento e irregular, de -1 a 1, que nunca se repete igual; cada eixo tem o seu.</summary>
    private float Wander(float rate, float axis)
    {
        float t = _life * rate + _seed * (axis + 1);
        return (Mathf.Sin(t) + 0.6f * Mathf.Sin(t * 1.71f + axis) + 0.35f * Mathf.Sin(t * 2.93f + axis * 2)) / 1.95f;
    }

    private static T Find<T>(Node root, string name) where T : Node => (T)root.FindChildren(name, typeof(T).Name, true, false)[0];

    private static Parts Load(string path)
    {
        if (Loaded.TryGetValue(path, out var known)) return known;
        var scene = GD.Load<PackedScene>(path);
        var model = scene.Instantiate<Node3D>();
        var source = (BaseMaterial3D)Find<MeshInstance3D>(model, "stingwing").Mesh.SurfaceGetMaterial(0);
        var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/unidades/stingwing.gdshader") };
        paint.SetShaderParameter("albedo", source.AlbedoTexture);
        paint.SetShaderParameter("normals", source.NormalTexture);
        paint.SetShaderParameter("orm", source.RoughnessTexture);
        // Duas cópias fracas das asas, atrasadas, fazem o borrão da batida.
        ShaderMaterial Ghost(float back, Material? next)
        {
            var ghost = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/unidades/stingwing_borrao.gdshader"), NextPass = next };
            ghost.SetShaderParameter("albedo", source.AlbedoTexture);
            ghost.SetShaderParameter("back", back);
            return ghost;
        }
        paint.NextPass = Ghost(0.5f, Ghost(1, null));
        var missile = Find<MeshInstance3D>(model, "missil").Mesh;
        // As asas são movidas por código; as faixas paradas delas atrapalhariam.
        var player = Find<AnimationPlayer>(model, "*");
        foreach (string name in player.GetAnimationList())
        {
            var clip = player.GetAnimation(name);
            clip.LoopMode = name == "Shoot" ? Animation.LoopModeEnum.None : Animation.LoopModeEnum.Linear;
            for (int t = clip.GetTrackCount() - 1; t >= 0; t--)
                if (clip.TrackGetPath(t).GetConcatenatedSubNames().ToString() is var bone && (bone.StartsWith("wing") || bone.StartsWith("antenna") || bone == "tail")) clip.RemoveTrack(t);
        }
        model.Free();
        return Loaded[path] = new Parts(scene, paint, missile);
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
        root.AddNode("hover_b", new AnimationNodeAnimation { Animation = "HoverB" });
        root.AddNode("fly", new AnimationNodeAnimation { Animation = "Fly" });
        root.AddNode("fly_b", new AnimationNodeAnimation { Animation = "FlyB" });
        root.AddNode("rest", new AnimationNodeBlend2());
        root.AddNode("cruise", new AnimationNodeBlend2());
        root.AddNode("tempo", new AnimationNodeTimeScale());
        root.AddNode("shoot", new AnimationNodeAnimation { Animation = "Shoot" });
        root.AddNode("move", new AnimationNodeBlend2());
        root.AddNode("shot", shot);
        root.ConnectNode("rest", 0, "hover");
        root.ConnectNode("rest", 1, "hover_b");
        root.ConnectNode("cruise", 0, "fly");
        root.ConnectNode("cruise", 1, "fly_b");
        root.ConnectNode("move", 0, "rest");
        root.ConnectNode("move", 1, "cruise");
        root.ConnectNode("tempo", 0, "move");
        root.ConnectNode("shot", 0, "tempo");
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
        _life += dt;
        _aimLeft -= dt;
        Vector3 was = _velocity;
        _velocity = _velocity.Lerp(velocity, Motion.Smooth(9, dt));
        Vector3 push = dt > 0 ? ((_velocity - was) / dt).LimitLength(16) : Vector3.Zero;
        float pace = _velocity.Length();
        _aim = Mathf.Lerp(_aim, _charging || _aimLeft > 0 ? 1 : 0, Motion.Smooth(7, dt));

        // O corpo aponta para onde voa. Recuando, vai de costas; mirando, desvia pouco do alvo.
        float target = Motion.Yaw(facing), aside = pace > 0.1f ? Mathf.AngleDifference(target, Motion.Yaw(_velocity)) : 0;
        if (Mathf.Abs(aside) > Mathf.Pi / 2) aside = Mathf.Sign(aside) * (Mathf.Pi - Mathf.Abs(aside));
        aside = Mathf.Clamp(aside, -Mathf.Lerp(Mathf.Pi, AimLimit, _aim), Mathf.Lerp(Mathf.Pi, AimLimit, _aim)) * Mathf.SmoothStep(0.6f, 2.6f, pace);
        float before = _heading;
        _heading = Mathf.LerpAngle(_heading, target + aside + 0.12f * Wander(0.9f, 5), Motion.Smooth(5.5f, dt));
        Vector3 local = _velocity.Rotated(Vector3.Up, -_heading), pull = push.Rotated(Vector3.Up, -_heading);
        float ahead = -local.Z;

        // Carregando o tiro, o corpo só deita pela metade, para mirar.
        float lying = Mathf.Clamp(ahead / 4.4f, 0, 1) * (0.88f + 0.12f * Wander(0.6f, 6));
        _move = Mathf.Lerp(_move, Mathf.Lerp(lying, Mathf.Min(lying, 0.4f), _aim), Motion.Smooth(4, dt));

        // Rápida, voa baixo; ao frear, sobe. A mola dá o mergulho e a subida.
        float fast = Mathf.Min(1, pace / 4.4f);
        _lift.Step(Vector3.Up * (0.55f - 1.15f * fast) * _roam, dt);
        float climb = _lift.Speed.Y;
        if (dt > 0)
        {
            // Tomba para dentro da curva, deita ao arrancar e empina ao frear ou recuar.
            float turning = Mathf.AngleDifference(before, _heading) / dt;
            _roll = Mathf.Lerp(_roll, Mathf.Clamp(turning * 0.16f - local.X * 0.1f, -0.6f, 0.6f), Motion.Smooth(4, dt));
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(pull.Z * 0.035f + climb * 0.12f - Mathf.Min(0, ahead) * 0.1f, -0.35f, 0.5f), Motion.Smooth(5, dt));
        }
        // Tranco do disparo: mola amortecida, em passos curtos para não explodir em 4x.
        for (float left = dt; left > 0; left -= 0.01f)
        {
            float step = Mathf.Min(left, 0.01f);
            _kickSpeed += (-_kick * 90 - _kickSpeed * 11) * step;
            _kick += _kickSpeed * step;
        }
        _flinch.Step(Vector3.Zero, dt);
        _hurt = Mathf.MoveToward(_hurt, 0, dt * 2.5f);

        Rotation = Vector3.Up * _heading;
        var roam = new Vector3(0.3f * Wander(0.8f, 0), 0.4f * Wander(0.55f, 1), 0.3f * Wander(0.7f, 2)) * _roam;
        _body.Position = new Vector3(0, _altitude + Pivot + _kick * 0.15f, _kick) + roam + _lift.At + _flinch.At;
        CenterHeight = _body.Position.Y - Pivot + 1.2f;
        _body.Rotation = new Vector3(_pitch + _kick * 0.9f + _flinch.At.Z * 1.3f + 0.05f * Wander(1.1f, 3), 0,
            _roll - _flinch.At.X * 1.3f + 0.07f * Wander(0.9f, 4));
        _tree.Set("parameters/move/blend_amount", _move);
        _tree.Set("parameters/rest/blend_amount", 0.5f + 0.5f * Wander(0.35f, 7));
        _tree.Set("parameters/cruise/blend_amount", 0.5f + 0.5f * Wander(0.4f, 8));
        _tree.Set("parameters/tempo/scale", _tempo * (1 + 0.15f * Wander(0.5f, 9)));
        _tree.Advance(dt);

        LookAt(Mathf.AngleDifference(_heading, target));
        pull.Y = climb * 2;
        LetLoose(pull, dt);
        // Força quando arranca, freia ou sobe; em velocidade constante, plana com batidas curtas.
        float work = 0.72f + Mathf.Min(0.55f, pull.Length() * 0.05f) + Mathf.Max(0, climb) * 0.15f - 0.3f * fast;
        _effort = Mathf.Lerp(_effort, Mathf.Clamp(work, 0.4f, 1.3f), Motion.Smooth(6, dt));
        BeatWings(dt, _effort, _effort);
    }

    /// <summary>Gira um osso em torno de um eixo do corpo, por cima da pose da animação. Do tronco para as pontas.</summary>
    private void Turn(int bone, Vector3 axis, float angle)
    {
        if (Mathf.Abs(angle) < 0.001f) return;
        var parent = _skeleton.GetBoneGlobalPose(_skeleton.GetBoneParent(bone)).Basis.GetRotationQuaternion();
        _skeleton.SetBonePoseRotation(bone, (parent.Inverse() * new Quaternion(axis, angle) * parent * _skeleton.GetBonePoseRotation(bone)).Normalized());
    }

    /// <summary>A cabeça acompanha o alvo e fica nivelada; para atirar, o tronco gira junto.</summary>
    private void LookAt(float aside)
    {
        float torso = Mathf.Clamp(aside, -1.1f, 1.1f) * _aim, head = Mathf.Clamp(aside - torso, -1.25f, 1.25f);
        Turn(_spine, Vector3.Up, torso * 0.45f + head * 0.1f);
        Turn(_chest, Vector3.Up, torso * 0.55f + head * 0.12f);
        Turn(_neck, Vector3.Up, head * 0.33f);
        Turn(_head, Vector3.Up, head * 0.45f);
        Turn(_head, Vector3.Back, -_roll * 0.6f);
    }

    /// <summary>Pernas, braços e antenas ficam para trás quando o corpo acelera, passam do ponto quando ele freia; uma onda lenta desce pelo corpo.</summary>
    private void LetLoose(Vector3 pull, float dt)
    {
        _legs.Step(pull * 0.04f, dt);
        _knees.Step(_legs.At, dt);
        _loose.Step(pull * 0.035f, dt);
        _antennae.Step(pull * 0.05f + new Vector3(0.1f * Wander(2.1f, 11), 0, 0.14f * Wander(1.7f, 12)), dt);
        _swim = Mathf.PosMod(_swim + dt * Mathf.Tau * _tempo * (0.55f + 0.4f * _move), Mathf.Tau);
        float wave = 0.6f + 0.7f * _move;
        Turn(_spine, Vector3.Right, 0.05f * wave * Mathf.Sin(_swim) * (1 - _aim));
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1 : 1, late = i == 0 ? 0.9f : 0;
            Turn(_thighs[i], Vector3.Right, Mathf.Clamp(_legs.At.Z, -0.5f, 0.5f) + 0.13f * wave * Mathf.Sin(_swim - 0.9f - late));
            Turn(_thighs[i], Vector3.Back, Mathf.Clamp(-_legs.At.X, -0.35f, 0.35f));
            // O joelho dobra bem para trás, mas quase não estica além da pose.
            Turn(_shins[i], Vector3.Right, Mathf.Clamp(_knees.At.Z * 0.9f - Mathf.Abs(_knees.At.Y) * 0.3f + 0.2f * wave * Mathf.Sin(_swim - 1.8f - late), -0.8f, 0.2f));
            Turn(_shins[i], Vector3.Back, Mathf.Clamp(-_knees.At.X * 0.6f, -0.25f, 0.25f));
            Turn(_feet[i], Vector3.Right, 0.16f * wave * Mathf.Sin(_swim - 2.7f - late));
            float free = 1 - 0.9f * _aim;
            Turn(_arms[i], Vector3.Right, Mathf.Clamp(_loose.At.Z, -0.6f, 0.5f) * free + 0.08f * free * Mathf.Sin(_swim - 1.2f - late));
            Turn(_arms[i], Vector3.Back, (Mathf.Clamp(-_loose.At.X * 0.7f, -0.3f, 0.3f) - side * Mathf.Clamp(_loose.At.Y * 0.6f, -0.2f, 0.2f)) * free);
            Turn(_forearms[i], Vector3.Right, Mathf.Clamp(_loose.At.Z * 0.6f, -0.25f, 0.4f) * free + 0.12f * free * Mathf.Sin(_swim - 2 - late));
            _skeleton.SetBonePoseRotation(_feelers[i], Quaternion.Identity);
            Turn(_feelers[i], Vector3.Right, Mathf.Clamp(-_antennae.At.Z - _antennae.At.Y, -0.5f, 0.6f) + 0.1f * Wander(2.6f, 13 + i));
            Turn(_feelers[i], Vector3.Up, Mathf.Clamp(_antennae.At.X, -0.5f, 0.5f) + 0.12f * Wander(2.2f, 15 + i));
        }
    }

    /// <summary>Cerca de oito batidas por segundo; a força muda a abertura e o ritmo. As de baixo vêm atrasadas, e a ponta gira no fim de cada batida.</summary>
    private void BeatWings(float dt, float left, float right)
    {
        float rate = Mathf.Tau * _wingRate * (0.8f + 0.35f * (left + right) / 2 + 0.1f * Wander(1.3f, 10));
        _beat = Mathf.PosMod(_beat + dt * rate, Mathf.Tau * 8);
        var smear = Vector2.Zero;
        for (int i = 0; i < Wings.Length; i++)
        {
            var (_, side, swing, lag) = Wings[i];
            // Atingida, perde o compasso por um instante.
            float angle = _beat - lag + side * _hurt * 0.9f, force = (side < 0 ? left : right) * (1 - 0.35f * _hurt);
            // Batida curta: as asas ficam mais abertas para trás, planando.
            var sweep = new Quaternion(BoneUp, side * (0.16f + 0.12f * (1 - force) + swing * force * Mathf.Sin(angle)));
            var twist = new Quaternion(Vector3.Right, 0.13f * force * Mathf.Cos(angle));
            _skeleton.SetBonePoseRotation(_wings[i], sweep * twist);
            float trail = swing * force * Mathf.Cos(angle) * rate * 0.011f;
            if (i < 2) smear.X = trail; else smear.Y = trail;
        }
        _skeleton.SetBonePoseRotation(_tail, new Quaternion(Vector3.Right, 0.09f * Mathf.Sin(_beat / 8 * 3) - _pitch * 0.4f - Mathf.Clamp(_legs.At.Z * 0.5f, -0.3f, 0.3f)));
        var chest = _skeleton.GetBoneGlobalPose(_chest);
        _skin.SetInstanceShaderParameter(SmearPivot, chest * new Vector3(0, -0.09f, 0.15f));
        _skin.SetInstanceShaderParameter(SmearAxis, chest.Basis * BoneUp);
        _skin.SetInstanceShaderParameter(SmearRight, chest.Basis * Vector3.Right);
        _skin.SetInstanceShaderParameter(Smear, smear);
    }

    /// <summary>Atingida: o corpo é jogado na direção do tiro e volta.</summary>
    public void Hit(Vector3 way, float damage)
    {
        float force = Mathf.Clamp(damage / 40, 0.25f, 1.2f);
        way = way.Normalized().Rotated(Vector3.Up, -_heading);
        _flinch.Speed = (_flinch.Speed + (way + Vector3.Down * 0.3f) * 3.2f * force).LimitLength(5);
        _antennae.Speed += way * 3 * force;
        _hurt = Mathf.Min(1, _hurt + 0.6f * force);
    }

    // ---------- queda ----------

    public bool Light => true;
    public float FallTime { get; private set; }

    /// <summary>Uma asa falha: ela dá um último impulso, gira e despenca com a velocidade que tinha.</summary>
    public void StartFall()
    {
        _charging = false;
        _loaded.Visible = false;
        Request(AnimationNodeOneShot.OneShotRequest.FadeOut);
        _fallAge = 0;
        _fallFrom = _body.Position.Y;
        _drop = _velocity * 0.7f * _roam;
        _spin = (GD.Randf() < 0.5f ? -1 : 1) * (float)GD.RandRange(5.5, 9);
        FallTime = (FallKick + Mathf.Sqrt(FallKick * FallKick + 2 * FallPull * Mathf.Max(0.05f, _fallFrom - Lying))) / FallPull;
    }

    public void AdvanceFall(float dt)
    {
        _fallAge = Mathf.Min(_fallAge + dt, FallTime);
        _life += dt;
        float share = _fallAge / FallTime;
        Position += _drop * dt;
        _heading += _spin * Mathf.Min(1, _fallAge * 4) * dt;
        Rotation = Vector3.Up * _heading;
        _body.Position = new Vector3(0, _fallFrom + FallKick * _fallAge - FallPull * _fallAge * _fallAge / 2, 0);
        CenterHeight = _body.Position.Y;
        float tip = Mathf.SmoothStep(0, 1, share);
        _body.Rotation = new Vector3(Mathf.Lerp(_pitch, -1.25f, tip), 0, _roll + Mathf.Sign(_spin) * 0.7f * tip);
        _aim = Mathf.Lerp(_aim, 0, Motion.Smooth(7, dt));
        _tree.Set("parameters/move/blend_amount", _move * (1 - share));
        _tree.Advance(dt * 0.5f);
        // Pernas e braços jogados para fora pelo giro.
        LetLoose(new Vector3(-_spin * 0.8f, -6, 5 * Mathf.Sin(_fallAge * 9)), dt);
        BeatWings(dt, _spin > 0 ? 0.15f : 0.8f, _spin > 0 ? 0.8f : 0.15f);
    }

    public void BecomeWreck() => Hide();

    public Vector3 Fire()
    {
        _loaded.Visible = false;
        _aimLeft = 0.45f;
        _charging = false; // a animação segue sozinha até a mão se refazer
        _kickSpeed += 2.6f;
        // Sai de onde a mão está de fato, com o corpo inclinado e em movimento.
        return _skeleton.GlobalTransform * (_skeleton.GetBoneGlobalPose(_wrist).Origin + _skeleton.GetBoneGlobalPose(_wrist).Basis.Orthonormalized() * WristWay * 0.1f);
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
