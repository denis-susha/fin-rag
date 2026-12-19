using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace FinRag.Evals;

/// <summary>Вывод прогона: консоль, JSON с подробностями и строка в EXPERIMENTS.md.</summary>
public static partial class EvalReport
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private const string ExperimentsHeader = """
        # Эксперименты

        Каждая строка — один прогон `FinRag.Evals` на `eval/questions.jsonl` (30 вопросов; метрики поиска — по 27 вопросам, у которых есть эталонная страница).
        hit@k — доля вопросов, где в топ-k есть чанк с эталонными документом и страницей. Score = correct + 0.5·partial по оценке LLM-судьи.
        Колонку «Вывод» заполняем вручную после сравнения с предыдущим лучшим прогоном.

        | Дата | Эксперимент | Вариант | Поиск | k | hit@1 | hit@3 | hit@5 | hit@10 | MRR | Score | Correct | Faithful | Цитаты | Факты | Отказы ок | Ложн. отказы | Ответ, мс | Файл | Вывод |
        |---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|

        """;

    public static void PrintQuestion(QuestionResult r, bool withAnswer)
    {
        if (withAnswer && r.Answer is not null)
        {
            Console.WriteLine($"      ответ: {r.Answer.ReplaceLineEndings(" ")}");
            Console.WriteLine($"      судья: {r.Judge?.Verdict} faithful={r.Judge?.Faithful} — {r.Judge?.Comment}");
        }
        var answer = r.Answer is null ? "" :
            $" cite={Ok(r.CitationOk)} facts={Ok(r.KeyFactsOk)} judge={r.Judge?.Verdict ?? "-",-9} {r.AnswerMs,6} ms";
        Console.WriteLine($"  {r.Id} [{r.Type,-14}] gold@{Rank(r.GoldRank),-2} doc@{Rank(r.DocRank),-2}{answer}  {Truncate(r.Question, 60)}");
    }

    public static void PrintSummary(RunSummary s)
    {
        Console.WriteLine();
        Console.WriteLine($"поиск ({s.RetrievalQuestions} вопр.): hit@1={Percent(s.Hit1)} hit@3={Percent(s.Hit3)} hit@5={Percent(s.Hit5)} hit@10={Percent(s.Hit10)} " +
                          $"MRR={s.Mrr:F3} doc-hit@5={Percent(s.DocHit5)}  медиана {s.MedianRetrievalMs:F0} ms");
        if (s.CitationOk is not null)
            Console.WriteLine($"ответы: цитаты верны={Percent(s.CitationOk)} ключевые факты={Percent(s.KeyFactsOk)} " +
                              $"отказ где нужно={Percent(s.RefusalOk)} ложные отказы={Percent(s.FalseRefusals)}  медиана {s.MedianAnswerMs:F0} ms");
        if (s.AnswerScore is not null)
            Console.WriteLine($"судья: correct={Percent(s.Correct)} partial={Percent(s.Partial)} score={Percent(s.AnswerScore)} faithful={Percent(s.Faithful)}");
        Console.WriteLine("hit@5 по типам: " + ByType(s.Hit5ByType));
        if (s.AnswerScoreByType.Count > 0)
            Console.WriteLine("score по типам: " + ByType(s.AnswerScoreByType));
    }

    /// <summary>Пишет JSON прогона и строку в EXPERIMENTS.md; возвращает путь к JSON.</summary>
    public static async Task<string> SaveAsync(string dir, RunSummary summary, IReadOnlyList<QuestionResult> results, bool retrievalOnly)
    {
        Directory.CreateDirectory(dir);
        var name = $"{summary.Variant}_{summary.Mode}_k{summary.K}{(retrievalOnly ? "_retrieval" : "")}".ToLowerInvariant();
        var file = Path.Combine(dir, $"{summary.StartedAt:yyyyMMdd-HHmmss}_{UnsafeFileChars().Replace(name, "-")}.json");
        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(new { summary, results }, Json));

        var experiments = Path.Combine(dir, "EXPERIMENTS.md");
        var journal = File.Exists(experiments) ? await File.ReadAllTextAsync(experiments) : ExperimentsHeader;
        await File.WriteAllTextAsync(experiments, AddRow(journal, ExperimentRow(summary, Path.GetFileName(file))));
        return file;
    }

    /// <summary>Вставляет строку в конец таблицы прогонов: после неё в журнале идут разделы, написанные вручную.</summary>
    public static string AddRow(string journal, string row)
    {
        var newLine = journal.Contains("\r\n") ? "\r\n" : "\n";
        var at = journal.IndexOf("| Дата |", StringComparison.Ordinal);
        if (at < 0) at = journal.Length; // таблицы нет — дописываем в конец файла

        while (at < journal.Length && journal[at] == '|')
        {
            var end = journal.IndexOf('\n', at);
            at = end < 0 ? journal.Length : end + 1;
        }

        var before = journal[..at];
        if (before.Length > 0 && !before.EndsWith('\n')) before += newLine;
        return before + row + newLine + journal[at..];
    }

    private static string ExperimentRow(RunSummary s, string file)
    {
        string[] cells =
        [
            $"{s.StartedAt:yyyy-MM-dd HH:mm}", s.Label, $"`{s.Variant}`", s.Mode, $"{s.K}",
            Percent(s.Hit1), Percent(s.Hit3), Percent(s.Hit5), Percent(s.Hit10), $"{s.Mrr:F3}",
            Percent(s.AnswerScore), Percent(s.Correct), Percent(s.Faithful), Percent(s.CitationOk), Percent(s.KeyFactsOk),
            Percent(s.RefusalOk), Percent(s.FalseRefusals), s.MedianAnswerMs?.ToString("F0") ?? "—", $"[{file}]({file})",
        ];
        return $"| {string.Join(" | ", cells)} | |"; // последняя колонка — «Вывод», заполняется вручную
    }

    private static string ByType(Dictionary<string, double> values) =>
        string.Join(", ", values.Select(kv => $"{kv.Key}={Percent(kv.Value)}"));

    private static string Percent(double? v) => v is null ? "—" : $"{v.Value * 100:F0}%";
    private static string Rank(int? rank) => rank?.ToString() ?? "-";
    private static string Ok(bool? ok) => ok == true ? "ok" : "--";
    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    [GeneratedRegex("[^a-z0-9_.-]+")]
    private static partial Regex UnsafeFileChars();
}
