using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>O que o jogador montou no hangar: cor do esquadrão, apelidos e tecnologias. Fica salvo entre as partidas.</summary>
public sealed class Loadout
{
    private const string Path = "user://lab.json";

    public int Color { get; set; }
    public Dictionary<string, string> Names { get; set; } = [];
    public Dictionary<string, List<string>> Techs { get; set; } = [];

    public Color Paint => Palette.Squad[Mathf.Clamp(Color, 0, Palette.Squad.Length - 1)].Color;

    public bool Has(TechDef tech) => Techs.TryGetValue(tech.Unit, out var list) && list.Contains(tech.Id);

    /// <summary>Instala ou retira. Com as vagas cheias, sai a mais antiga.</summary>
    public void Toggle(TechDef tech)
    {
        if (!Techs.TryGetValue(tech.Unit, out var list)) Techs[tech.Unit] = list = [];
        if (list.Remove(tech.Id)) return;
        if (list.Count >= TechDef.Slots) list.RemoveAt(0);
        list.Add(tech.Id);
    }

    public UnitDef Apply(UnitDef def, IEnumerable<TechDef> techs) =>
        techs.Where(t => t.Unit == def.Id && Has(t)).Aggregate(def, (current, tech) => tech.Apply(current));

    // A verificação automática não lê nem grava o que é do jogador.
    public static Loadout Load()
    {
        if (Automation.Running || !FileAccess.FileExists(Path)) return new Loadout();
        try
        {
            return JsonSerializer.Deserialize<Loadout>(FileAccess.GetFileAsString(Path)) ?? new Loadout();
        }
        catch (JsonException)
        {
            return new Loadout();
        }
    }

    public void Save()
    {
        if (Automation.Running) return;
        using var file = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
        file?.StoreString(JsonSerializer.Serialize(this));
    }
}
