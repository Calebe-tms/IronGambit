using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Os painéis em volta do palco: versões, ações, resumo, ficha, imagens e comparação.</summary>
public partial class Showroom
{
    private const int Left = 320, RightWidth = 560;
    private static readonly (Act Act, string Name)[] Actions =
        [(Act.Idle, "Parado"), (Act.Walk, "Andar"), (Act.Run, "Correr"), (Act.Fire, "Atacar"), (Act.Pounce, "Bote"), (Act.Destroy, "Destruir")];
    private static readonly (string Id, string Name)[] Panels = [("resumo", "Resumo"), ("ficha", "Ficha"), ("imagens", "Imagens"), ("comparar", "Comparação")];
    /// <summary>Nome em português das animações que vêm no arquivo; as novas aparecem com o nome original.</summary>
    private static readonly Dictionary<string, string> ClipNames = new()
    {
        ["Idle"] = "Parado", ["Walk"] = "Andar", ["Run"] = "Correr", ["Attack"] = "Ataque", ["Aim"] = "Mirar", ["Kneel"] = "Ajoelhado", ["Leap"] = "Salto", ["Land"] = "Aterrissar", ["Fire"] = "Tiro", ["FireKneel"] = "Tiro ajoelhado",
        ["Hover"] = "Pairar", ["HoverB"] = "Pairar 2", ["Fly"] = "Voar", ["FlyB"] = "Voar 2", ["Shoot"] = "Disparo", ["Death"] = "Morrer", ["Die"] = "Morrer", ["Hit"] = "Levar dano", ["Spawn"] = "Surgir",
        ["Bite"] = "Mordida", ["Claw"] = "Garra", ["Climb"] = "Escalar",
    };

    private readonly CanvasLayer _layer = new();
    private readonly Label _name = Ui.Text("", 32), _race = Ui.Text("", 17), _caption = Ui.Text("", 18), _clock = Ui.Text("", 15);
    private readonly HBoxContainer _tags = Ui.Row(6);
    private VBoxContainer _versions = null!;
    private readonly VBoxContainer _compareBox = Ui.Column(8);
    private readonly Dictionary<Act, Button> _acts = [];
    private readonly Dictionary<string, Button> _clips = [], _panelTabs = [];
    private readonly HBoxContainer _clipRow = Ui.Row(6), _timeRow = Ui.Row(8);
    private readonly HSlider _timeline = new() { MinValue = 0, MaxValue = 1, Step = 0.001, CustomMinimumSize = new Vector2(360, 30), FocusMode = Control.FocusModeEnum.None, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
    private ButtonGroup _actionGroup = new();
    private Button _autoTurn = null!, _rulerButton = null!, _gameButton = null!, _pause = null!, _duel = null!;
    private VBoxContainer _content = null!;
    private ScrollContainer _contentScroll = null!;
    private string _panel = "resumo";

    private void BuildPanels()
    {
        AddChild(_layer);
        var root = Ui.Canvas(_layer);

        // Esquerda: quem é, versões, comparação e testes.
        var side = Ui.SidePanel(root, Left);
        side.AddChild(Ui.Small(Ui.Push("‹  Todos os bonecos", () => BackPressed?.Invoke())));
        _name.ClipText = true;
        side.AddChild(_name);
        side.AddChild(_race);
        side.AddChild(_tags);
        side.AddChild(new HSeparator());
        side.AddChild(Ui.Title("Versões"));
        (var scroll, _versions) = Ui.Scrolling(6);
        side.AddChild(scroll);
        side.AddChild(new HSeparator());
        side.AddChild(_compareBox);
        side.AddChild(new HSeparator());
        side.AddChild(Ui.Title("Testes"));
        side.AddChild(Ui.Primary("Testar no campo", () => TestPressed?.Invoke(_edition, 5, null, 0)));
        side.AddChild(Ui.Small(Ui.Push("Soltar um bando de 20", () => TestPressed?.Invoke(_edition, 20, null, 0)), 42));
        side.AddChild(_duel = Ui.Small(Ui.Push("Duelo entre os dois", () => TestPressed?.Invoke(_edition, 5, _other, 5)), 42));

        // Direita: resumo, ficha, imagens e comparação.
        var sheet = Ui.SidePanel(root, RightWidth, right: true);
        var tabs = Ui.Row(6);
        sheet.AddChild(tabs);
        var group = new ButtonGroup();
        foreach (var (id, name) in Panels)
        {
            tabs.AddChild(_panelTabs[id] = Ui.Small(Ui.Toggle(name, group, id == _panel, () => OpenPanel(id)), 40));
            _panelTabs[id].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        (_contentScroll, _content) = Ui.Scrolling(10);
        sheet.AddChild(_contentScroll);

        // Em cima do palco: de onde olhar.
        const float middle = (Left - RightWidth) / 2f; // no espaço livre entre os dois painéis
        var views = Ui.Dock(root, Ui.Row(6), top: true, middle);
        foreach (var (name, yaw, pitch) in ((string, float, float)[])[("Frente", 0, 6), ("Lado", 90, 6), ("Verso", 180, 6), ("Cima", 0, 88)])
            views.AddChild(Ui.Small(Ui.Push(name, () =>
            {
                StopTurning();
                _gameView = false;
                _gameButton.SetPressedNoSignal(false);
                _camera.LookFrom(yaw, pitch);
            })));
        views.AddChild(_gameButton = Ui.Small(Ui.Toggle("Distância do jogo", null, false, GameView)));
        views.AddChild(_rulerButton = Ui.Small(Ui.Switch("Régua", false, ShowRuler)));
        views.AddChild(_autoTurn = Ui.Small(Ui.Switch("Giro", true, on => _camera.AutoTurn = on)));

        // Embaixo do palco: o que ele faz.
        var below = Ui.Dock(root, Ui.Column(), top: false, middle);
        _caption.HorizontalAlignment = HorizontalAlignment.Center;
        below.AddChild(_caption);
        var (box, controls) = Ui.Panel(0);
        below.AddChild(box);
        controls.AddChild(Ui.Title("No jogo"));
        var acts = Ui.Row(6);
        controls.AddChild(acts);
        foreach (var (act, name) in Actions) acts.AddChild(_acts[act] = Ui.Small(Ui.Toggle(name, _actionGroup, false, () => Play(act))));
        controls.AddChild(Ui.Title("Animações do modelo"));
        controls.AddChild(_clipRow);
        controls.AddChild(_timeRow);
        _timeRow.AddChild(_pause = Ui.Small(Ui.Switch("Pausar", false, on => _paused = on), 34, 15));
        _timeRow.AddChild(Ui.Speeds([0.1f, 0.25f, 0.5f, 1], speed => _speed = speed, 34, 15, stretch: false));
        _timeRow.AddChild(Ui.Small(Ui.Switch("Repetir", true, on => _loop = on), 34, 15));
        // Arrastar a linha do tempo pausa e leva a animação até o ponto.
        _timeline.ValueChanged += value =>
        {
            _paused = true;
            _pause.SetPressedNoSignal(true);
            foreach (var actor in (StageActor?[])[_actor, _rival])
                if (actor?.Raw is { } raw) raw.Seek((float)value * raw.Length);
        };
        _timeline.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _timeRow.AddChild(_timeline);
        _clock.CustomMinimumSize = new Vector2(96, 0);
        _timeRow.AddChild(_clock);
    }

    private static string ClipName(string clip) => ClipNames.GetValueOrDefault(clip, clip);

    /// <summary>Preenche tudo o que depende do boneco e da versão.</summary>
    private void FillPanels()
    {
        var figure = _edition.Figure;
        string nickname = _loadout.Names.GetValueOrDefault(figure.Id, "").Trim();
        _name.Text = nickname.Length > 0 ? nickname : figure.Name;
        _race.Text = $"{(nickname.Length > 0 ? figure.Name + "  ·  " : "")}{figure.Race}  ·  {figure.Role}";
        _race.AddThemeColorOverride("font_color", Palette.Race(figure.Race));
        Ui.Clear(_tags);
        _tags.AddChild(Gallery.StatusTag(figure));

        Ui.Clear(_versions);
        var group = new ButtonGroup();
        string[] changes = figure.Changes();
        foreach (var edition in figure.All)
        {
            string detail = edition.Number > 0 ? Date(edition.Date) + (edition.Official ? "  ·  oficial" : "")
                : figure.Versions.Length == 0 ? "nenhuma versão guardada"
                : changes.Length == 0 ? $"igual à versão {figure.Versions[0].Number}" : $"mudou: {string.Join(", ", changes)}";
            var button = Ui.Small(Ui.Toggle($"{edition.Label}\n{detail}", group, edition == _edition, () => Show(edition)), 60, 15);
            button.Alignment = HorizontalAlignment.Left;
            if (edition.Number == 0 && changes.Length > 0) button.AddThemeColorOverride("font_color", Palette.Warn);
            if (edition.Official) button.AddThemeColorOverride("font_color", Palette.Good);
            _versions.AddChild(button);
            if (edition.Note.Length > 0) _versions.AddChild(Ui.Note(edition.Note, 14));
        }

        Ui.Clear(_compareBox);
        _compareBox.AddChild(Ui.Title("Comparar com"));
        // Primeiro as outras versões dele, depois os outros bonecos.
        Edition[] others = [.. figure.All.Concat(_catalog.Editions.Where(e => e.Figure != figure)).Where(e => e != _edition)];
        _compareBox.AddChild(Ui.Options(others.Select(e => e.Figure == figure ? e.Label : e.FullName).Prepend("Ninguém"), Array.IndexOf(others, _other) + 1,
            index => CompareWith(index == 0 ? null : others[index - 1])));
        _duel.Visible = _other != null;

        // Os botões saem de data/animacoes.json.
        foreach (var (act, button) in _acts) button.Visible = figure.Actions.Any(a => a.Button == act);
        Ui.Clear(_clipRow);
        _clips.Clear();
        foreach (string clip in RawView.Clips(_edition.Key))
            _clipRow.AddChild(_clips[clip] = Ui.Small(Ui.Toggle(ClipName(clip), _actionGroup, false, () => Play(Act.Clip, clip)), 36, 15));
        _panelTabs["comparar"].Disabled = _other == null;
        _caption.Text = _other == null ? (_edition.Number > 0 ? _edition.FullName : "") : $"{_edition.FullName}{Now(_edition)}   |   {_other.FullName}{Now(_other)}";
        MarkAction();

        string Now(Edition e) => e.Number == 0 ? " (atual)" : "";
    }

    private static string Date(string iso) => iso.Split('-') is [var y, var m, var d] ? $"{d}/{m}/{y}" : iso;

    private void MarkAction()
    {
        foreach (var (act, button) in _acts) button.SetPressedNoSignal(act == _act);
        foreach (var (clip, button) in _clips) button.SetPressedNoSignal(_act == Act.Clip && clip == _clip);
    }

    private void ShowTime()
    {
        var raw = _act == Act.Clip ? _actor.Raw : null;
        _timeline.Editable = raw != null;
        _timeline.Modulate = raw != null ? Colors.White : Colors.Transparent;
        _timeline.SetValueNoSignal(raw is { Length: > 0 } ? raw.Time / raw.Length : 0);
        _clock.Text = raw != null ? $"{Format.Number(Mathf.Snapped(raw.Time, 0.01f))} / {Format.Number(Mathf.Snapped(raw.Length, 0.01f))} s" : "";
    }

    private void OpenPanel(string id)
    {
        if (!_panelTabs.ContainsKey(id) || (id == "comparar" && _other == null)) id = "resumo";
        _panel = id;
        Ui.Mark(_panelTabs[id]);
        Ui.Clear(_content);
        _contentScroll.ScrollVertical = 0;
        switch (id)
        {
            case "ficha": FillSheet(); break;
            case "imagens": FillImages(); break;
            case "comparar": FillComparison(); break;
            default: FillSummary(); break;
        }
    }

    private void Missing()
    {
        if (_edition.Figure.InGame) _content.AddChild(Ui.Note(_edition.Number > 0 ? "Esta versão foi guardada sem ficha." : "A ficha deste boneco ainda não foi escrita.", 17));
        else _content.AddChild(Ui.Note("Este boneco ainda não faz parte do jogo. Fica no Lab só para testes, por isso não tem ficha.", 17));
    }

    // ---------- resumo ----------

    private void FillSummary()
    {
        var figure = _edition.Figure;
        _content.AddChild(Ui.Text(_edition.Number == 0 ? figure.Name : _edition.FullName, 26));
        if (figure.Summary.Length > 0) _content.AddChild(Ui.Note(figure.Summary, 17));
        if (figure.Class is { } kind) _content.AddChild(SheetView.Matchup(kind, 17));

        var steps = Catalog.Progress(_edition.Sheet);
        if (steps.Length > 0)
        {
            int done = steps.Count(s => s.Done);
            _content.AddChild(Ui.Title($"Andamento: {done} de {steps.Length}"));
            _content.AddChild(Ui.Meter(done, steps.Length, Palette.Good));
            foreach (var (text, ready) in steps)
            {
                var row = Ui.Row(10);
                var state = Ui.Tag(ready ? "Feito" : "Falta", ready ? Palette.Good : Palette.Warn, 13);
                state.CustomMinimumSize = new Vector2(58, 0);
                state.HorizontalAlignment = HorizontalAlignment.Center;
                state.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
                row.AddChild(state);
                var line = Ui.Text(text, 16);
                line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                line.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                row.AddChild(line);
                _content.AddChild(row);
            }
        }
        else if (_edition.Sheet.Length == 0) Missing();

        _content.AddChild(Ui.Title("Força"));
        var tuned = Tuned;
        foreach (var (label, stat) in ((string, Func<UnitDef, float>)[])
            [("Vida", d => d.MaxHp), ("Dano por segundo", d => d.DamagePerSecond), ("Alcance", d => d.Range), ("Velocidade", d => d.Speed), ("Giro", d => d.TurnSpeed)])
        {
            var row = Ui.Row();
            var title = Ui.Text(label, 16);
            title.CustomMinimumSize = new Vector2(150, 0);
            row.AddChild(title);
            // A barra cheia é o maior valor entre todos os bonecos.
            row.AddChild(Ui.Meter(stat(tuned), Math.Max(0.01f, _catalog.Editions.Max(e => stat(e.Def))), Palette.Accent, 10));
            var value = Ui.Text(Format.Number(stat(tuned)), 16);
            value.CustomMinimumSize = new Vector2(64, 0);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            row.AddChild(value);
            _content.AddChild(row);
        }

        var size = _actor.Measure().Size;
        _content.AddChild(Ui.Title("Medidas do modelo"));
        _content.AddChild(Ui.Text($"Altura {Format.Meters(size.Y)}   ·   comprimento {Format.Meters(size.Z)}   ·   largura {Format.Meters(size.X)}", 16));
        _content.AddChild(Ui.Title("Atributos"));
        _content.AddChild(SheetView.Attributes(_edition, 15));
        FillTechs();
        FillOwner();
    }

    private UnitDef Tuned => _edition.Number == 0 ? _loadout.Apply(_edition.Def, _techs) : _edition.Def;

    private void FillTechs()
    {
        var own = _edition.Number == 0 ? _techs.Where(t => t.Unit == _edition.Figure.Id).ToArray() : [];
        if (own.Length == 0) return;
        _content.AddChild(Ui.Title($"Tecnologias: {own.Count(_loadout.Has)} de {TechDef.Slots}"));
        foreach (var tech in own)
            _content.AddChild(Ui.Small(Ui.Toggle($"{tech.Name}\n{tech.Hint}", null, _loadout.Has(tech), () =>
            {
                _loadout.Toggle(tech);
                _loadout.Save();
                OpenPanel("resumo");
            }), 52, 15));
    }

    /// <summary>O que é de quem joga, não do boneco: apelido e cor dos tiros.</summary>
    private void FillOwner()
    {
        string id = _edition.Figure.Id;
        _content.AddChild(Ui.Title("Apelido"));
        var nickname = Ui.Input(_edition.Figure.Name, text =>
        {
            _loadout.Names[id] = text;
            _loadout.Save();
            _name.Text = text.Trim().Length > 0 ? text.Trim() : _edition.Figure.Name;
        }, _loadout.Names.GetValueOrDefault(id, ""));
        nickname.MaxLength = 18;
        _content.AddChild(nickname);
        _content.AddChild(Ui.Title("Cor do esquadrão"));
        var grid = new GridContainer { Columns = 6 };
        var group = new ButtonGroup();
        for (int i = 0; i < Palette.Squad.Length; i++)
        {
            int index = i;
            var (name, color) = Palette.Squad[i];
            grid.AddChild(Ui.Small(Ui.TeamToggle(name, color, group, i == _loadout.Color, () =>
            {
                _loadout.Color = index;
                _loadout.Save();
                _actor.Look = new TeamLook(_loadout.Paint);
            }), 36, 15));
        }
        _content.AddChild(grid);
    }

    // ---------- ficha ----------

    private void FillSheet()
    {
        if (_edition.Sheet.Length == 0)
        {
            Missing();
            return;
        }
        _content.AddChild(Ui.Small(Ui.Push("Abrir em tela cheia", OpenSheet)));
        _content.AddChild(new SheetView(_edition));
    }

    private void OpenSheet()
    {
        if (_edition.Sheet.Length == 0) return;
        var window = new ModalWindow($"Ficha: {_edition.FullName}");
        _layer.AddChild(window);
        var (scroll, content) = Ui.Scrolling();
        window.Body.AddChild(scroll);
        var sheet = new SheetView(_edition, 18);
        content.AddChild(sheet);
        foreach (var (name, start) in sheet.Sections) window.AddLink(name, () => scroll.ScrollVertical = (int)start.Position.Y);
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.Space) _pause.ButtonPressed = _paused = !_paused;
        else if (key.Keycode == Key.Escape) BackPressed?.Invoke();
    }

    // ---------- imagens ----------

    private void FillImages()
    {
        var images = _edition.Figure.Images;
        if (images.Length == 0)
        {
            _content.AddChild(Ui.Note("Nenhuma imagem de referência. Elas ficam em docs/conteudo/unidades/imagens.", 17));
            return;
        }
        _content.AddChild(Ui.Note("As referências usadas para modelar. Clique para ampliar; elas não mudam com a versão.", 15));
        for (int i = 0; i < images.Length; i++)
        {
            var (index, path) = (i, images[i]);
            var texture = GD.Load<Texture2D>(path);
            _content.AddChild(Ui.Text(ImageName(path), 17));
            var button = new TextureButton
            {
                TextureNormal = texture, IgnoreTextureSize = true, StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered, FocusMode = Control.FocusModeEnum.None,
                CustomMinimumSize = new Vector2(0, Mathf.Min(420, 500f * texture.GetHeight() / texture.GetWidth())), MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            };
            button.Pressed += () => _layer.AddChild(ModalWindow.Images(_edition.Figure.Name, [.. images.Select(p => (ImageName(p), p))], index));
            _content.AddChild(button);
        }
    }

    private string ImageName(string path)
    {
        string name = path.GetFile().GetBaseName()[(_edition.Figure.Id.Length + 1)..].Replace('_', ' ').Replace("tres", "três");
        return name[..1].ToUpper() + name[1..];
    }

    // ---------- comparação ----------

    private void FillComparison()
    {
        var other = _other!;
        string mine = Title(_edition), theirs = Title(other);
        _content.AddChild(Ui.Text($"{mine}  x  {theirs}", 22));
        if (_edition.Figure == other.Figure)
        {
            string[] changed = [.. new[] { ("modelo", _edition.Model != other.Model), ("ficha", _edition.Sheet != other.Sheet) }.Where(c => c.Item2).Select(c => c.Item1)];
            _content.AddChild(Ui.Note(changed.Length == 0 ? "Modelo e ficha são iguais nas duas." : $"Diferente entre as duas: {string.Join(" e ", changed)}.", 16));
        }
        Vector3 a = _actor.Measure().Size, b = _rival!.Measure().Size;
        _content.AddChild(Ui.Note($"Altura: {Format.Meters(a.Y)} contra {Format.Meters(b.Y)}", 16));
        _content.AddChild(Ui.Title("Números"));
        _content.AddChild(SheetView.Compare(_edition.Def, other.Def, mine, theirs, 15));
        _content.AddChild(Ui.Note("Em amarelo, o que está diferente.", 14));

        string Title(Edition e) => _edition.Figure == other.Figure ? e.Label : e.FullName;
    }
}
