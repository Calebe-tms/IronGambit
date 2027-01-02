using System;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Um mapa do campo de teste: o que se vê, o que barra o caminho e onde a luta acontece.</summary>
public sealed partial class FieldMap : Node3D
{
    private const string Union = "cena_unida";

    public static readonly (string Id, string Name)[] All = [("deserto", "Planeta deserto"), ("base", "Base"), ("liso", "Campo liso")];

    public MapDef Field { get; private init; } = null!;
    public Vec2 Center { get; private init; }
    public Func<float, float, float>? Height { get; private set; }
    /// <summary>Peças unidas ao chão, nos mapas que têm o tratamento.</summary>
    public bool United { get; private set; }
    public bool HasUnion { get; private init; }

    /// <summary>Acabamento da luz que se pode ligar e desligar.</summary>
    public LightFinish? Finish { get; private set; }

    private Action _build = () => { };

    /// <param name="look">Cor dos prédios de cenário.</param>
    public static FieldMap Create(string id, TeamLook look)
    {
        switch (id)
        {
            case "deserto" or "vale":
            {
                var layout = DesertMap.LoadMap(id);
                var map = new FieldMap { Field = layout.Field(), Center = layout.Base };
                map._build = () =>
                {
                    var desert = new DesertMap(layout);
                    map.AddChild(desert);
                    map.Height = desert.HeightAt;
                };
                return map;
            }
            case "base":
            {
                var sample = SampleMap.Parse(FileAccess.GetFileAsString("res://data/amostra.json"));
                var map = new FieldMap { Field = sample.Field(), Center = new Vec2(19, 5), HasUnion = true, United = true };
                map._build = () =>
                {
                    look.Structure.SetShaderParameter("dust_height", 2.6f);
                    map.Finish = BaseLight(map, new Aabb(new Vector3(-75, -4, -50), new Vector3(150, 34, 100)));
                    var ground = new SampleGround(sample, look);
                    map.AddChild(ground);
                    map.Height = (x, z) => ground.HeightAt(x, z);
                };
                return map;
            }
            default:
            {
                var map = new FieldMap { Field = new MapDef("Campo liso", 34, 24, []) };
                map._build = () =>
                {
                    World.AddLighting(map);
                    map.AddChild(new Ground(34));
                };
                return map;
            }
        }
    }

    public override void _Ready() => _build();

    public void Unite(bool on)
    {
        United = on;
        RenderingServer.GlobalShaderParameterSet(Union, on && IsInsideTree() ? 1f : 0f);
    }

    // A união vale só com o mapa na tela: o hangar segue com as cores de sempre.
    public override void _EnterTree() => RenderingServer.GlobalShaderParameterSet(Union, United ? 1f : 0f);
    public override void _ExitTree() => RenderingServer.GlobalShaderParameterSet(Union, 0f);

    /// <summary>A luz da amostra: céu fechado, névoa rasa e sol baixo.</summary>
    public static LightFinish BaseLight(Node parent, Aabb probe)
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
        parent.AddChild(new WorldEnvironment { Environment = air });
        var finish = new LightFinish(air, 0.75f, 3, probe);
        parent.AddChild(finish);
        // Luz baixa e coada, vinda do alto à esquerda, que desenha o volume e deixa sombra comprida.
        parent.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-40, -52, 0), LightColor = new Color("ffe4c6"), LightEnergy = 2.1f, LightAngularDistance = 1.2f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 150, ShadowBlur = 1.4f,
        });
        return finish;
    }
}
