using System.Text.RegularExpressions;

namespace FinRag.Core.Answering;

/// <summary>Ссылки на фрагменты в тексте ответа: [1], [2, 3], [1; 4].</summary>
public static partial class Citations
{
    /// <summary>Номера фрагментов, на которые сослался ответ (только существующие).</summary>
    public static IReadOnlyList<int> Parse(string answer, int sourceCount) =>
        Group().Matches(answer)
            .SelectMany(m => m.Groups["n"].Captures)
            .Select(c => int.TryParse(c.Value, out var n) ? n : 0)
            .Where(n => n >= 1 && n <= sourceCount)
            .Distinct()
            .Order()
            .ToList();

    [GeneratedRegex(@"\[(?<n>\d+)(?:\s*[,;]\s*(?<n>\d+))*\]")]
    private static partial Regex Group();
}
