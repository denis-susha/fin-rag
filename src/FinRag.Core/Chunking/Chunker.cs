using System.Text;
using System.Text.RegularExpressions;

namespace FinRag.Core.Chunking;

public sealed record ChunkingOptions
{
    /// <summary>Максимальная длина чанка в символах (~3.5 символа на токен bge-m3 для русского).</summary>
    public int MaxChars { get; init; } = 1200;
    /// <summary>Сколько символов из хвоста предыдущего чанка повторить в начале следующего (целыми строками).</summary>
    public int OverlapChars { get; init; } = 200;
    /// <summary>Добавлять контекстный заголовок «документ › подраздел».</summary>
    public bool IncludeHeader { get; init; } = true;
}

/// <summary>
/// Режет страницы на чанки по целым строкам (строка таблицы не разрывается),
/// с перекрытием; чанк не пересекает границу страницы. Слишком длинные строки
/// (абзацы примечаний) режутся по предложениям.
/// </summary>
public static partial class Chunker
{
    public static IReadOnlyList<Chunk> Split(string title, IReadOnlyList<PageText> pages, ChunkingOptions o)
    {
        var chunks = new List<Chunk>();
        string? section = null;

        foreach (var page in pages)
        {
            var current = new List<string>();
            var currentLen = 0; // с учётом перевода строки после каждой строки
            var chunkSection = section;

            foreach (var rawLine in page.Lines)
            {
                if (IsSectionHeading(rawLine))
                {
                    // Новый подраздел начинается с нового чанка, без перекрытия со старым.
                    if (currentLen > o.MaxChars / 3) Flush(overlap: 0);
                    section = Truncate(rawLine.TrimEnd(':'), 120);
                    if (current.Count == 0) chunkSection = section;
                }

                foreach (var line in SplitLong(rawLine, o.MaxChars))
                {
                    var room = o.MaxChars - line.Length - 1;
                    // Перекрытие ужимается, если вместе с новой строкой не помещается в MaxChars.
                    if (currentLen > room && current.Count > 0) Flush(Math.Min(o.OverlapChars, room));
                    current.Add(line);
                    currentLen += line.Length + 1;
                }
            }
            Flush(overlap: 0);

            void Flush(int overlap)
            {
                if (current.Count == 0) return;
                var header = o.IncludeHeader ? BuildHeader(title, chunkSection) : string.Empty;
                chunks.Add(new Chunk(chunks.Count, page.PageNumber, page.PageNumber, header, string.Join("\n", current)));

                current = Tail(current, overlap);
                currentLen = current.Sum(l => l.Length + 1);
                chunkSection = section;
            }
        }
        return chunks;
    }

    /// <summary>Последние строки чанка суммарной длиной до maxChars; весь чанк целиком не возвращается никогда.</summary>
    private static List<string> Tail(List<string> lines, int maxChars)
    {
        var start = lines.Count;
        var length = 0;
        while (start > 1 && length + lines[start - 1].Length <= maxChars)
        {
            start--;
            length += lines[start].Length + 1;
        }
        return lines[start..];
    }

    /// <summary>Название документа: первая «шапка» на первой странице («Подраздел 8.20. …», «Раздел 3 "…"», «Условия …»).</summary>
    public static string DetectTitle(IReadOnlyList<PageText> pages, string fallback)
    {
        var head = pages.Where(p => p.Lines.Count > 0).Take(1).SelectMany(p => p.Lines.Take(6)).ToList();
        foreach (var line in head)
        {
            var m = TitleHeading().Match(line);
            if (m.Success) return Truncate(line[m.Index..], 200);
        }
        var upper = head.FirstOrDefault(l => l.Length >= 10 && !l.Contains('|') && l.Count(char.IsLetter) > 0
                                             && l.Where(char.IsLetter).All(char.IsUpper));
        return upper is not null ? Truncate(upper, 200) : fallback;
    }

    public static string BuildHeader(string title, string? section) =>
        section is null || title.Contains(section, StringComparison.Ordinal) ? title : $"{title} › {section}";

    public static bool IsSectionHeading(string line) =>
        line.Length <= 160 && !line.Contains(" | ") && SectionHeading().IsMatch(line);

    private static IEnumerable<string> SplitLong(string line, int max)
    {
        if (line.Length <= max) { yield return line; yield break; }
        var sb = new StringBuilder();
        foreach (var sentence in SentenceSplit().Split(line))
        {
            if (sb.Length > 0 && sb.Length + sentence.Length + 1 > max)
            {
                yield return sb.ToString();
                sb.Clear();
            }
            if (sentence.Length > max) // нет точек — режем по словам
            {
                foreach (var piece in HardWrap(sentence, max)) yield return piece;
                continue;
            }
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(sentence);
        }
        if (sb.Length > 0) yield return sb.ToString();
    }

    private static IEnumerable<string> HardWrap(string s, int max)
    {
        var sb = new StringBuilder();
        foreach (var word in s.Split(' '))
        {
            if (sb.Length > 0 && sb.Length + word.Length + 1 > max) { yield return sb.ToString(); sb.Clear(); }
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(word);
        }
        if (sb.Length > 0) yield return sb.ToString();
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n].TrimEnd() + "…";

    // После «.», «;» и пробела, перед заглавной/цифрой/кавычкой/маркером — граница предложения.
    [GeneratedRegex(@"(?<=[.;])\s+(?=[А-ЯЁA-Z0-9«""\-–—])")]
    private static partial Regex SentenceSplit();

    [GeneratedRegex(@"(?:Подраздел|Раздел|РАЗДЕЛ)\s+[\dIVXLC]+|^Условия\s|^ИНФОРМАЦИЯ\s")]
    private static partial Regex TitleHeading();

    // «3.2. Операции с использованием карточек», «Раздел 1. ОБЩИЕ ПОЛОЖЕНИЯ», «Примечания к подразделу 3.2:»
    [GeneratedRegex(@"^(\d+\.\d+\.?\s+[А-ЯЁA-Z]|(Раздел|РАЗДЕЛ)\s+[\dIVXLC]+\.?\s|Примечани[ея]\b)")]
    private static partial Regex SectionHeading();
}
