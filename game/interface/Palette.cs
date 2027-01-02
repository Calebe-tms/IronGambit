using Godot;

namespace IronGambit;

/// <summary>
/// As cores da interface, dos times, das raças e do mapa em 2D, e o único lugar em que elas são escritas: a tela usa o nome.
/// Luz de cena e pintura de modelo não são interface e ficam com quem as faz.
/// </summary>
public static class Palette
{
    // Texto e avisos.
    public static readonly Color Highlight = new("ffd23c"), Faint = new("9aa7b6"), Good = new("7ddc7a"), Warn = new("e0a04a"), Accent = new("3f8cff");
    public static readonly Color OnHighlight = new("1a1a1a"), Link = new("9fd0ff"), Bullet = new("8a97a8"), Missing = new("5d6876"), CodeText = new("c9d4e0");
    /// <summary>Contorno do texto escrito por cima do mapa.</summary>
    public static readonly Color Outline = new(0, 0, 0, 0.85f);

    // Fundos, do mais escuro ao mais claro.
    public static readonly Color Well = new("0c1014"), Bar = new("0c1015"), Field = new("0f1318"), Page = new("10141a"), Plan = new("14100d");
    public static readonly Color Surface = new("151a21"), Panel = new("151a21f2"), SurfaceAlt = new("1a2028");
    /// <summary>Escurece a tela atrás de uma janela.</summary>
    public static readonly Color Shade = new(0.03f, 0.04f, 0.05f, 0.9f);

    // Botões e bordas.
    public static readonly Color Button = new("242c37"), ButtonHover = new("303b49"), ButtonDown = new("1b222b"), ButtonOff = new("1a1f26"), ButtonChosen = new(0.1f, 0.1f, 0.1f, 0.9f);
    public static readonly Color Border = new("2f3946"), ButtonBorder = new("38434f"), ButtonBorderHover = new("5a6a7c"), ButtonBorderOff = new("262e38");

    /// <summary>Lado azul e lado vermelho.</summary>
    public static readonly Color[] Teams = [new("2f74e6"), new("cc3a20")];
    public static readonly Color LifeBack = new(0, 0, 0, 0.7f);

    /// <summary>As cores que o jogador pode dar ao esquadrão.</summary>
    public static readonly (string Name, Color Color)[] Squad =
    [
        ("Azul", new("2f74e6")), ("Ciano", new("14b8c4")), ("Verde", new("3f9e4a")),
        ("Violeta", new("8457d6")), ("Ouro", new("c9971f")), ("Branco", new("c9d1dc")),
    ];
    /// <summary>A cor escolhida pelo jogador; uma posição que não existe mais vira a mais próxima.</summary>
    public static Color SquadColor(int index) => Squad[Mathf.Clamp(index, 0, Squad.Length - 1)].Color;

    public static Color Race(string race) => race switch { "Nhar'ek" => new("9be564"), "Vorrak" => new("e2785c"), _ => new("9dbdff") };

    /// <summary>O chão pintado dos mapas em 2D.</summary>
    public static class Map
    {
        public static readonly Color Outside = new("241c17"), Rock = new("4a3425"), Floor = new("8f6c46"), Road = new("c9ad80"), Trail = new("ab8c62");
        public static readonly Color Wall = new("b9b2a4"), Building = new("6f7c8a"), Cargo = new("b08a3a"), Landmark = new("3a8f9c"), Nest = new("a8321f"), Hive = new("8a37b8");

        /// <summary>O tom de cada tipo de mancha de data/territorio.json.</summary>
        public static Color Patch(string kind) => kind switch { "naves" => new("5f7482"), "mina" => new("b08a3a"), "ruinas" => new("a8553a"), _ => new("6e5540") };
    }

    /// <summary>As marcas por cima do mapa e do minimapa.</summary>
    public static class Mark
    {
        public static readonly Color Order = new("7dff9a"), Place = new("43c6d8"), Nest = new("e0402a"), Hive = new("b04be0"), Base = new("2f74e6");
        public static readonly Color Back = new(0.03f, 0.025f, 0.02f, 0.96f);
    }

    /// <summary>A cor no formato dos textos com marcação.</summary>
    public static string Code(Color color) => "#" + color.ToHtml(false);
}
