using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace IronGambit;

/// <summary>Lê o Markdown das fichas em blocos e converte o texto para BBCode. Só o que as fichas usam.</summary>
public static partial class Markdown
{
    public enum Kind { Heading, Text, Quote, List, Table, Code }

    /// <param name="Level">Nível do título.</param>
    /// <param name="Text">Texto cru; em código, o conteúdo.</param>
    /// <param name="Rows">Linhas da tabela, com o cabeçalho primeiro.</param>
    public sealed record Block(Kind Kind, string Text, int Level = 0, string[][]? Rows = null);

    [GeneratedRegex(@"^(#{1,6})\s+(.*)$")] private static partial Regex Title();
    [GeneratedRegex(@"^\s*([-*]|\d+\.)\s+")] private static partial Regex Item();
    [GeneratedRegex(@"`([^`]+)`|\*\*(.+?)\*\*|\*([^*]+)\*|!?\[([^\]]*)\]\([^)]*\)")] private static partial Regex Inline();

    public static List<Block> Parse(string text)
    {
        var blocks = new List<Block>();
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length;)
        {
            string line = lines[i];
            if (line.Trim().Length == 0) { i++; continue; }
            if (line.StartsWith("```"))
            {
                var code = new List<string>();
                for (i++; i < lines.Length && !lines[i].StartsWith("```"); i++) code.Add(lines[i]);
                i++;
                blocks.Add(new Block(Kind.Code, string.Join('\n', code)));
            }
            else if (Title().Match(line) is { Success: true } title)
            {
                blocks.Add(new Block(Kind.Heading, title.Groups[2].Value, title.Groups[1].Length));
                i++;
            }
            else if (line.StartsWith('|'))
            {
                var rows = new List<string[]>();
                for (; i < lines.Length && lines[i].StartsWith('|'); i++)
                {
                    string[] cells = [.. lines[i].Trim().Trim('|').Split('|').Select(c => c.Trim())];
                    if (!cells.All(c => c.Length > 0 && c.All(k => k is '-' or ':'))) rows.Add(cells);
                }
                blocks.Add(new Block(Kind.Table, "", 0, [.. rows]));
            }
            else if (line.StartsWith('>'))
            {
                var quote = new List<string>();
                for (; i < lines.Length && lines[i].StartsWith('>'); i++) quote.Add(lines[i].TrimStart('>', ' '));
                blocks.Add(new Block(Kind.Quote, string.Join(' ', quote)));
            }
            else if (Item().IsMatch(line))
            {
                // Uma linha recuada continua o item de cima.
                var items = new List<string>();
                for (; i < lines.Length && lines[i].Trim().Length > 0 && (Item().IsMatch(lines[i]) || lines[i].StartsWith(' ')); i++)
                    if (Item().IsMatch(lines[i])) items.Add(lines[i]);
                    else items[^1] += " " + lines[i].Trim();
                blocks.Add(new Block(Kind.List, string.Join('\n', items)));
            }
            else
            {
                var words = new List<string>();
                for (; i < lines.Length && lines[i].Trim().Length > 0 && !lines[i].StartsWith("```") && !lines[i].StartsWith('|') && !lines[i].StartsWith('#') && !Item().IsMatch(lines[i]); i++)
                    words.Add(lines[i].Trim());
                blocks.Add(new Block(Kind.Text, string.Join(' ', words)));
            }
        }
        return blocks;
    }

    /// <summary>Negrito, itálico, código e links; um link vira só o texto dele.</summary>
    public static string ToBbCode(string text)
    {
        var result = new StringBuilder();
        int at = 0;
        foreach (Match m in Inline().Matches(text))
        {
            result.Append(Escape(text[at..m.Index]));
            at = m.Index + m.Length;
            if (m.Groups[1].Success) result.Append($"[color={Palette.Code(Palette.Link)}]{Escape(m.Groups[1].Value)}[/color]");
            else if (m.Groups[2].Success) result.Append($"[b]{ToBbCode(m.Groups[2].Value)}[/b]");
            else if (m.Groups[3].Success) result.Append($"[i]{ToBbCode(m.Groups[3].Value)}[/i]");
            else result.Append($"[color={Palette.Code(Palette.Link)}]{Escape(m.Groups[4].Value)}[/color]");
        }
        return result.Append(Escape(text[at..])).ToString();
    }

    public static string ListToBbCode(string items)
    {
        var lines = new List<string>();
        foreach (string item in items.Split('\n'))
        {
            string mark = Item().Match(item).Value.Trim(), body = Item().Replace(item, "", 1);
            string indent = new('\u2003', (item.Length - item.TrimStart().Length) / 2);
            if (body.StartsWith("[ ] ")) lines.Add($"{indent}[color={Palette.Code(Palette.Warn)}]Falta[/color]\u2003{ToBbCode(body[4..])}");
            else if (body.StartsWith("[x] ") || body.StartsWith("[X] ")) lines.Add($"{indent}[color={Palette.Code(Palette.Good)}]Feito[/color]\u2003{ToBbCode(body[4..])}");
            else lines.Add($"{indent}[color={Palette.Code(Palette.Bullet)}]{(mark is "-" or "*" ? "•" : mark)}[/color] {ToBbCode(body)}");
        }
        return string.Join('\n', lines);
    }

    /// <summary>O texto sem marcação.</summary>
    public static string Plain(string text) => Inline().Replace(text, m => Enumerable.Range(1, 4).Select(i => m.Groups[i]).First(g => g.Success).Value);

    private static string Escape(string text) => text.Replace("[", "[lb]");
}
