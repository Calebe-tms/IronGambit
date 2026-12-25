using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>Monta malhas facetadas somando peças convexas, como as chapas de um robô.</summary>
public sealed class HullBuilder
{
    public enum Paint { Armor, Metal, Glow }

    private const float TextureSize = 1.6f; // metros cobertos por uma repetição da textura
    private const float Epsilon = 0.0005f;

    private readonly List<Vector3> _vertices = [], _normals = [];
    private readonly List<float> _tangents = [];
    private readonly List<Vector2> _uvs = [], _edges = [];
    private readonly List<Color> _colors = [];

    /// <summary>Menor peça convexa que contém os pontos.</summary>
    public HullBuilder Hull(Paint paint, params Vector3[] points)
    {
        points = [.. points.Distinct()];
        var faces = new List<HashSet<Vector3>>();
        for (int a = 0; a < points.Length; a++)
            for (int b = a + 1; b < points.Length; b++)
                for (int c = b + 1; c < points.Length; c++)
                {
                    Vector3 cross = (points[b] - points[a]).Cross(points[c] - points[a]);
                    if (cross.LengthSquared() < 1e-10f) continue;
                    var normal = cross.Normalized();
                    var plane = new Plane(normal, normal.Dot(points[a]));
                    if (points.Any(p => plane.DistanceTo(p) > Epsilon)) plane = new Plane(-plane.Normal, -plane.D);
                    if (points.Any(p => plane.DistanceTo(p) > Epsilon)) continue;
                    HashSet<Vector3> corners = [.. points.Where(p => Mathf.Abs(plane.DistanceTo(p)) <= Epsilon)];
                    // Compara os cantos, não a direção: chapas vizinhas podem ser quase paralelas.
                    if (faces.Any(corners.IsSubsetOf)) continue;
                    faces.Add(corners);
                    AddFace(paint, plane, [.. corners]);
                }
        return this;
    }

    /// <summary>Como <see cref="Hull"/>, repetindo cada ponto do outro lado do plano X = 0.</summary>
    public HullBuilder Symmetric(Paint paint, params Vector3[] points) =>
        Hull(paint, [.. points, .. points.Select(p => p with { X = -p.X })]);

    /// <summary>Chapa com o contorno dado em XY, espessura em Z e bordas chanfradas.</summary>
    public HullBuilder Slab(Paint paint, float halfWidth, float chamfer, params Vector2[] outline)
    {
        Vector2 center = outline.Aggregate(Vector2.Zero, (sum, p) => sum + p) / outline.Length;
        var points = new List<Vector3>();
        foreach (var p in outline)
        {
            Vector2 inner = p.MoveToward(center, chamfer);
            foreach (float side in (float[])[-1, 1])
            {
                points.Add(new Vector3(p.X, p.Y, side * (halfWidth - chamfer)));
                points.Add(new Vector3(inner.X, inner.Y, side * halfWidth));
            }
        }
        return Hull(paint, [.. points]);
    }

    /// <summary>Cilindro ou cone facetado entre dois pontos.</summary>
    public HullBuilder Rod(Paint paint, Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides = 10)
    {
        Vector3 axis = (to - from).Normalized();
        Vector3 u = axis.Cross(Mathf.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(), v = axis.Cross(u);
        var points = new List<Vector3>();
        for (int i = 0; i < sides; i++)
        {
            var (sin, cos) = MathF.SinCos(Mathf.Tau * (i + 0.5f) / sides);
            Vector3 dir = u * cos + v * sin;
            points.Add(from + dir * fromRadius);
            points.Add(to + dir * toRadius);
        }
        return Hull(paint, [.. points]);
    }

    private void AddFace(Paint paint, Plane plane, Vector3[] corners)
    {
        Vector3 n = plane.Normal;
        Vector3 center = corners.Aggregate(Vector3.Zero, (sum, p) => sum + p) / corners.Length;
        Vector3 u = (Mathf.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up.Cross(n)).Slide(n).Normalized(), v = n.Cross(u);
        // Sentido horário visto de fora, como o Godot espera.
        var ring = corners.OrderByDescending(p => Mathf.Atan2((p - center).Dot(v), (p - center).Dot(u))).ToArray();
        var color = new Color(paint == Paint.Armor ? 1 : 0, paint == Paint.Glow ? 1 : 0, 0);
        for (int i = 0; i < ring.Length; i++)
        {
            Vector3 a = ring[i], b = ring[(i + 1) % ring.Length];
            float depth = (center - a).Cross((b - a).Normalized()).Length();
            Add(center, depth);
            Add(a, 0);
            Add(b, 0);

            // UV2: distância até a borda da chapa e a maior distância possível nela.
            void Add(Vector3 p, float edge)
            {
                _vertices.Add(p);
                _normals.Add(n);
                _tangents.AddRange([u.X, u.Y, u.Z, 1]);
                _uvs.Add(new Vector2(p.Dot(u), -p.Dot(v)) / TextureSize);
                _edges.Add(new Vector2(edge, depth));
                _colors.Add(color);
            }
        }
    }

    public ArrayMesh Build()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Tangent] = _tangents.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = _edges.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
