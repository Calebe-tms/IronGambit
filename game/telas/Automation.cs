using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>
/// Verificação automática: salva imagens da tela, clica sozinho e fecha.
/// godot [cena] -- --capture=PASTA [--every=segundos] [--stop=segundos] [--clicks=x,y;x,y,x2,y2;...]
/// Um clique a cada 0,4 s; com quatro números, arrasta; com três (x,y,n), gira a roda n vezes (negativo afasta); com cinco, arrasta com o botão direito; com seis, com o botão do meio. O nome de uma tecla (Escape, B, F11) a aperta.
/// </summary>
public partial class Automation : Node
{
    private readonly Func<bool> _finished;
    private readonly Func<string> _summary;
    private readonly string _dir = Argument("--capture=") ?? "";
    private readonly double _every = Number("--every=") ?? 3, _stopAfter = Number("--stop=") ?? double.MaxValue;
    private readonly Queue<string> _clicks = [];
    private double _worstFrame, _clock, _endClock, _nextCapture, _gpu, _cpu, _measured;
    private int _frames;
    private bool _closing;

    /// <summary>O jogo está sendo verificado; o teclado de quem usa o PC não deve interferir.</summary>
    public static bool Running { get; } = Argument("--capture=") != null;

    /// <summary>Fecha 3 s depois de <paramref name="finished"/>, para incluir as últimas explosões.</summary>
    public Automation(Func<bool> finished, Func<string> summary)
    {
        (_finished, _summary) = (finished, summary);
        foreach (string click in Argument("--clicks=")?.Split(';') ?? []) _clicks.Enqueue(click);
    }

    public static string? Argument(string prefix) =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(prefix))?[prefix.Length..];

    public static bool Has(string option) => OS.GetCmdlineUserArgs().Contains(option);

    public static float[] Numbers(string list) => [.. list.Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture))];

    private static double? Number(string prefix) => Argument(prefix) is { } text ? Numbers(text)[0] : null;

    public override void _Ready()
    {
        GetWindow().Unfocusable = true;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
    }

    public override void _Process(double delta)
    {
        if (_closing) return;
        float dt = (float)Mathf.Min(delta, 0.25);
        if (_clicks.Count > 0 && _clock > 0.5 && (int)(_clock / 0.4) != (int)((_clock + dt) / 0.4)) Perform(_clicks.Dequeue());
        _clock += dt;
        if (_clock > 1 && _clock - dt > 1) _worstFrame = Mathf.Max(_worstFrame, dt);
        if (_clock > 3) // o começo carrega modelos e materiais
        {
            Rid screen = GetViewport().GetViewportRid();
            _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(screen);
            _cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(screen) + RenderingServer.GetFrameSetupTimeCpu();
            _measured += delta;
            _frames++;
        }
        if (_finished()) _endClock += dt;
        _closing = _endClock > 3 || _clock > _stopAfter;
        if (_clock >= _nextCapture || _closing) Capture(_closing);
    }

    private async void Capture(bool last)
    {
        _nextCapture = _clock + _every;
        string file = $"{_dir}/{(int)(_clock * 100):D5}.png";
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GD.Print($"{(int)(_clock * 100):D5}: {Engine.GetFramesPerSecond():F0} quadros/s");
        GetViewport().GetTexture().GetImage().SavePng(file);
        if (!last) return;
        if (_frames > 0) GD.Print($"média: quadro {_measured / _frames * 1000:F1} ms, placa de vídeo {_gpu / _frames:F1} ms, desenho no processador {_cpu / _frames:F1} ms");
        GD.Print($"{Engine.GetFramesPerSecond():F0} quadros/s, pior quadro {_worstFrame * 1000:F1} ms\nFIM {_summary()}");
        GetTree().Quit();
    }

    private void Perform(string step)
    {
        if (!Enum.TryParse<Key>(step, out var key) || char.IsDigit(step[0]))
        {
            Click(Numbers(step));
            return;
        }
        foreach (bool pressed in (bool[])[true, false]) GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed }, true);
    }

    private void Click(float[] p)
    {
        Vector2[] path = [new(p[0], p[1]), p.Length >= 4 ? new(p[2], p[3]) : new(p[0], p[1])];
        if (p.Length == 3)
        {
            for (int i = 0; i < Mathf.Abs(p[2]); i++) Press(path[0], true, p[2] > 0 ? MouseButton.WheelUp : MouseButton.WheelDown);
            return;
        }
        var (held, pressed) = p.Length switch
        {
            5 => (MouseButtonMask.Right, MouseButton.Right),
            6 => (MouseButtonMask.Middle, MouseButton.Middle),
            _ => (MouseButtonMask.Left, MouseButton.Left),
        };
        Move(path[0], 0);
        Press(path[0], true, pressed);
        for (int i = 1; i <= 20 && path[0] != path[1]; i++)
            Move(path[0].Lerp(path[1], i / 20f), held, (path[1] - path[0]) / 20);
        Press(path[1], false, pressed);

        void Move(Vector2 at, MouseButtonMask held, Vector2 step = default) =>
            GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = step, ButtonMask = held }, true);
        void Press(Vector2 at, bool pressed, MouseButton button = MouseButton.Left) =>
            GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = pressed }, true);
    }
}
