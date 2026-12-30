using Godot;

namespace IronGambit;

/// <summary>
/// Acabamento da luz de uma tela de batalha: o chão devolve luz para as peças, o metal espelha o lugar
/// e as quinas brilhantes não tremem. Liga e desliga para comparar (--luz=0 abre desligado).
/// </summary>
public partial class LightFinish : Node
{
    private const float Sharp = 0.25f, SharpLimit = 0.18f; // o padrão do Godot

    private readonly Godot.Environment _air;
    private readonly float _bounce, _sky;
    private readonly ReflectionProbe? _probe;
    private readonly Godot.Environment.AmbientSource _before;
    private bool _on = Automation.Argument("--luz=") != "0";

    /// <param name="bounce">Quanto da luz ambiente vem do céu e do chão, em vez de uma cor só.</param>
    /// <param name="sky">Força do céu na luz e nos reflexos.</param>
    /// <param name="mirror">Área cujo reflexo é fotografado uma vez, ao abrir a tela.</param>
    public LightFinish(Godot.Environment air, float bounce, float sky = 1, Aabb? mirror = null)
    {
        (_air, _bounce, _sky, _before) = (air, bounce, sky, air.AmbientLightSource);
        if (mirror is { } area)
            AddChild(_probe = new ReflectionProbe
            {
                Position = area.GetCenter(), Size = area.Size, OriginOffset = Vector3.Up * (area.Size.Y * 0.5f - 2),
                UpdateMode = ReflectionProbe.UpdateModeEnum.Once, AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled,
                BlendDistance = 12, MaxDistance = 260, EnableShadows = true,
            });
    }

    public bool On
    {
        get => _on;
        set { _on = value; if (IsInsideTree()) Apply(value); }
    }

    public override void _EnterTree() => Apply(_on);

    private void Apply(bool on)
    {
        _air.AmbientLightSource = on ? Godot.Environment.AmbientSource.Sky : _before;
        _air.AmbientLightSkyContribution = on ? _bounce : 1;
        _air.BackgroundEnergyMultiplier = on ? _sky : 1;
        _air.SsilEnabled = on;
        _air.SsilRadius = 6;
        _air.SsilIntensity = 3;
        if (_probe != null) _probe.Visible = on;
        GetViewport().ScreenSpaceAA = on ? Viewport.ScreenSpaceAAEnum.Smaa : Viewport.ScreenSpaceAAEnum.Disabled;
        // O SMAA cobre o que o MSAA perde ao cair para 2x; o que se economiza paga parte da luz rebatida.
        GetViewport().Msaa3D = on ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Msaa4X;
        RenderingServer.ScreenSpaceRoughnessLimiterSetActive(true, on ? 1 : Sharp, on ? 0.4f : SharpLimit);
    }
}
