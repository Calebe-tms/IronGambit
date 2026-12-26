using System;
using Godot;
using IronGambit.Sim;
using static IronGambit.HullBuilder;

namespace IronGambit;

/// <summary>
/// Vila em escala real (1 unidade = 1 m; medidas em ESTILO.md). No cerco, cada obstáculo do mapa vira uma construção
/// que cabe no círculo que a simulação usa; o resto é decoração fora da área de jogo.
/// </summary>
public partial class Village : Node3D
{
    private const float Floor = 3, DoorWidth = 1.1f, DoorHeight = 2.2f;

    // Um HullBuilder por material: a vila inteira custa poucas chamadas de desenho.
    private readonly HullBuilder _stone = new(), _plaster = new(), _roof = new(), _wood = new(), _glass = new(),
        _metal = new(), _sacks = new();

    private readonly MapDef? _map;

    /// <summary>Sem mapa, é a praça da arena, com o meio livre.</summary>
    public Village(MapDef? map = null) => _map = map;

    /// <summary>Quarteirões, igrejas e postes em volta do mapa.</summary>
    public bool Surroundings { get; init; } = true;
    /// <summary>Materiais gastos, com sujeira e musgo, iguais aos da base.</summary>
    public bool Weathered { get; init; }

    public override void _Ready()
    {
        if (_map is null) BuildSquare();
        else BuildTown(_map);

        if (Weathered)
        {
            Add(_metal, Fortress.Masonry("green_metal_rust", new Color("4a4a46"), 0.5f, Vector2.Zero, 0, metal: 0.6f));
            Add(_sacks, Fortress.Masonry("gravelly_sand", new Color("8d8467"), 0.9f, Vector2.Zero, 0));
            Add(_stone, Fortress.Masonry("rock_face_03", new Color("7d7a6f"), 0.32f, new Vector2(0.9f, 0.45f), 0.6f));
            Add(_plaster, Fortress.Masonry("gravelly_sand", new Color("9d9684"), 0.3f, Vector2.Zero, 0));
            Add(_roof, Fortress.Masonry("rock_boulder_dry", new Color("525a62"), 0.4f, new Vector2(0.45f, 0.35f), 0.7f));
            Add(_wood, Fortress.Masonry("rock_boulder_dry", new Color("4a3422"), 0.7f, new Vector2(3, 0.22f), 0.8f));
            Add(_glass, new StandardMaterial3D { AlbedoColor = new Color("10151a"), Roughness = 0.2f });
            return;
        }
        Add(_metal, new StandardMaterial3D { AlbedoColor = new Color("1d2022"), Metallic = 0.6f, Roughness = 0.6f });
        Add(_sacks, Surface("gravelly_sand", new Color("8d8467"), 0.9f));
        Add(_stone, Surface("rock_face_03", new Color("9a988f"), 0.35f));
        Add(_plaster, Surface("gravelly_sand", new Color("b9b4a4"), 0.3f));
        Add(_roof, Surface("rock_boulder_dry", new Color("4a525c"), 0.5f));
        Add(_wood, new StandardMaterial3D { AlbedoColor = new Color("2b1c12"), Roughness = 0.95f, MetallicSpecular = 0.15f });
        Add(_glass, new StandardMaterial3D { AlbedoColor = new Color("10151a"), Roughness = 0.2f });
    }

    private void BuildTown(MapDef map)
    {
        foreach (var o in map.Obstacles)
        {
            var at = new Vector2(o.X, o.Y);
            if (o.Kind == ObstacleKind.Building) Block(at, o.Radius);
            else if (o.Kind == ObstacleKind.Rubble) Rubble(at, o.Radius);
            else if (o.Kind == ObstacleKind.Fountain) Fountain(at, o.Radius);
        }

        if (!Surroundings) return;
        // Quarteirões em volta, em duas linhas.
        for (int line = 0; line < 2; line++)
        {
            float north = map.HalfY + 10 + line * 15, side = map.HalfX + 11 + line * 15;
            int i = line;
            for (float x = -map.HalfX - 8; x <= map.HalfX + 8; x += 13.5f, i++)
                foreach (int s in (int[])[-1, 1])
                    House(new Vector2(x, s * north), 9 + i % 3, 7 + i % 2, 1 + (i + s + 1) % 3, s < 0 ? 0 : 180);
            for (float z = -map.HalfY + 4; z <= map.HalfY - 4; z += 13, i++)
                foreach (int s in (int[])[-1, 1])
                    House(new Vector2(s * side, z), 9 + i % 3, 7 + i % 2, 1 + (i + s + 1) % 3, -s * 90);
        }
        foreach (int s in (int[])[-1, 1])
        {
            Church(new Vector2(s * 24, -map.HalfY - 40));
            Tower(new Vector2(s * (map.HalfX + 8), s * (map.HalfY + 10)), 5, 17);
            for (float x = -map.HalfX + 6; x < map.HalfX; x += 18) Lamp(new Vector2(x, s * (map.HalfY + 2)));
        }
    }

    /// <summary>Casa ou torre que cabe num círculo do raio dado.</summary>
    private void Block(Vector2 at, float radius)
    {
        // Só ao norte: uma torre alta ao sul taparia o centro para a câmera.
        if (radius >= 5.8f && at.Y < 0) Tower(at, radius * 1.3f, 16);
        else if (radius < 3.4f) Tower(at, radius * 1.3f, 10);
        else
        {
            // 0,8 x 0,6 do raio em cada meia medida: os cantos encostam no círculo.
            int floors = radius >= 5.8f ? 3 : radius >= 3.8f ? 2 : 1;
            bool turned = Mathf.Abs(at.X) > 25;
            float degrees = turned ? (at.X < 0 ? 90 : -90) : at.Y < 0 ? 0 : 180;
            House(at, radius * 1.6f, radius * 1.2f, floors, degrees);
        }
    }

    /// <summary>Entulho de um muro caído: blocos soltos dentro do círculo.</summary>
    private void Rubble(Vector2 at, float radius)
    {
        var random = new Random(HashCode.Combine(at.X, at.Y));
        float Next(float min, float max) => min + (max - min) * random.NextSingle();
        for (int i = 0; i < 14; i++)
        {
            float distance = radius * MathF.Sqrt(random.NextSingle()) * 0.8f, angle = Next(0, Mathf.Tau);
            var place = Place(at + Vector2.FromAngle(angle) * distance, Next(0, 180));
            float size = radius * Next(0.15f, 0.3f), height = (radius - distance) * Next(0.35f, 0.7f) + 0.2f;
            Box(_stone, place, new Vector3(-size, 0, -size * 0.7f), new Vector3(size, height, size * 0.7f));
        }
        var beam = Place(at, Next(0, 180));
        _wood.Rod(Paint.Armor, beam * new Vector3(-radius * 0.8f, 0.1f, 0), beam * new Vector3(radius * 0.6f, radius * 0.7f, 0.2f), 0.14f, 0.14f, 6);
    }

    private void Fountain(Vector2 at, float radius)
    {
        var foot = new Vector3(at.X, 0, at.Y);
        _stone.Rod(Paint.Armor, foot, foot + Vector3.Up * 0.7f, radius, radius, 8);
        _glass.Rod(Paint.Armor, foot + Vector3.Up * 0.7f, foot + Vector3.Up * 0.74f, radius * 0.8f, radius * 0.8f, 8);
        _stone.Rod(Paint.Armor, foot, foot + Vector3.Up * 1.9f, 0.28f, 0.18f, 8);
        _stone.Rod(Paint.Armor, foot + Vector3.Up * 1.9f, foot + Vector3.Up * 2.1f, 0.2f, 0.6f, 8);
        Lamp(at + new Vector2(0, 0.01f));
    }

    private void BuildSquare()
    {
        // Fileira norte, atrás do campo para a câmera de batalha.
        House(new Vector2(-30, -31), 9, 7, 2, 4);
        House(new Vector2(-18, -32), 8, 7, 1, -3);
        House(new Vector2(-6, -33), 12, 9, 3, 0);
        Tower(new Vector2(8, -32), 5, 15);
        House(new Vector2(20, -31), 10, 8, 2, -5);
        House(new Vector2(33, -32), 8, 7, 1, 6);
        Wall(new Vector2(-25.5f, -29), new Vector2(-22, -29));
        Wall(new Vector2(12, -29), new Vector2(15, -29));
        Wall(new Vector2(25.5f, -29), new Vector2(29, -30));

        // Laterais, com a frente voltada para o campo.
        House(new Vector2(-44, -16), 10, 8, 2, 90);
        House(new Vector2(-45, 0), 8, 7, 1, 93);
        Tower(new Vector2(-44, 15), 4.5f, 11);
        House(new Vector2(44, -15), 8, 7, 1, -90);
        House(new Vector2(45, 1), 11, 8, 2, -86);
        House(new Vector2(44, 17), 9, 7, 2, -92);
        Wall(new Vector2(-41, -10), new Vector2(-41, -4));
        Wall(new Vector2(41, -9), new Vector2(41, -5));

        // Segunda linha de casas e a igreja: dão profundidade de cidade.
        Church(new Vector2(-18, -48));
        House(new Vector2(-44, -40), 11, 8, 2, 40);
        House(new Vector2(-32, -47), 9, 8, 3, 5);
        House(new Vector2(-1, -47), 10, 8, 2, -4);
        House(new Vector2(12, -46), 8, 7, 2, 3);
        House(new Vector2(25, -48), 13, 9, 3, 0);
        House(new Vector2(43, -40), 10, 8, 2, -38);
        for (int i = 0; i < 4; i++)
        {
            House(new Vector2(-58, -24 + i * 15), 9, 7, 1 + i % 3, 90);
            House(new Vector2(58, -22 + i * 15), 10, 7, 1 + (i + 1) % 3, -90);
        }
        // Ao sul, atrás da câmera inicial: aparecem quando ela gira.
        for (int i = 0; i < 6; i++) House(new Vector2(-38 + i * 15.5f, 42), 9 + i % 2 * 2, 7, 1 + i % 2, 180);

        Monument(new Vector2(14, -27.5f));
        foreach (float x in (float[])[-36, -24, -12, 1, 27, 38]) Lamp(new Vector2(x, -26.5f));
        foreach (float z in (float[])[-20, -7, 8, 21])
        {
            Lamp(new Vector2(-38, z));
            Lamp(new Vector2(38, z + 2));
        }
        Crates(new Vector2(-23, -27.2f), 12);
        Crates(new Vector2(27.5f, -27.5f), -20);
        Crates(new Vector2(-38.8f, 8), 35);
        Crates(new Vector2(39, -12), 70);
        Sandbags(new Vector2(-12, -26.8f), new Vector2(-6, -26.8f));
        Sandbags(new Vector2(3, -26.8f), new Vector2(8, -26.8f));
        Sandbags(new Vector2(37.5f, 6), new Vector2(37.5f, 12));
        Sandbags(new Vector2(-37.5f, -14), new Vector2(-37.5f, -9));
    }

    private void Add(HullBuilder builder, Material material)
    {
        if (!builder.IsEmpty) AddChild(new MeshInstance3D { Mesh = builder.Build(), MaterialOverride = material });
    }

    private static StandardMaterial3D Surface(string file, Color color, float scale) => new()
    {
        AlbedoColor = color, AlbedoTexture = Terrain.Texture($"{file}_diffuse"),
        NormalEnabled = true, NormalTexture = Terrain.Texture($"{file}_nor_gl"),
        Roughness = 0.95f, MetallicSpecular = 0.25f,
        Uv1Triplanar = true, Uv1WorldTriplanar = true, Uv1Scale = Vector3.One * scale,
    };

    /// <summary>Casa de telhado em duas águas. A frente, com a porta, é o lado +Z antes de girar.</summary>
    private void House(Vector2 at, float width, float depth, int floors, float degrees)
    {
        var place = Place(at, degrees);
        float w = width / 2, d = depth / 2, eaves = floors * Floor + 0.2f, ridge = eaves + depth * 0.32f;
        var walls = floors == 1 ? _plaster : floors == 3 ? _stone : _plaster;

        Box(_stone, place, new Vector3(-w - 0.15f, 0, -d - 0.15f), new Vector3(w + 0.15f, 0.6f, d + 0.15f));
        Box(walls, place, new Vector3(-w, 0, -d), new Vector3(w, eaves, d));
        // Empenas: o triângulo de parede sob o telhado.
        Solid(walls, place,
            new(-w, eaves, -d), new(-w, eaves, d), new(-w, ridge, 0),
            new(w, eaves, -d), new(w, eaves, d), new(w, ridge, 0));

        foreach (int side in (int[])[-1, 1])
            RoofSlope(place, w + 0.45f, new Vector2(side * (d + 0.55f), eaves - 0.18f), new Vector2(0, ridge + 0.05f));
        Box(_roof, place, new Vector3(-w - 0.5f, ridge, -0.18f), new Vector3(w + 0.5f, ridge + 0.3f, 0.18f));
        Box(_stone, place, new Vector3(w * 0.45f, eaves, -d * 0.55f), new Vector3(w * 0.45f + 0.8f, ridge + 0.9f, -d * 0.55f + 0.8f));

        // Pedras de canto, que marcam a altura dos pavimentos.
        foreach (int sx in (int[])[-1, 1])
            foreach (int sz in (int[])[-1, 1])
                for (float y = 0.6f; y < eaves - 0.4f; y += 0.8f)
                    Box(_stone, place, new Vector3(sx * w - 0.22f, y, sz * d - 0.22f), new Vector3(sx * w + 0.22f, y + 0.45f, sz * d + 0.22f));

        // Porta e janelas nas duas fachadas compridas.
        foreach (int side in (int[])[-1, 1])
        {
            var face = side > 0 ? place : place * new Transform3D(new Basis(Vector3.Up, Mathf.Pi), Vector3.Zero);
            int bays = Math.Max(2, (int)(width / 2.6f));
            for (int floor = 0; floor < floors; floor++)
                for (int bay = 0; bay < bays; bay++)
                {
                    float x = -w + (bay + 0.5f) * width / bays, y = floor * Floor;
                    if (floor == 0 && side > 0 && bay == bays / 2) Door(face, x, d);
                    else Window(face, x, y + 1.0f, d);
                }
        }
    }

    /// <summary>Nave comprida com a torre do sino na frente.</summary>
    private void Church(Vector2 at)
    {
        House(at, 14, 9, 2, 0);
        Tower(at + new Vector2(9.5f, 1), 5.5f, 18);
    }

    private void Monument(Vector2 at)
    {
        var place = Place(at, 0);
        Box(_stone, place, new Vector3(-1.6f, 0, -1.4f), new Vector3(1.6f, 0.35f, 1.4f));
        Box(_stone, place, new Vector3(-0.9f, 0.35f, -0.9f), new Vector3(0.9f, 1.8f, 0.9f));
        Box(_stone, place, new Vector3(-1.05f, 1.8f, -1.05f), new Vector3(1.05f, 2.05f, 1.05f));
        _stone.Rod(Paint.Armor, place * new Vector3(0, 2.05f, 0), place * new Vector3(0, 5.6f, 0), 0.55f, 0.3f, 4);
        _stone.Rod(Paint.Armor, place * new Vector3(0, 5.6f, 0), place * new Vector3(0, 6.2f, 0), 0.3f, 0.01f, 4);
    }

    private void Lamp(Vector2 at)
    {
        var foot = new Vector3(at.X, 0, at.Y);
        _metal.Rod(Paint.Armor, foot, foot + Vector3.Up * 0.5f, 0.24f, 0.14f, 8);
        _metal.Rod(Paint.Armor, foot + Vector3.Up * 0.5f, foot + Vector3.Up * 3.8f, 0.09f, 0.06f, 6);
        _glass.Rod(Paint.Armor, foot + Vector3.Up * 3.8f, foot + Vector3.Up * 4.3f, 0.18f, 0.27f, 6);
        _metal.Rod(Paint.Armor, foot + Vector3.Up * 4.3f, foot + Vector3.Up * 4.6f, 0.36f, 0.04f, 6);
    }

    private void Crates(Vector2 at, float degrees)
    {
        var place = Place(at, degrees);
        Crate(new Vector3(-0.55f, 0, 0), 1);
        Crate(new Vector3(0.55f, 0, 0.1f), 1);
        Crate(new Vector3(0, 1, 0), 0.8f);
        Vector3 barrel = place * new Vector3(1.6f, 0, 0);
        _wood.Rod(Paint.Armor, barrel, barrel + Vector3.Up * 1.1f, 0.4f, 0.4f, 10);
        _metal.Rod(Paint.Armor, barrel + Vector3.Up * 0.2f, barrel + Vector3.Up * 0.3f, 0.43f, 0.43f, 10);
        _metal.Rod(Paint.Armor, barrel + Vector3.Up * 0.8f, barrel + Vector3.Up * 0.9f, 0.43f, 0.43f, 10);

        void Crate(Vector3 foot, float size)
        {
            float h = size / 2;
            Box(_wood, place, foot + new Vector3(-h, 0, -h), foot + new Vector3(h, size, h));
            foreach (float y in (float[])[0.02f, size - 0.12f])
                Box(_sacks, place, foot + new Vector3(-h - 0.03f, y, -h - 0.03f), foot + new Vector3(h + 0.03f, y + 0.1f, h + 0.03f));
        }
    }

    /// <summary>Barricada de sacos de areia em três fiadas.</summary>
    private void Sandbags(Vector2 from, Vector2 to)
    {
        Vector2 line = to - from;
        var place = Place(from, Mathf.RadToDeg(-line.Angle()));
        for (int row = 0; row < 3; row++)
            for (float x = row * 0.35f; x < line.Length() - row * 0.35f; x += 0.72f)
            {
                float y = row * 0.28f;
                Solid(_sacks, place,
                    new(x + 0.08f, y, -0.24f), new(x + 0.62f, y, -0.24f), new(x + 0.08f, y, 0.24f), new(x + 0.62f, y, 0.24f),
                    new(x, y + 0.15f, -0.32f), new(x + 0.7f, y + 0.15f, -0.32f), new(x, y + 0.15f, 0.32f), new(x + 0.7f, y + 0.15f, 0.32f),
                    new(x + 0.1f, y + 0.31f, -0.2f), new(x + 0.6f, y + 0.31f, -0.2f), new(x + 0.1f, y + 0.31f, 0.2f), new(x + 0.6f, y + 0.31f, 0.2f));
            }
    }

    /// <summary>Uma água do telhado, com as fiadas de telha marcadas.</summary>
    private void RoofSlope(Transform3D place, float halfLength, Vector2 low, Vector2 high)
    {
        // Vector2 aqui é (z, y): o perfil do telhado visto de lado.
        const float thickness = 0.16f, row = 0.55f;
        Slab(low, high, halfLength, thickness);
        float length = low.DistanceTo(high);
        for (float t = 0; t < length - row * 0.5f; t += row)
            Slab(low.MoveToward(high, t), low.MoveToward(high, t + row * 0.45f), halfLength, thickness + 0.06f);

        void Slab(Vector2 from, Vector2 to, float half, float height) => Solid(_roof, place,
            new(-half, from.Y, from.X), new(half, from.Y, from.X), new(-half, to.Y, to.X), new(half, to.Y, to.X),
            new(-half, from.Y + height, from.X), new(half, from.Y + height, from.X),
            new(-half, to.Y + height, to.X), new(half, to.Y + height, to.X));
    }

    /// <summary>Torre de pedra com ameias e telhado em ponta.</summary>
    private void Tower(Vector2 at, float side, float height)
    {
        var place = Place(at, 0);
        float h = side / 2, top = h + 0.5f;
        Box(_stone, place, new Vector3(-h - 0.4f, 0, -h - 0.4f), new Vector3(h + 0.4f, 1.2f, h + 0.4f));
        Box(_stone, place, new Vector3(-h, 0, -h), new Vector3(h, height, h));
        Box(_stone, place, new Vector3(-top, height, -top), new Vector3(top, height + 0.5f, top));

        for (int face = 0; face < 4; face++)
        {
            var turned = place * new Transform3D(new Basis(Vector3.Up, face * Mathf.Pi / 2), Vector3.Zero);
            for (float x = -top; x < top - 0.3f; x += 1.2f)
                Box(_stone, turned, new Vector3(x, height + 0.5f, top - 0.4f), new Vector3(Math.Min(x + 0.7f, top), height + 1.4f, top));
            for (float y = Floor + 1; y < height - 1.5f; y += Floor) Window(turned, 0, y, h);
            if (face == 0) Door(turned, 0, h);
        }

        float basis = h - 0.2f, eaves = height + 0.5f;
        Box(_stone, place, new Vector3(-basis, eaves, -basis), new Vector3(basis, eaves + 2, basis));
        Solid(_roof, place,
            new(-h, eaves + 2, -h), new(h, eaves + 2, -h), new(-h, eaves + 2, h), new(h, eaves + 2, h),
            new(0, eaves + 2 + side * 0.9f, 0));
    }

    private void Wall(Vector2 from, Vector2 to)
    {
        Vector2 line = to - from;
        var place = Place((from + to) / 2, Mathf.RadToDeg(-line.Angle()));
        float half = line.Length() / 2;
        Box(_stone, place, new Vector3(-half, 0, -0.25f), new Vector3(half, 2.3f, 0.25f));
        Box(_stone, place, new Vector3(-half - 0.1f, 2.3f, -0.35f), new Vector3(half + 0.1f, 2.5f, 0.35f));
    }

    private void Door(Transform3D face, float x, float z)
    {
        float w = DoorWidth / 2;
        Box(_stone, face, new Vector3(x - w - 0.18f, 0, z), new Vector3(x + w + 0.18f, DoorHeight + 0.22f, z + 0.17f));
        Box(_wood, face, new Vector3(x - w, 0, z), new Vector3(x + w, DoorHeight, z + 0.21f));
    }

    private void Window(Transform3D face, float x, float y, float z)
    {
        const float w = 0.5f, height = 1.3f;
        Box(_wood, face, new Vector3(x - w - 0.1f, y - 0.1f, z), new Vector3(x + w + 0.1f, y + height + 0.1f, z + 0.08f));
        Box(_glass, face, new Vector3(x - w, y, z), new Vector3(x + w, y + height, z + 0.11f));
        Box(_wood, face, new Vector3(x - 0.04f, y, z), new Vector3(x + 0.04f, y + height, z + 0.14f));
        Box(_stone, face, new Vector3(x - w - 0.2f, y - 0.2f, z), new Vector3(x + w + 0.2f, y - 0.08f, z + 0.25f));
    }

    private static Transform3D Place(Vector2 at, float degrees) =>
        new(new Basis(Vector3.Up, Mathf.DegToRad(degrees)), new Vector3(at.X, 0, at.Y));

    private static void Box(HullBuilder builder, Transform3D place, Vector3 min, Vector3 max) => Solid(builder, place,
        new(min.X, min.Y, min.Z), new(max.X, min.Y, min.Z), new(min.X, max.Y, min.Z), new(max.X, max.Y, min.Z),
        new(min.X, min.Y, max.Z), new(max.X, min.Y, max.Z), new(min.X, max.Y, max.Z), new(max.X, max.Y, max.Z));

    private static void Solid(HullBuilder builder, Transform3D place, params Vector3[] points)
    {
        for (int i = 0; i < points.Length; i++) points[i] = place * points[i];
        builder.Hull(Paint.Armor, 0.015f, points);
    }
}
