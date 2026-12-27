using System.Text.Json;

namespace FinRag.Evals;

/// <summary>Попарное сравнение двух прогонов: что исправилось, что сломалось и не случайность ли это.</summary>
public static class RunComparison
{
    public static void Print(string fileA, string fileB)
    {
        var (a, b) = (Load(fileA), Load(fileB));
        Compare("hit@1", a, b, r => r.GoldRank <= 1);
        Compare("hit@5", a, b, r => r.GoldRank <= 5);
        Compare("hit@10", a, b, r => r.GoldRank <= 10);
        if (a.Values.Concat(b.Values).Any(r => r.KeyFactsOk is null)) return; // прогон --retrieval-only
        Compare("key facts", a, b, r => r.KeyFactsOk == true);
        Compare("judge", a, b, r => r.Judge?.Verdict == JudgeVerdict.Correct);
    }

    private static void Compare(string name, Dictionary<string, QuestionResult> a, Dictionary<string, QuestionResult> b,
        Func<QuestionResult, bool> ok)
    {
        var ids = a.Keys.Intersect(b.Keys).Order().ToList();
        var won = ids.Where(id => !ok(a[id]) && ok(b[id])).ToList();
        var lost = ids.Where(id => ok(a[id]) && !ok(b[id])).ToList();
        Console.WriteLine($"{name,-10} +{won.Count} [{string.Join(",", won)}]  -{lost.Count} [{string.Join(",", lost)}]  p={SignTest(won.Count, lost.Count):F2}");
    }

    /// <summary>Двусторонний знаковый тест: вероятность такого перевеса, если варианты равны.</summary>
    public static double SignTest(int won, int lost)
    {
        var n = won + lost;
        double tail = 0, combinations = 1; // C(n, 0)
        for (var i = 0; i <= Math.Min(won, lost); i++)
        {
            tail += combinations;
            combinations = combinations * (n - i) / (i + 1);
        }
        return Math.Min(1, 2 * tail / Math.Pow(2, n));
    }

    private static Dictionary<string, QuestionResult> Load(string file)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(file));
        return json.RootElement.GetProperty("results").Deserialize<List<QuestionResult>>(EvalReport.Json)!.ToDictionary(r => r.Id);
    }
}
