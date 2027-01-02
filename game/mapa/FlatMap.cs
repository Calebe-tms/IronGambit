using System;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// Os mapas em 2D: o que há em cada lugar, pintado visto de cima e deitado no chão, sem arte.
/// A mesma pintura do território serve ao chão e ao minimapa.
/// </summary>
public sealed partial class FlatMap : MeshInstance3D
{
    private static readonly Color Outside = new("241c17"), Rock = new("4a3425"), Floor = new("8f6c46");

    private ImageTexture? _fog;

    /// <param name="half">Meio lado, em metros, do quadrado que a pintura cobre.</param>
    private FlatMap(Image paint, float half)
    {
        paint.GenerateMipmaps();
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/mapa/flat.gdshader") };
        material.SetShaderParameter("half_size", half);
        material.SetShaderParameter("paint", ImageTexture.CreateFromImage(paint));
        Mesh = new PlaneMesh { Size = Vector2.One * (half * 2 + 600) };
        MaterialOverride = material;
    }

    /// <summary>A bancada de teste: chão liso, sem nada.</summary>
    public static MapDef Bench => new("Campo de teste", 34, 24, []);

    public static void AddBench(Node parent)
    {
        World.AddLighting(parent);
        parent.AddChild(new Ground(34));
    }

    /// <summary>O chão do território, com a névoa por cima.</summary>
    public static FlatMap Of(Territory land, Territory.Point hive) => new(Paint(land, hive), Territory.Half);

    /// <summary>Escurece o que o herói não vê, na grade de <see cref="Explore.Fog"/>.</summary>
    public void SetFog(System.Collections.Generic.IReadOnlyList<byte> fog)
    {
        var bytes = new byte[fog.Count * 4];
        for (int i = 0; i < fog.Count; i++) bytes[i * 4 + 3] = fog[i] switch { Explore.Unseen => 255, Explore.Explored => 120, _ => 0 };
        var image = Image.CreateFromData(Explore.FogSize, Explore.FogSize, false, Image.Format.Rgba8, bytes);
        if (_fog != null)
        {
            _fog.Update(image);
            return;
        }
        ((ShaderMaterial)MaterialOverride).SetShaderParameter("fog", _fog = ImageTexture.CreateFromImage(image));
    }

    /// <summary>O território visto de cima, um ponto por célula. Sem a colmeia, quando quem desenha a marca por conta própria.</summary>
    public static Image Paint(Territory land, Territory.Point? hive = null)
    {
        const int size = Territory.Size;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgb8);
        for (int cell = 0; cell < size * size; cell++)
        {
            var p = Territory.Center(cell);
            float depth = land.Depth(p);
            var color = !land.Inside(p) ? Outside : depth > 0 ? Rock.Darkened(Mathf.Min(0.35f, depth * 0.03f)) : Floor;
            if (depth == 0)
                foreach (var patch in land.Patches)
                {
                    float weight = 1 - Mathf.SmoothStep(patch.Radius * 0.3f, patch.Radius * 1.2f, (p - patch.At).Length);
                    var tone = patch.Kind switch { "naves" => new Color("5f7482"), "mina" => new Color("b08a3a"), "ruinas" => new Color("a8553a"), _ => new Color("6e5540") };
                    color = color.Lerp(tone, weight * 0.55f);
                }
            image.SetPixel(cell % size, cell / size, color);
        }
        const float half = Territory.Half, scale = 1 / Territory.Cell;
        foreach (var path in land.Paths)
            for (int i = 1; i < path.Points.Length; i++)
            {
                Vec2 a = path.Points[i - 1], d = path.Points[i] - a;
                int steps = Math.Max(1, (int)(d.Length / 2));
                for (int s = 0; s <= steps; s++)
                    Disc(image, a + d * (s / (float)steps), path.Width / 4, path.IsRoad ? new Color("c9ad80") : new Color("ab8c62"), half, scale);
            }
        foreach (var wall in land.Walls) Disc(image, wall.At, 2, new Color("b9b2a4"), half, scale);
        foreach (var b in land.Buildings) Square(b.At, b.Size, new Color("6f7c8a"));
        foreach (var cargo in land.Cargo) Square(cargo, 5, new Color("b08a3a"));
        foreach (var place in land.Places) Square(Territory.LandmarkAt(place), 16, new Color("3a8f9c"));
        foreach (var spawner in land.Spawners) Disc(image, spawner.At, 14, new Color("a8321f"), half, scale);
        if (hive != null) Disc(image, hive.At, 20, new Color("8a37b8"), half, scale);
        return image;

        void Square(Vec2 at, float side, Color color) => image.FillRect(new Rect2I(
            (int)((at.X - side / 2 + half) * scale), (int)((at.Y - side / 2 + half) * scale), (int)(side * scale), (int)(side * scale)), color);
    }

    private static void Disc(Image image, Vec2 at, float radius, Color color, float half, float scale)
    {
        float x = (at.X + half) * scale, y = (at.Y + half) * scale, r = radius * scale;
        for (int row = Math.Max(0, (int)(y - r)); row <= Math.Min(image.GetHeight() - 1, (int)(y + r)); row++)
            for (int column = Math.Max(0, (int)(x - r)); column <= Math.Min(image.GetWidth() - 1, (int)(x + r)); column++)
                if ((column + 0.5f - x) * (column + 0.5f - x) + (row + 0.5f - y) * (row + 0.5f - y) <= r * r) image.SetPixel(column, row, color);
    }
}
