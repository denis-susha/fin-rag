using System.Text;
using System.Text.RegularExpressions;

namespace FinRag.Core.Pdf;

public static partial class TextNormalizer
{
    /// <summary>Схлопывает пробелы, убирает управляющие символы и неразрывные пробелы.</summary>
    public static string Collapse(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            var c = ch is '\u00A0' or '\t' or '\r' or '\n' ? ' ' : ch;
            if (char.IsControl(c)) continue;
            sb.Append(c);
        }
        return Spaces().Replace(sb.ToString(), " ").Trim();
    }

    /// <summary>
    /// Склеивает фрагменты текста ячейки: перенос после дефиса («банков-» + «партнеров»)
    /// соединяется без пробела, остальное — через пробел.
    /// </summary>
    public static string JoinFragments(IEnumerable<string> parts)
    {
        var sb = new StringBuilder();
        foreach (var raw in parts)
        {
            var p = Collapse(raw);
            if (p.Length == 0) continue;
            if (sb.Length > 0 && sb[^1] != '-' && sb[^1] != '/') sb.Append(' ');
            sb.Append(p);
        }
        return sb.ToString();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
