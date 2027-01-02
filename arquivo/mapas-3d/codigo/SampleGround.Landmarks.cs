using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Um marco por lugar, grande o bastante para se reconhecer de longe. A tela só mostra os já explorados.</summary>
public partial class SampleGround
{
    private readonly Dictionary<string, Node3D> _landmarks = [];
    private readonly TeamLook _neutral = new(new Color("7d828c"));

    /// <summary>Os marcos pelo código do lugar.</summary>
    public IReadOnlyDictionary<string, Node3D> Landmarks => _landmarks;

    private static StandardMaterial3D Glowing(Color color, float energy = 2.2f) =>
        new() { AlbedoColor = color, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = energy, Roughness = 0.4f };

    private void BuildLandmarks()
    {
        foreach (var place in _land!.Places)
        {
            Vec2 at = Territory.LandmarkAt(place);
            var holder = new Node3D { Position = new Vector3(at.X, HeightAt(at.X, at.Y), at.Y) };
            AddChild(holder);
            _landmarks[place.Id] = holder;
            var (color, height) = place.Id switch
            {
                "L1" => Temple(holder),
                "L2" => OldNest(holder),
                "L3" => Hull(holder),
                "L4" => Derrick(holder),
                "L5" => ScrapYard(holder),
                "L6" => Shaft(holder),
                "L7" => Sanctuary(holder),
                "L8" => Laboratory(holder),
                _ => Portal(holder),
            };
            holder.AddChild(new OmniLight3D
            {
                Position = Vector3.Up * height, LightColor = color, LightEnergy = 5, OmniRange = 22, LightVolumetricFogEnergy = 0,
                DistanceFadeEnabled = true, DistanceFadeBegin = 300, DistanceFadeLength = 60,
            });
        }
    }

    private void Put(Node3D holder, Mesh mesh, Material material, Vector3 at, Vector3? turn = null, Vector3? scale = null) =>
        holder.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = at, Rotation = turn ?? Vector3.Zero, Scale = scale ?? Vector3.One });

    /// <summary>Uma pedra escaneada de pé, do tamanho pedido.</summary>
    private void Standing(Node3D holder, Vector3 at, float width, float height, float shade = 1)
    {
        var mesh = Model("namaqualand_boulder_03");
        Aabb box = mesh.GetAabb();
        var scale = new Vector3(width / box.Size.X, height / box.Size.Y, width / box.Size.Z);
        var material = Scan("namaqualand_boulder_03", 0.6f, 0.8f);
        holder.AddChild(new MeshInstance3D
        {
            Mesh = mesh, MaterialOverride = material, Scale = scale, Rotation = new Vector3(0, Range(0, Mathf.Tau), 0),
            Position = at - new Vector3(0, box.Position.Y * scale.Y + height * 0.08f, 0),
        });
    }

    private (Color, float) Temple(Node3D holder)
    {
        var stone = Scan("namaqualand_boulder_02", 0.5f, 1);
        var column = new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.75f, Height = 7, RadialSegments = 10 };
        for (int i = 0; i < 8; i++)
        {
            var way = Vector2.FromAngle(i * Mathf.Tau / 8 + 0.39f) * 6.5f;
            bool broken = i is 2 or 5;
            Put(holder, column, stone, new Vector3(way.X, broken ? 1.4f : 3.3f, way.Y), scale: new Vector3(1, broken ? 0.4f : 1, 1));
            if (i is 0 or 3 or 6)
            {
                var next = Vector2.FromAngle((i + 1) * Mathf.Tau / 8 + 0.39f) * 6.5f;
                var middle = (way + next) / 2;
                Put(holder, new BoxMesh { Size = new Vector3(way.DistanceTo(next) + 1.2f, 0.9f, 1.3f) }, stone, new Vector3(middle.X, 7.2f, middle.Y), new Vector3(0, -(next - way).Angle(), 0));
            }
        }
        Put(holder, new CylinderMesh { TopRadius = 3, BottomRadius = 4, Height = 1.2f, RadialSegments = 8 }, stone, new Vector3(0, 0.4f, 0));
        var light = new Color("ffd37a");
        Put(holder, new SphereMesh { Radius = 0.8f, Height = 1.6f }, Glowing(light, 3), new Vector3(0, 3.4f, 0));
        return (light, 5);
    }

    private (Color, float) OldNest(Node3D holder)
    {
        var bone = new StandardMaterial3D { AlbedoColor = new Color("8f8068"), Roughness = 0.9f };
        var ribs = new HullBuilder();
        for (int i = 0; i < 5; i++)
        {
            float z = -6 + i * 3, tall = 8 - Mathf.Abs(i - 2) * 1.3f;
            foreach (float side in (float[])[-1, 1])
                ribs.Cable(HullBuilder.Paint.Metal, 0.35f, new Vector3(side * 5, -0.3f, z), new Vector3(side * 5.6f, tall * 0.5f, z), new Vector3(side * 3.6f, tall * 0.9f, z), new Vector3(side * 0.8f, tall, z + 0.6f));
        }
        ribs.Cable(HullBuilder.Paint.Metal, 0.6f, new Vector3(0, 0.3f, 9), new Vector3(0, 2.2f, 4), new Vector3(0, 1.4f, -3), new Vector3(0, 3, -8));
        Put(holder, ribs.Build(), bone, Vector3.Zero);
        var light = new Color("9fe05a");
        for (int i = 0; i < 6; i++)
            Put(holder, new SphereMesh { Radius = 0.5f, Height = 1.4f }, Glowing(light, 0.9f), new Vector3(Range(-3, 3), 0.5f, Range(-4, 4)));
        return (light, 2.5f);
    }

    private (Color, float) Hull(Node3D holder)
    {
        var ship = new HullBuilder();
        // Fuselagem cravada de bico no chão, com a cauda no ar.
        Vector3[] Ring(float y, float wide, float deep) => [new(-wide, y, -deep * 0.5f), new(-wide * 0.5f, y, -deep), new(wide * 0.5f, y, -deep), new(wide, y, -deep * 0.5f), new(wide, y, deep * 0.5f), new(wide * 0.5f, y, deep), new(-wide * 0.5f, y, deep), new(-wide, y, deep * 0.5f)];
        ship.Hull(HullBuilder.Paint.Armor, 0.2f, [.. Ring(-1, 1.2f, 1), .. Ring(8, 4, 3.2f)]);
        ship.Hull(HullBuilder.Paint.Steel, 0.2f, [.. Ring(8.3f, 4, 3.2f), .. Ring(17, 3, 2.6f)]);
        ship.Hull(HullBuilder.Paint.Armor, 0.2f, [.. Ring(17.3f, 3, 2.6f), .. Ring(21, 2, 1.8f)]);
        foreach (float side in (float[])[-1, 1])
            ship.Hull(HullBuilder.Paint.Metal, 0.1f, new Vector3(side * 3, 10, -0.3f), new Vector3(side * 3, 10, 0.3f), new Vector3(side * 10, 18, -0.2f), new Vector3(side * 10, 18, 0.2f), new Vector3(side * 2.8f, 18, -0.3f), new Vector3(side * 2.8f, 18, 0.3f));
        for (int i = 0; i < 5; i++) ship.Cable(HullBuilder.Paint.Metal, 0.12f, new Vector3(Range(-2, 2), 20.8f, Range(-1, 1)), new Vector3(Range(-4, 4), 23, Range(-3, 3)), new Vector3(Range(-5, 5), Range(20, 25), Range(-3, 3)));
        ship.Rod(HullBuilder.Paint.Ember, new Vector3(0, 9, 3.2f), new Vector3(0, 12, 3), 0.6f, 0.4f, 8);
        Put(holder, ship.Build(), _neutral.Structure, Vector3.Zero, new Vector3(-0.16f, 0.5f, 0.32f));
        for (int i = 0; i < 9; i++) Plate(holder, Vector2.FromAngle(i * 0.7f) * Range(6, 10), Range(1.2f, 2.6f));
        return (new Color("ff8a35"), 9);
    }

    /// <summary>Um pedaço de chapa caído.</summary>
    private void Plate(Node3D holder, Vector2 at, float size)
    {
        var plate = new HullBuilder();
        plate.Hull(_random.Next(2) == 0 ? HullBuilder.Paint.Armor : HullBuilder.Paint.Steel, 0.08f,
            [.. new[] { -0.12f, 0.12f }.SelectMany(y => new[] { new Vector3(-size, y, -size * 0.5f), new Vector3(size * Range(0.4f, 1), y, -size * 0.7f), new Vector3(size, y, size * 0.4f), new Vector3(-size * 0.4f, y, size * Range(0.5f, 1)) })]);
        Put(holder, plate.Build(), Rust(new Color("8b9096")), new Vector3(at.X, size * 0.25f, at.Y), new Vector3(Range(-0.6f, 0.6f), Range(0, Mathf.Tau), Range(-0.6f, 0.6f)));
    }

    private (Color, float) Derrick(Node3D holder)
    {
        var tower = new HullBuilder();
        const float tall = 30;
        Vector3 Leg(int i, float t) => new((i is 0 or 3 ? -1 : 1) * Mathf.Lerp(5, 1.4f, t), t * tall, (i < 2 ? -1 : 1) * Mathf.Lerp(5, 1.4f, t));
        for (int i = 0; i < 4; i++)
        {
            tower.Rod(HullBuilder.Paint.Steel, Leg(i, 0), Leg(i, 1), 0.35f, 0.22f, 8);
            for (int level = 0; level < 6; level++)
            {
                tower.Rod(HullBuilder.Paint.Metal, Leg(i, level / 6f), Leg((i + 1) % 4, (level + 1) / 6f), 0.1f, 0.1f, 6);
                tower.Rod(HullBuilder.Paint.Metal, Leg(i, (level + 1) / 6f), Leg((i + 1) % 4, (level + 1) / 6f), 0.12f, 0.12f, 6);
            }
        }
        tower.Rod(HullBuilder.Paint.Armor, new Vector3(0, tall - 0.5f, 0), new Vector3(0, tall + 2, 0), 2, 1.2f, 10);
        tower.Rod(HullBuilder.Paint.Metal, Vector3.Zero, new Vector3(0, tall, 0), 0.3f, 0.3f, 8);
        tower.Rod(HullBuilder.Paint.Ember, new Vector3(0, tall + 2, 0), new Vector3(0, tall + 2.8f, 0), 0.5f, 0.5f, 8);
        Put(holder, tower.Build(), _neutral.Structure, Vector3.Zero);
        return (new Color("ffb13c"), 6);
    }

    private (Color, float) ScrapYard(Node3D holder)
    {
        for (int i = 0; i < 34; i++) Plate(holder, Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(0, 8), Range(0.8f, 2.4f));
        for (int i = 0; i < 14; i++)
        {
            var at = Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(2, 9);
            Put(holder, Model($"modular_industrial_pipes_01_pipe0{_random.Next(1, 9)}"), Rust(new Color("6f6359")), new Vector3(at.X, Range(0.1f, 1.6f), at.Y),
                new Vector3(Range(-1.5f, 1.5f), Range(0, Mathf.Tau), Range(-1.5f, 1.5f)), Vector3.One * Range(1.6f, 2.6f));
        }
        var crane = new HullBuilder();
        crane.Rod(HullBuilder.Paint.Steel, new Vector3(-3, 0, 0), new Vector3(-3, 11, 0), 0.6f, 0.45f, 8);
        crane.Rod(HullBuilder.Paint.Steel, new Vector3(-3, 10.6f, 0), new Vector3(6, 12, 0), 0.4f, 0.25f, 8);
        crane.Cable(HullBuilder.Paint.Metal, 0.08f, new Vector3(6, 12, 0), new Vector3(6.2f, 8, 0.2f), new Vector3(6, 4.5f, 0));
        Put(holder, crane.Build(), _neutral.Structure, Vector3.Zero);
        return (new Color("ffd23c"), 7);
    }

    private (Color, float) Shaft(Node3D holder)
    {
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.Tau / 12;
            Put(holder, Model("concrete_road_barrier"), _neutral.Structure, new Vector3(Mathf.Cos(angle) * 6, 0, Mathf.Sin(angle) * 6), new Vector3(0, -angle + Mathf.Pi / 2, 0), Vector3.One * 1.3f);
        }
        Put(holder, new CylinderMesh { TopRadius = 4.2f, BottomRadius = 4.2f, Height = 0.3f }, new StandardMaterial3D { AlbedoColor = new Color("050403"), Roughness = 1 }, new Vector3(0, 0.15f, 0));
        var winch = new HullBuilder();
        foreach (float side in (float[])[-1, 1])
            foreach (float z in (float[])[-1, 1])
                winch.Rod(HullBuilder.Paint.Steel, new Vector3(side * 5, 0, z * 2.5f), new Vector3(side * 0.8f, 10, 0), 0.3f, 0.22f, 8);
        winch.Rod(HullBuilder.Paint.Metal, new Vector3(-1.4f, 10, 0), new Vector3(1.4f, 10, 0), 1.3f, 1.3f, 14);
        winch.Cable(HullBuilder.Paint.Metal, 0.1f, new Vector3(0, 9, 1.2f), new Vector3(0, 0, 1.2f));
        winch.Rod(HullBuilder.Paint.Glow, new Vector3(-0.3f, 11.6f, 0), new Vector3(0.3f, 11.6f, 0), 0.3f, 0.3f, 8);
        Put(holder, winch.Build(), _neutral.Structure, Vector3.Zero);
        return (new Color("ffe08a"), 8);
    }

    private (Color, float) Sanctuary(Node3D holder)
    {
        for (int i = 0; i < 6; i++)
        {
            var way = Vector2.FromAngle(i * Mathf.Tau / 6) * 6.5f;
            Standing(holder, new Vector3(way.X, 0, way.Y), 2.2f, Range(6, 9), 0.8f);
        }
        var light = new Color("43e0f0");
        Put(holder, new TorusMesh { InnerRadius = 2.6f, OuterRadius = 3 }, Glowing(light, 2.6f), new Vector3(0, 6, 0), new Vector3(0.35f, 0, 0.2f));
        Put(holder, new TorusMesh { InnerRadius = 1.3f, OuterRadius = 1.55f }, Glowing(light, 2.6f), new Vector3(0, 6, 0), new Vector3(-0.8f, 0, 0.5f));
        Put(holder, new SphereMesh { Radius = 0.6f, Height = 1.2f }, Glowing(light, 4), new Vector3(0, 6, 0));
        return (light, 6);
    }

    private (Color, float) Laboratory(Node3D holder)
    {
        void Ruin(string id, float size, Vector3 at, float yaw, float lean)
        {
            var model = StructureModels.Get(id, size);
            Put(holder, model.Body, _neutral.Structure, at, new Vector3(lean, yaw, lean * 0.6f), Vector3.One * model.Scale);
        }
        Ruin("depot", 10, new Vector3(-2, -0.3f, 0), 0.3f, 0.04f);
        Ruin("generator", 8, new Vector3(6, -0.8f, -2), 1.1f, 0.16f);
        for (int i = 0; i < 7; i++)
            Put(holder, StructureModels.Get("wall", 2).Body, _neutral.Structure, new Vector3(-8 + i * 2.6f, Range(-0.9f, 0), 6 + Range(-0.6f, 0.6f)), new Vector3(Range(-0.3f, 0.3f), Range(-0.3f, 0.3f), Range(-0.25f, 0.25f)));
        for (int i = 0; i < 8; i++) Plate(holder, new Vector2(Range(-8, 8), Range(-7, 7)), Range(0.5f, 1.2f));
        return (new Color("ff4a3a"), 6);
    }

    private (Color, float) Portal(Node3D holder)
    {
        var light = new Color("b58cff");
        var frame = new HullBuilder();
        for (int i = 0; i < 14; i++)
        {
            Vector3 At(int k) => new(Mathf.Cos(k * Mathf.Tau / 14) * 6, 6.6f + Mathf.Sin(k * Mathf.Tau / 14) * 6, 0);
            frame.Rod(i % 2 == 0 ? HullBuilder.Paint.Armor : HullBuilder.Paint.Steel, At(i), At(i + 1), 0.8f, 0.8f, 8);
        }
        foreach (float side in (float[])[-1, 1]) frame.Rod(HullBuilder.Paint.Armor, new Vector3(side * 7, 0, 0), new Vector3(side * 4.4f, 3, 0), 1.3f, 0.8f, 8);
        Put(holder, frame.Build(), _neutral.Structure, Vector3.Zero);
        Put(holder, new TorusMesh { InnerRadius = 4.9f, OuterRadius = 5.2f }, Glowing(light, 3), new Vector3(0, 6.6f, 0), new Vector3(Mathf.Pi / 2, 0, 0));
        var veil = new StandardMaterial3D { AlbedoColor = light with { A = 0.32f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        Put(holder, new CylinderMesh { TopRadius = 5, BottomRadius = 5, Height = 0.05f }, veil, new Vector3(0, 6.6f, 0), new Vector3(Mathf.Pi / 2, 0, 0));
        Put(holder, new CylinderMesh { TopRadius = 7.5f, BottomRadius = 8, Height = 0.4f, RadialSegments = 12 }, Scan("namaqualand_boulder_02", 0.4f, 0.4f), new Vector3(0, 0, 0));
        return (light, 6);
    }
}
