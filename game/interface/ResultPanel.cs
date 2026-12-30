using System;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Resumo que aparece quando a batalha termina.</summary>
public partial class ResultPanel : CanvasLayer
{
    private readonly Label _title = Ui.Text("", 40), _time = Ui.Text("", 20);
    private readonly HBoxContainer _teams = Ui.Row(48);
    private readonly Button _build;

    public event Action? AgainPressed, BuildPressed;

    public ResultPanel()
    {
        Visible = false;
        var (panel, content) = Ui.Panel(560);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.GrowHorizontal = Control.GrowDirection.Both;
        panel.OffsetTop = 104;
        panel.AddThemeStyleboxOverride("panel", Ui.Box(new Color(0.08f, 0.09f, 0.11f, 0.92f)));
        AddChild(panel);
        foreach (var label in (Label[])[_title, _time])
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
            content.AddChild(label);
        }
        _teams.Alignment = BoxContainer.AlignmentMode.Center;
        content.AddChild(_teams);
        var buttons = Ui.Row(12);
        content.AddChild(buttons);
        buttons.AddChild(Ui.Primary("Lutar de novo", () => AgainPressed?.Invoke()));
        buttons.AddChild(_build = Ui.Push("", () => BuildPressed?.Invoke()));
        foreach (var button in buttons.GetChildren().Cast<Button>()) button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    }

    public void Display(Battle battle, bool inLab)
    {
        bool draw = battle.Winner == Battle.Draw;
        _title.Text = draw ? "Empate" : $"{Main.TeamNames[battle.Winner]} venceu";
        _title.AddThemeColorOverride("font_color", draw ? Colors.White : Main.TeamColors[battle.Winner].Lightened(0.4f));
        _time.Text = $"em {Mathf.RoundToInt(battle.Tick * Battle.Dt)} segundos";
        _build.Text = inLab ? "Voltar a montar" : "Montar no laboratório";
        foreach (var old in _teams.GetChildren())
        {
            _teams.RemoveChild(old);
            old.QueueFree();
        }
        for (int t = 0; t < 2; t++)
        {
            var column = Ui.Column(4);
            var name = Ui.Text(Main.TeamNames[t], 22);
            name.AddThemeColorOverride("font_color", Main.TeamColors[t].Lightened(0.35f));
            column.AddChild(name);
            foreach (var kind in battle.Units.Where(u => u.Team == t).GroupBy(u => u.Def.Name))
                column.AddChild(Ui.Text($"{kind.Key}: {(kind.Count(u => u.Alive) is var left and > 0 ? $"{left} de {kind.Count()} de pé" : $"perdeu {kind.Count()}")}", 20));
            _teams.AddChild(column);
        }
        Visible = true;
    }
}
