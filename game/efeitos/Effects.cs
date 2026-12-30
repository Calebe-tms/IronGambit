using System;
using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>Todos os efeitos de combate. Puramente visual: não afeta a simulação.</summary>
public partial class Effects : Node3D
{
    /// <summary>Poeira que os passos e as explosões levantam: a cor do chão.</summary>
    public Color Sand { get; init; } = new(0.62f, 0.45f, 0.29f);
    private static readonly Color Soot = new(0.07f, 0.06f, 0.055f);
    private static readonly Color Metal = new("3a3d42");

    private sealed class Smolder { public Vector3 Position; public float Left, Next; }
    /// <summary>Estilhaço em chamas que voa deixando um rastro.</summary>
    private sealed class Ember { public Vector3 Position, Velocity; public float Left, Trail; }
    private sealed class Flash { public required OmniLight3D Light; public float Energy, Age = 1, Life = 1; }

    /// <summary>0 pausa; 2 dobra a velocidade.</summary>
    public float Speed { get; set; } = 1;

    private readonly Random _random = new(1);
    private readonly Camera3D _camera;
    private readonly ParticleLayer _scorch, _wave, _smoke, _fire, _sparks;
    private readonly DebrisLayer _debris = new();
    private readonly List<Smolder> _smolders = [];
    private readonly List<Ember> _embers = [];
    private readonly Flash[] _flashes = new Flash[8];
    private int _nextFlash;

    public Effects(Camera3D camera)
    {
        _camera = camera;
        var puff = PuffTexture();
        var dot = DotTexture();
        _scorch = new ParticleLayer(300, ParticleShape.Ground, ShaderFor("mix", CraterTexture(), 0, -10));
        _wave = new ParticleLayer(60, ParticleShape.Ground, ShaderFor("add", RingTexture(), 0.5f, -5));
        _smoke = new ParticleLayer(3000, ParticleShape.Billboard, ShaderFor("mix", puff, 0.8f, 0, erosion: 0.6f));
        _fire = new ParticleLayer(2000, ParticleShape.Billboard, ShaderFor("add", puff, 0.4f, 1, erosion: 0.7f, core: 0.25f));
        _sparks = new ParticleLayer(3000, ParticleShape.Streak, ShaderFor("add", dot, 0, 2));
        foreach (Node node in (Node[])[_debris, _scorch, _wave, _smoke, _fire, _sparks]) AddChild(node);
        for (int i = 0; i < _flashes.Length; i++)
        {
            var light = new OmniLight3D { LightColor = new Color("ff9a4a"), Visible = false };
            AddChild(light);
            _flashes[i] = new Flash { Light = light };
        }
    }

    public void Clear()
    {
        _debris.Clear();
        _smolders.Clear();
        _embers.Clear();
        foreach (var layer in Layers) layer.Clear();
        foreach (var f in _flashes) f.Age = f.Life;
    }

    private ParticleLayer[] Layers => [_scorch, _wave, _smoke, _fire, _sparks];

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.1f) * Speed;
        foreach (var s in _smolders)
        {
            s.Left -= dt;
            s.Next -= dt;
            if (s.Next > 0 || s.Left <= 0) continue;
            s.Next = 0.09f;
            Smoke(s.Position + Scatter(0.7f), new Vector3(0.7f, Range(1.8f, 2.8f), 0.3f), 0.7f, 3.4f, 3.2f, Soot, 0.5f, 0.2f);
            if (_random.Next(2) == 0) Fire(s.Position + Scatter(0.6f), Vector3.Up * Range(1, 2.2f), 0.9f, 0.3f, 0.5f, 1.6f);
        }
        _smolders.RemoveAll(s => s.Left <= 0);
        UpdateEmbers(dt);
        foreach (var f in _flashes)
        {
            f.Age += dt;
            float t = f.Age / f.Life;
            f.Light.Visible = t < 1;
            f.Light.LightEnergy = f.Energy * Mathf.Max(0, 1 - t) * Mathf.Max(0, 1 - t);
        }
        _debris.Update(dt);
        Basis view = _camera.GlobalBasis;
        foreach (var layer in Layers) layer.Update(dt, view);
    }

    public void MuzzleFlash(Vector3 position, Vector3 direction, Color tint, bool heavy)
    {
        float s = heavy ? 1.9f : 0.42f;
        Fire(position + direction * s * 0.25f, direction * 2, s, s * 0.6f, heavy ? 0.1f : 0.06f, 3, tint);
        // Língua de fogo na direção do tiro.
        Streak(position, direction * (heavy ? 22 : 9), s * 0.3f, heavy ? 0.09f : 0.05f, tint * 4);
        if (!heavy) return;
        Streak(position, (direction + Vector3.Up * 0.5f).Normalized() * 9, 0.22f, 0.07f, tint * 3);
        Streak(position, (direction - Vector3.Up * 0.5f).Normalized() * 9, 0.22f, 0.07f, tint * 3);
        Light(position, 6, 9, 0.12f);
        for (int i = 0; i < 9; i++) Spark(position, direction * Range(6, 16) + Scatter(3), 0.07f, Range(0.1f, 0.25f));
        for (int i = 0; i < 6; i++)
            Smoke(position, direction * Range(1, 6) + Scatter(1), 0.4f, 1.6f, Range(0.5f, 1.0f), new Color(0.45f, 0.4f, 0.35f), 0.35f, 2.5f);
    }

    public void ShellTrail(Vector3 position)
    {
        Fire(position, Scatter(0.4f), 0.7f, 0.2f, 0.16f, 2);
        Smoke(position + Scatter(0.08f), Scatter(0.3f), 0.25f, 0.8f, 0.6f, new Color(0.35f, 0.31f, 0.28f), 0.35f, 1);
    }

    /// <summary>Disparo da mão-míssil: clarão ácido e um sopro para trás.</summary>
    public void MissileLaunch(Vector3 position, Vector3 direction, Color glow)
    {
        Fire(position, direction, 0.7f, 0.35f, 0.12f, 2.2f, glow);
        Light(position, 3, 5, 0.18f);
        for (int i = 0; i < 6; i++)
            Smoke(position, -direction * Range(0.5f, 2.5f) + Scatter(0.8f), 0.15f, 0.6f, Range(0.35f, 0.7f), new Color(0.6f, 0.62f, 0.55f), 0.4f, 3);
    }

    /// <summary>Rastro do míssil: chama ácida curta e um fio de fumaça que fica desenhando a curva.</summary>
    public void MissileTrail(Vector3 position, Color glow)
    {
        Fire(position, Scatter(0.15f), 0.3f, 0.08f, 0.14f, 2.4f, glow);
        Smoke(position, Scatter(0.12f) + Vector3.Up * 0.1f, 0.13f, 0.42f, 0.9f, new Color(0.72f, 0.74f, 0.68f), 0.42f, 1);
    }

    /// <summary>A barreira do som se rompe: disco de vapor em volta do corpo, anel no chão e poeira para os lados.</summary>
    public void SonicBoom(Vector3 position, Vector3 direction)
    {
        Vector3 center = position + Vector3.Up * 1.4f, side = direction.Cross(Vector3.Up).Normalized();
        for (int i = 0; i < 26; i++)
        {
            float angle = i / 26f * Mathf.Tau;
            Vector3 way = side * Mathf.Cos(angle) + Vector3.Up * Mathf.Sin(angle);
            Smoke(center + way * 0.7f, way * Range(7, 9) - direction * 2, 0.35f, 1.3f, Range(0.3f, 0.5f), new Color(0.93f, 0.95f, 0.97f), 0.42f, 3.5f);
        }
        for (int i = 0; i < 16; i++)
            Smoke(position + Vector3.Up * 0.2f, Flat(Range(0, Mathf.Tau)) * Range(3, 7) - direction * 3, 0.6f, 2.4f, Range(0.6f, 1.2f), Sand, 0.45f, 2.5f);
        Wave(position, 9, 0.35f, new Color(0.8f, 0.85f, 0.9f));
    }

    /// <summary>O ar que sai dos jatos na investida e a poeira que ele levanta.</summary>
    public void JetTrail(Vector3 position, Vector3 direction)
    {
        Smoke(position, -direction * 3 + Scatter(0.5f), 0.22f, 0.9f, Range(0.3f, 0.55f), new Color(0.92f, 0.93f, 0.95f), 0.4f, 2);
        Smoke(position with { Y = 0.2f }, Scatter(1.4f) + Vector3.Up * 0.5f, 0.5f, 1.9f, Range(0.6f, 1.1f), Sand, 0.42f, 2);
    }

    /// <summary>Ar e areia correndo para as bocas dos jatos enquanto ele enche.</summary>
    public void Inhale(Vector3 mouth, Vector3 direction)
    {
        Vector3 from = mouth + direction * Range(0.9f, 1.8f) + Scatter(0.7f);
        Smoke(from, (mouth - from) * 4.5f, 0.16f, 0.04f, 0.22f, new Color(0.85f, 0.83f, 0.78f), 0.35f, 0);
    }

    public void MissileHit(Vector3 position, Color glow)
    {
        Explosion(position, 0.7f);
        Fire(position, Vector3.Zero, 1.3f, 0.5f, 0.14f, 1.8f, glow);
    }

    public void BulletHit(Vector3 position, Vector3 normal)
    {
        Fire(position, Vector3.Zero, 0.55f, 0.2f, 0.07f, 2.5f);
        for (int i = 0; i < 6; i++) Spark(position, normal * Range(2, 7) + Scatter(4), 0.045f, Range(0.12f, 0.35f));
        if (_random.Next(3) == 0)
            Smoke(position, normal * 1.2f + Vector3.Up * 0.8f, 0.2f, 0.9f, Range(0.4f, 0.7f), new Color(0.2f, 0.18f, 0.17f), 0.45f, 2);
    }

    /// <summary>Risco luminoso atrás de uma bala.</summary>
    public void Tracer(Vector3 position, Vector3 direction, Color team) => Streak(position, direction * 14, 0.13f, 0.07f, team.Lightened(0.15f) * 3.5f);

    public void ShellHit(Vector3 position) => Explosion(position, 1.5f);

    public void FootDust(Vector3 position, float weight)
    {
        float size = Mathf.Sqrt(weight);
        for (int i = 0; i < Mathf.CeilToInt(9 * weight); i++)
        {
            Vector3 dir = Flat(Range(0, Mathf.Tau));
            Smoke(position + dir * 0.5f * size + Vector3.Up * 0.15f, dir * Range(1.2f, 2.6f) * size + Vector3.Up * 0.4f, 0.45f * size, 1.5f * size, Range(0.6f, 1.1f), Sand, 0.4f, 2.5f);
        }
    }

    public void SmallDeath(Vector3 position, Color team)
    {
        Explosion(position + Vector3.Up * 0.4f, 0.95f);
        Debris(position + Vector3.Up * 0.4f, 8, 0.1f, 0.34f, 5, team, 8);
        if (_random.Next(4) == 0) Throw(position + Vector3.Up * 0.5f, 6);
    }

    /// <summary>Explosão localizada em uma unidade grande que está caindo.</summary>
    public void Rupture(Vector3 position, Color team)
    {
        Explosion(position, 1.1f);
        Debris(position, 4, 0.14f, 0.45f, 6, team, 14);
        Throw(position, 8);
    }

    public void BigDeath(Vector3 position, Color team)
    {
        Vector3 center = position + Vector3.Up * 2.4f;
        Explosion(center, 4.2f);
        for (int i = 0; i < 5; i++) Explosion(center + Scatter(1.6f), 1.8f);
        Debris(center, 70, 0.14f, 0.85f, 11, team, 20);
        for (int i = 0; i < 9; i++) Throw(center, 12);
        Wave(position, 15, 0.45f, new Color(1.6f, 1.0f, 0.55f));
        for (int i = 0; i < 30; i++) // onda de poeira
        {
            Vector3 dir = Flat(i / 30f * Mathf.Tau);
            Smoke(position + dir * 1.5f + Vector3.Up * 0.4f, dir * Range(9, 13), 1.2f, 4.2f, Range(1.2f, 1.9f), Sand, 0.45f, 2.2f);
        }
        Scorch(position, 9);
        _smolders.Add(new Smolder { Position = position + Vector3.Up * 0.3f, Left = 25 });
    }

    private void Explosion(Vector3 position, float size)
    {
        Fire(position, Vector3.Zero, size * 1.9f, size, 0.08f, 1.8f, new Color(1, 0.7f, 0.35f));
        Light(position + Vector3.Up * size * 0.4f, 3 + size * 2.5f, 5 + size * 5, 0.2f + size * 0.09f);
        int n = (int)(5 + size * 4);
        if (size >= 1.5f) Wave(position with { Y = 0 }, size * 4.5f, 0.3f, new Color(0.9f, 0.6f, 0.35f));
        for (int i = 0; i < n; i++)
        {
            Vector3 dir = Scatter(1);
            dir.Y = Mathf.Abs(dir.Y);
            Fire(position + dir * size * 0.3f, dir * size * Range(1.5f, 4), size * 0.5f, size * Range(0.9f, 1.4f), Range(0.18f, 0.4f) * (0.7f + size * 0.25f), 1.1f, new Color(1, 0.42f, 0.1f), new Color(0.55f, 0.08f, 0.01f));
            Smoke(position + dir * size * 0.3f, dir * size * Range(0.8f, 2.2f) + Vector3.Up * Range(0.6f, 1.6f), size * 0.5f, size * Range(1.4f, 2.1f),
                Range(0.7f, 1.4f) * (0.7f + size * 0.3f), Soot.Lerp(Sand, Range(0.1f, 0.6f)), 0.5f, 2);
        }
        for (int i = 0; i < 6 + size * 9; i++)
        {
            Vector3 dir = Scatter(1);
            dir.Y = Mathf.Abs(dir.Y) + 0.2f;
            Spark(position, dir * Range(5, 13) * Mathf.Sqrt(size), 0.05f + size * 0.012f, Range(0.25f, 0.7f));
        }
        if (position.Y < size) Scorch(position, size * 1.9f);
    }

    private void Debris(Vector3 position, int count, float min, float max, float speed, Color team, float life)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 v = Scatter(speed);
            v.Y = Mathf.Abs(v.Y) * 1.2f + 2;
            // Quase tudo é metal queimado; só alguns pedaços guardam a pintura do time.
            Color color = _random.Next(6) == 0 ? team.Darkened(Range(0.3f, 0.65f)) : Metal.Darkened(Range(0, 0.6f));
            _debris.Emit(position + v * 0.03f, v, Vector3.One * Range(min, max), color, life * Range(0.7f, 1.3f), _random);
        }
    }

    private void Throw(Vector3 position, float speed)
    {
        Vector3 v = Scatter(speed);
        v.Y = Mathf.Abs(v.Y) + speed * 0.45f;
        _embers.Add(new Ember { Position = position, Velocity = v, Left = Range(0.6f, 1.4f) });
    }

    private void UpdateEmbers(float dt)
    {
        foreach (var e in _embers)
        {
            e.Left -= dt;
            e.Velocity.Y -= 16 * dt;
            e.Position += e.Velocity * dt;
            if (e.Position.Y < 0.1f) e.Left = 0;
            for (e.Trail -= dt; e.Trail <= 0 && e.Left > 0; e.Trail += 0.035f)
            {
                Fire(e.Position, Vector3.Zero, 0.45f, 0.1f, 0.16f, 2.6f);
                Smoke(e.Position, Scatter(0.3f) + Vector3.Up * 0.4f, 0.2f, 0.9f, Range(0.5f, 0.9f), Soot, 0.55f, 1);
            }
        }
        _embers.RemoveAll(e => e.Left <= 0);
    }

    /// <summary>Anel de choque que se abre rente ao chão.</summary>
    private void Wave(Vector3 position, float size, float life, Color color) => _wave.Emit(new Particle
    {
        Position = position with { Y = 0.15f }, Life = life, StartSize = size * 0.15f, EndSize = size,
        Color = new Color(color, 0.8f), EndColor = Colors.Black,
    });

    private void Streak(Vector3 p, Vector3 v, float size, float life, Color color) => _sparks.Emit(new Particle
    {
        Position = p, Velocity = v, StartSize = size, EndSize = size * 0.6f, Life = life,
        Color = new Color(color, 1), EndColor = color,
    });

    private void Scorch(Vector3 position, float size)
    {
        // Alturas ligeiramente diferentes evitam que marcas sobrepostas pisquem.
        position.Y = 0.02f + _random.NextSingle() * 0.02f;
        _scorch.Emit(new Particle
        {
            Position = position, Life = 60, StartSize = size, EndSize = size, Roll = Range(0, Mathf.Tau),
            Color = new Color(0.03f, 0.022f, 0.018f, 0.75f), EndColor = new Color(0.03f, 0.022f, 0.018f),
        });
    }

    private void Smoke(Vector3 p, Vector3 v, float from, float to, float life, Color color, float alpha, float drag) => _smoke.Emit(new Particle
    {
        Position = p, Velocity = v, StartSize = from, EndSize = to, Life = life, Drag = drag,
        Color = new Color(color, alpha), EndColor = color.Lerp(Sand, 0.3f), Roll = Range(0, Mathf.Tau), Spin = Range(-0.8f, 0.8f),
    });

    private void Fire(Vector3 p, Vector3 v, float from, float to, float life, float energy, Color? tint = null, Color? cool = null)
    {
        Color hot = tint ?? new Color(1, 0.55f, 0.2f);
        _fire.Emit(new Particle
        {
            Position = p, Velocity = v, StartSize = from, EndSize = to, Life = life, Drag = 3,
            Color = new Color(hot.R * energy, hot.G * energy, hot.B * energy, 0.9f),
            EndColor = cool ?? (tint is null ? new Color(0.7f, 0.12f, 0.02f) : hot), Roll = Range(0, Mathf.Tau), Spin = Range(-2, 2),
        });
    }

    private void Spark(Vector3 p, Vector3 v, float size, float life) => _sparks.Emit(new Particle
    {
        Position = p, Velocity = v, StartSize = size, EndSize = size * 0.4f, Life = life, Drag = 1.2f, Gravity = 14,
        Color = new Color(6, 3.4f, 1.3f, 1), EndColor = new Color(3, 0.7f, 0.1f),
    });

    private void Light(Vector3 position, float energy, float range, float life)
    {
        var f = _flashes[_nextFlash];
        _nextFlash = (_nextFlash + 1) % _flashes.Length;
        (f.Energy, f.Age, f.Life) = (energy, 0, life);
        f.Light.Position = position;
        f.Light.OmniRange = range;
    }

    private float Range(float min, float max) => min + (max - min) * _random.NextSingle();
    private static Vector3 Flat(float angle) => new(Mathf.Cos(angle), 0, Mathf.Sin(angle));

    /// <summary>Ponto aleatório dentro de uma esfera.</summary>
    private Vector3 Scatter(float radius)
    {
        Vector3 v;
        do v = new Vector3(Range(-1, 1), Range(-1, 1), Range(-1, 1)); while (v.LengthSquared() > 1);
        return v * radius;
    }

    private static ShaderMaterial ShaderFor(string blend, Texture2D texture, float softness, int priority, float erosion = 0, float core = 0)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/efeitos/particle_{blend}.gdshader"), RenderPriority = priority };
        material.SetShaderParameter("puff", texture);
        material.SetShaderParameter("softness", softness);
        material.SetShaderParameter("erosion", erosion);
        material.SetShaderParameter("core", core);
        return material;
    }

    /// <summary>Tufo irregular para fumaça e fogo.</summary>
    private static ImageTexture PuffTexture()
    {
        var noise = new FastNoiseLite { Seed = 4, Frequency = 0.028f, FractalOctaves = 4 };
        return Texture((r, x, y) => Mathf.SmoothStep(1, 0.15f, r + noise.GetNoise2D(x, y) * 0.55f) * Mathf.SmoothStep(1, 0.8f, r),
            // Claros e escuros por dentro, para o tufo ter volume.
            (x, y) => Mathf.Clamp(0.85f + noise.GetNoise2D(x * 1.7f + 300, y * 1.7f) * 0.8f, 0.45f, 1.15f));
    }

    /// <summary>Marca de explosão, com raios irregulares saindo do centro.</summary>
    private static ImageTexture CraterTexture()
    {
        var noise = new FastNoiseLite { Seed = 9, Frequency = 0.05f, FractalOctaves = 3 };
        return Texture((r, x, y) =>
        {
            float angle = Mathf.Atan2(y - 64, x - 64);
            float ray = noise.GetNoise2D(Mathf.Cos(angle) * 90, Mathf.Sin(angle) * 90);
            return Mathf.SmoothStep(1, 0.1f, r * (1 - ray * 0.6f) + noise.GetNoise2D(x, y) * 0.3f) * Mathf.SmoothStep(1, 0.85f, r);
        });
    }

    private static ImageTexture RingTexture() => Texture((r, _, _) => Mathf.SmoothStep(0.55f, 0.88f, r) * Mathf.SmoothStep(1, 0.9f, r));

    private static ImageTexture DotTexture() => Texture((r, _, _) => Mathf.SmoothStep(1, 0, r));

    private static ImageTexture Texture(Func<float, int, int, float> alpha, Func<int, int, float>? shade = null)
    {
        const int size = 128;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = new Vector2(x - size / 2f + 0.5f, y - size / 2f + 0.5f).Length() / (size / 2f);
                float light = shade?.Invoke(x, y) ?? 1;
                image.SetPixel(x, y, new Color(light, light, light, Mathf.Clamp(alpha(r, x, y), 0, 1)));
            }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
