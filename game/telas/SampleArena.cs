using System;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Amostra do novo cenário, no Lab: a área em volta da base, com os bonecos lutando nela.</summary>
public partial class SampleArena(Color squad) : Node3D
{
    private const string Union = "cena_unida";

    public Color Squad { get; } = squad;

    private readonly TeamLook[] _teams = [new(squad), new(Main.TeamColors[1])];
    private readonly RtsCamera _camera = new() { MaxDistance = 90, PanLimit = new Vector2(56, 30) };
    private readonly SampleMap _map = SampleMap.Parse(FileAccess.GetFileAsString("res://data/amostra.json"));
    private readonly System.Collections.Generic.Dictionary<string, UnitDef> _units =
        UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/units.json"), FileAccess.GetFileAsString("res://data/civ_units.json"));
    private readonly StructureDef[] _structures = StructureDef.ParseAll(FileAccess.GetFileAsString("res://data/survival.json"));
    private Effects _effects = null!;
    private Skirmish _battle = null!;
    private BattleView? _view;
    private Button _united = null!, _finished = null!;
    private LightFinish _finish = null!;
    private readonly System.Collections.Generic.List<Button> _modes = [];
    private readonly System.Collections.Generic.Dictionary<float, Button> _speeds = [];
    private int _mode;
    private float _speed = 1;
    private double _accumulator;

    public override void _Ready()
    {
        BuildLighting();
        foreach (var team in _teams) team.Structure.SetShaderParameter("dust_height", 2.6f);
        var ground = new SampleGround(_map, _structures.ToDictionary(s => s.Id), _teams[0]);
        AddChild(ground);
        _camera.GroundHeight = (x, z) => ground.HeightAt(x, z);
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera) { Sand = new Color(0.30f, 0.25f, 0.20f) });
        BuildPanel();
        ShowGame();
        if (Automation.Argument("--view=") is { } view)
        {
            float[] v = Automation.Numbers(view);
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
        Start(0);
    }

    public LabState.SampleState State => new(_mode, _speed, _united.ButtonPressed, _camera.View);

    public void Restore(LabState.SampleState state)
    {
        if (state.Mode < _modes.Count)
        {
            Ui.Mark(_modes[state.Mode]);
            Start(state.Mode);
        }
        if (_speeds.TryGetValue(state.Speed, out var speed))
        {
            Ui.Mark(speed);
            _speed = _effects.Speed = state.Speed;
        }
        _united.SetPressedNoSignal(state.United);
        Unite(state.United);
        _camera.View = state.View;
    }

    // As outras telas seguem com as cores de sempre: a união só vale com a amostra aberta.
    public override void _EnterTree() => Unite(_united?.ButtonPressed ?? true);
    public override void _ExitTree() => Unite(false);
    private static void Unite(bool on) => RenderingServer.GlobalShaderParameterSet(Union, on ? 1f : 0f);

    private void BuildLighting()
    {
        var air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("2b2724"),
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new Color("3a4350"), SkyHorizonColor = new Color("8c8174"), GroundHorizonColor = new Color("7a6450"), GroundBottomColor = new Color("6e5842") } },
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("8d9ab0"), AmbientLightEnergy = 0.55f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6, TonemapExposure = 1.05f,
            GlowEnabled = true, GlowIntensity = 0.8f, GlowBloom = 0.02f, GlowHdrThreshold = 1.1f,
            SsaoEnabled = true, SsaoRadius = 2.4f, SsaoIntensity = 3.2f, SsaoLightAffect = 0.25f,
            FogEnabled = true, FogLightColor = new Color("5d544a"), FogDensity = 0.0012f, FogHeight = 1.5f, FogHeightDensity = 0.012f,
            VolumetricFogEnabled = true, VolumetricFogDensity = 0.0035f, VolumetricFogAlbedo = new Color("a89c8c"), VolumetricFogLength = 130,
            AdjustmentEnabled = true, AdjustmentContrast = 1.12f, AdjustmentSaturation = 0.98f,
        };
        AddChild(new WorldEnvironment { Environment = air });
        AddChild(_finish = new LightFinish(air, 0.75f, 3, new Aabb(new Vector3(-75, -4, -50), new Vector3(150, 34, 100))));
        // Luz baixa e coada, vinda do alto à esquerda, que desenha o volume e deixa sombra comprida.
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-40, -52, 0), LightColor = new Color("ffe4c6"), LightEnergy = 2.1f, LightAngularDistance = 1.2f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 150, ShadowBlur = 1.4f,
        });
    }

    private void ShowGame() => _camera.SetView(0, 47, 60, new Vector3(9, 0, 4));

    private void BuildPanel()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        var (panel, column) = Ui.Panel(280);
        panel.Position = new Vector2(32, 104);
        layer.AddChild(panel);
        column.AddChild(Ui.Text("Bonecos"));
        var modes = new ButtonGroup();
        for (int i = 0; i < _map.Modes.Length; i++)
        {
            int mode = i;
            _modes.Add(Ui.Toggle(_map.Modes[i].Name, modes, i == 0, () => Start(mode)));
            column.AddChild(_modes[i]);
        }
        column.AddChild(Ui.Text("Velocidade"));
        var speeds = new ButtonGroup();
        var row = Ui.Row();
        column.AddChild(row);
        foreach (var (text, speed) in ((string, float)[])[("II", 0), ("0,5x", 0.5f), ("1x", 1), ("2x", 2)])
        {
            var button = Ui.Toggle(text, speeds, speed == 1, () => _speed = _effects.Speed = speed);
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(_speeds[speed] = button);
        }
        column.AddChild(Ui.Text("Vista"));
        column.AddChild(Ui.Push("De jogo", ShowGame));
        column.AddChild(Ui.Push("Base", () => _camera.SetView(-14, 42, 46, new Vector3(-22, 0, 2))));
        column.AddChild(Ui.Push("De perto", () => _camera.SetView(14, 34, 24, new Vector3(13, 0, 6))));
        column.AddChild(Ui.Push("Ninho", () => _camera.SetView(-14, 42, 40, new Vector3(48, 0, 8))));
        column.AddChild(Ui.Text("Comparar"));
        column.AddChild(_united = Ui.Toggle("Peças unidas ao chão", null, true, () => Unite(_united.ButtonPressed)));
        column.AddChild(_finished = Ui.Toggle("Acabamento da luz", null, true, () => _finish.On = _finished.ButtonPressed));
        column.AddChild(Ui.Text("Quem cai volta: a luta não acaba.\nBorda, setas ou WASD movem\nBotão direito gira, roda aproxima", 15));
    }

    private void Start(int mode)
    {
        _mode = mode;
        _view?.QueueFree();
        _effects.Clear();
        _accumulator = 0;
        _battle = _map.Create(_mode, _units, _structures, 1);
        AddChild(_view = new BattleView(_battle, _teams, _effects, 200) { WreckSeconds = 14 });
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.25) * _speed;
        _accumulator = Math.Min(_accumulator + dt, 0.3);
        while (_accumulator >= Battle.Dt)
        {
            _accumulator -= Battle.Dt;
            _battle.Step();
            _view!.Sync();
        }
        _view!.Draw((float)(_accumulator / Battle.Dt), dt);
    }
}
