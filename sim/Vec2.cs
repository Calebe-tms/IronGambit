namespace IronGambit.Sim;

/// <summary>Só usa + - * / e raiz quadrada, para manter a simulação determinística.</summary>
public readonly record struct Vec2(float X, float Y)
{
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, float s) => new(a.X * s, a.Y * s);
    public float LengthSquared => X * X + Y * Y;
    public float Length => MathF.Sqrt(LengthSquared);
    public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;
}
