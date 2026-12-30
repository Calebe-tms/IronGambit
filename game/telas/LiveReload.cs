using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Godot;

namespace IronGambit;

/// <summary>
/// Lab ao vivo: troca os shaders na hora e conversa, por arquivos em .godot/ao_vivo, com tools/lab_ao_vivo.ps1,
/// que recompila e abre a versão nova. A janela antiga só fecha quando a nova avisa que está pronta.
/// </summary>
public partial class LiveReload : Node
{
    private const double Interval = 0.4;
    private const int WarmupFrames = 5;

    /// <summary>A janela foi aberta por tools/lab_ao_vivo.ps1.</summary>
    public static bool Active { get; } = OS.GetCmdlineUserArgs().Contains("--ao-vivo");

    private static readonly string Root = ProjectSettings.GlobalizePath("res://");
    private static readonly string Folder = Path.Combine(Root, ".godot", "ao_vivo");
    private static readonly string StateFile = Path.Combine(Folder, "estado.json"), ReadyFile = Path.Combine(Folder, "pronto.txt"),
        NoticeFile = Path.Combine(Folder, "aviso.txt"), ErrorFile = Path.Combine(Folder, "erro.txt");
    private static readonly string Me = OS.GetProcessId().ToString();

    private readonly Func<LabState> _capture;
    private readonly Errors _errors;
    private readonly Label _notice = Ui.Text("", 18);
    private readonly PanelContainer _panel;
    private Dictionary<string, DateTime> _shaders = Scan();
    private string _saved = "", _status = "", _problem = "";
    private string _windowMode = "Windowed";
    private double _clock;
    private int _frames;
    private bool _built, _announced;

    /// <summary>Recolhe os erros do Godot, que podem vir de qualquer thread.</summary>
    private sealed partial class Errors : Logger
    {
        public ConcurrentQueue<string> Found { get; } = [];

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            string text = rationale.Length > 0 ? rationale : code;
            if ((ErrorType)errorType is ErrorType.Shader or ErrorType.Script) Found.Enqueue($"{text}\n{file}:{line}");
            // As exceções do C# chegam como erro comum, com a pilha toda junto.
            else if (text.Contains("Exception:")) Found.Enqueue(text.Split('\n')[0].Trim());
        }
    }

    /// <summary>Criado antes das telas, para pegar também os erros da montagem delas.</summary>
    public LiveReload(Func<LabState> capture)
    {
        _capture = capture;
        OS.AddLogger(_errors = new Errors());
        var layer = new CanvasLayer { Layer = 20 };
        AddChild(layer);
        (_panel, var column) = Ui.Panel(560);
        _panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _panel.GrowHorizontal = Control.GrowDirection.Both;
        _panel.OffsetTop = 170;
        _panel.Visible = false;
        _panel.MouseFilter = Control.MouseFilterEnum.Ignore;
        _notice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_notice);
        layer.AddChild(_panel);
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);

    /// <summary>As telas foram montadas sem falhar.</summary>
    public void Finish()
    {
        _built = true;
        ReturnFocus();
    }

    /// <summary>Se o Windows trouxe a janela nova para a frente, devolve o teclado ao programa que estava em uso.</summary>
    private static void ReturnFocus()
    {
        if (Automation.Argument("--foco=") is not { } previous) return;
        nint mine = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
        if (GetForegroundWindow() == mine) SetForegroundWindow(nint.Parse(previous));
    }

    public static LabState LoadState() => LabState.Parse(Read(StateFile));

    public override void _ExitTree() => OS.RemoveLogger(_errors);

    public override void _Process(double delta)
    {
        while (_errors.Found.TryDequeue(out string? error))
        {
            if (error == _problem) continue; // o mesmo erro a cada quadro
            _problem = error;
            GD.Print($"Lab ao vivo: {error}");
        }
        if (!_announced)
        {
            if (!_built || _problem.Length > 0)
            {
                if (_problem.Length == 0) _problem = "A versão nova falhou ao montar a tela.";
                // A janela anterior continua no ar; esta desiste.
                Write(ErrorFile, _problem);
                GetTree().Quit(1);
                SetProcess(false);
                return;
            }
            if (++_frames < WarmupFrames) return;
            ReturnFocus();
            Write(ReadyFile, Me);
            _announced = true;
        }
        if ((_clock += delta) < Interval) return;
        _clock = 0;

        if (Read(ReadyFile) is { Length: > 0 } ready && ready != Me)
        {
            GetTree().Quit();
            SetProcess(false);
            return;
        }
        Save();
        ReloadShaders();
        _status = Read(NoticeFile);
        _notice.Text = string.Join("\n\n", new[] { _status, _problem }.Where(t => t.Length > 0));
        _panel.Visible = _notice.Text.Length > 0;
        _panel.ResetSize();
    }

    private void Save()
    {
        var window = GetWindow();
        if (window.Mode != Window.ModeEnum.Minimized) _windowMode = window.Mode.ToString();
        var state = _capture() with { WindowMode = _windowMode };
        state = window.Mode == Window.ModeEnum.Windowed
            ? state with { Window = [window.Position.X, window.Position.Y, window.Size.X, window.Size.Y] }
            : state with { Window = LabState.Parse(_saved.Length > 0 ? _saved : Read(StateFile)).Window };
        string json = state.ToJson();
        if (json == _saved) return;
        Write(StateFile, json);
        _saved = json;
    }

    private static Dictionary<string, DateTime> Scan() => !Active ? [] :
        Directory.EnumerateFiles(Path.Combine(Root, "game"), "*.gdshader*", SearchOption.AllDirectories).Where(f => f.EndsWith(".gdshader") || f.EndsWith(".gdshaderinc"))
            .ToDictionary(f => f, File.GetLastWriteTimeUtc);

    private static string Resource(string file) => "res://" + Path.GetRelativePath(Root, file).Replace('\\', '/');

    /// <summary>O mesmo recurso recebe o código novo: os materiais que o usam mudam sem perder os parâmetros.</summary>
    private void ReloadShaders()
    {
        var now = Scan();
        string[] changed = [.. now.Where(f => !_shaders.TryGetValue(f.Key, out var before) || before != f.Value).Select(f => f.Key)];
        if (changed.Length == 0) return;
        _problem = "";
        bool shared = false;
        foreach (string file in changed)
        {
            string code = Read(file);
            if (code.Length == 0) return; // ainda sendo gravado: tenta na próxima
            string path = Resource(file);
            if (!ResourceLoader.HasCached(path)) continue;
            if (!file.EndsWith("inc")) GD.Load<Shader>(path).Code = code;
            else
            {
                GD.Load<ShaderInclude>(path).Code = code;
                shared = true;
            }
        }
        // Um trecho comum mudou: recompila todos os que podem usá-lo.
        if (shared)
            foreach (string file in now.Keys.Where(f => f.EndsWith(".gdshader")))
                if (Resource(file) is var path && ResourceLoader.HasCached(path)) GD.Load<Shader>(path).Code = Read(file);
        _shaders = now;
        GD.Print($"Shaders atualizados: {string.Join(", ", changed.Select(Path.GetFileName))}");
    }

    // O outro lado pode estar gravando no mesmo instante; fica para a próxima volta.
    private static string Read(string file)
    {
        try
        {
            return File.Exists(file) ? File.ReadAllText(file) : "";
        }
        catch (IOException)
        {
            return "";
        }
    }

    private static void Write(string file, string text)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(file, text);
        }
        catch (IOException e)
        {
            GD.Print($"Lab ao vivo: {e.Message}");
        }
    }
}
