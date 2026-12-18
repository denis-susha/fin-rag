namespace FinRag.Evals;

/// <summary>Метрики одного прогона.</summary>
public static class EvalMetrics
{
    public static RunSummary Summarize(
        IReadOnlyList<QuestionResult> results, EvalOptions options, string chatModel, string judgeModel, DateTimeOffset startedAt)
    {
        var withGold = results.Where(r => !r.ExpectsRefusal).ToList();
        var answered = results.Where(r => r.Answer is not null).ToList();
        var judged = answered.Where(r => r.Judge is not null).ToList();

        return new RunSummary
        {
            Label = options.Label,
            Variant = options.Variant,
            Mode = options.Mode.ToString().ToLowerInvariant(),
            K = options.K,
            ChatModel = options.RetrievalOnly ? "-" : chatModel,
            JudgeModel = options.UseJudge ? judgeModel : "-",
            StartedAt = startedAt,
            Questions = results.Count,
            RetrievalQuestions = withGold.Count,

            Hit1 = HitAt(withGold, 1),
            Hit3 = HitAt(withGold, 3),
            Hit5 = HitAt(withGold, 5),
            Hit10 = HitAt(withGold, 10),
            Mrr = Average(withGold, r => r.GoldRank is { } rank ? 1.0 / rank : 0) ?? 0,
            DocHit5 = Share(withGold, r => r.DocRank <= 5) ?? 0,

            Correct = Share(judged, r => r.Judge!.Verdict == JudgeVerdict.Correct),
            Partial = Share(judged, r => r.Judge!.Verdict == JudgeVerdict.Partial),
            AnswerScore = Average(judged, Score),
            Faithful = Share(judged, r => r.Judge!.Faithful),
            CitationOk = Share(answered, r => r.CitationOk == true),
            KeyFactsOk = Share(answered, r => r.KeyFactsOk == true),
            RefusalOk = Share(answered.Where(r => r.ExpectsRefusal), r => r.Refused == true),
            FalseRefusals = Share(answered.Where(r => !r.ExpectsRefusal), r => r.Refused == true),

            MedianRetrievalMs = Median(results.Select(r => (double)r.RetrievalMs)) ?? 0,
            MedianAnswerMs = Median(answered.Select(r => (double)r.AnswerMs!.Value)),
            AnswerScoreByType = ByType(judged, g => Average(g, Score) ?? 0),
            Hit5ByType = ByType(withGold, g => HitAt(g, 5)),
        };
    }

    private static double Score(QuestionResult r) => r.Judge?.Verdict switch
    {
        JudgeVerdict.Correct => 1,
        JudgeVerdict.Partial => 0.5,
        _ => 0,
    };

    private static double HitAt(IEnumerable<QuestionResult> results, int k) => Share(results, r => r.GoldRank <= k) ?? 0;

    /// <summary>Доля результатов с признаком; null — считать не на чем.</summary>
    private static double? Share(IEnumerable<QuestionResult> results, Func<QuestionResult, bool> predicate) =>
        Average(results, r => predicate(r) ? 1 : 0);

    private static double? Average(IEnumerable<QuestionResult> results, Func<QuestionResult, double> value) =>
        results.Select(r => (double?)value(r)).Average();

    private static double? Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? null : sorted[sorted.Count / 2];
    }

    private static Dictionary<string, double> ByType(IEnumerable<QuestionResult> results, Func<IEnumerable<QuestionResult>, double> metric) =>
        results.GroupBy(r => r.Type).ToDictionary(g => g.Key, g => Math.Round(metric(g), 3));
}
