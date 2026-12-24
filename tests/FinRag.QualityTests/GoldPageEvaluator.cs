using FinRag.Core.Answering;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.AI.Evaluation;

namespace FinRag.QualityTests;

public class GoldPageEvaluator : IEvaluator
{
    public const string HitMetric = "Gold page in context";
    public const string RankMetric = "Gold rank";
    public const string CitationMetric = "Citation is gold";
    public IReadOnlyCollection<string> EvaluationMetricNames => [HitMetric, RankMetric, CitationMetric];

    public ValueTask<EvaluationResult> EvaluateAsync(
        IEnumerable<ChatMessage> messages, ChatResponse modelResponse,
        ChatConfiguration? chatConfiguration = null,
        IEnumerable<EvaluationContext>? additionalContext = null,
        CancellationToken cancellationToken = default)
    {
        var chunks = additionalContext?.OfType<RetrievedContext>().SingleOrDefault()?.Chunks
            ?? throw new InvalidOperationException("Передайте RetrievedContext с фрагментами.");

        var golden = additionalContext?.OfType<GoldenContext>().SingleOrDefault()
            ?? throw new InvalidOperationException("Передайте GoldenContext в additionalContext.");
        var q = golden.Question;

        if (q.ExpectsRefusal) return ValueTask.FromResult(new EvaluationResult()); // искать нечего

        var index = chunks.ToList().FindIndex(q.IsGold);
        var cited = Citations.Parse(modelResponse.Text, chunks.Count);  

        return ValueTask.FromResult(new EvaluationResult(
            PassFail(HitMetric, index >= 0, index >= 0 ? $"место {index + 1}" : "страницы нет в контексте"),
            new NumericMetric(RankMetric, index >= 0 ? index + 1 : null),
            PassFail(CitationMetric, cited.Any(n => q.IsGold(chunks[n - 1])), $"ссылки: {string.Join(", ", cited)}")));
    }

    private static BooleanMetric PassFail(string name, bool ok, string reason) => new(name, ok, reason)
    {
        Interpretation = new EvaluationMetricInterpretation(
            ok ? EvaluationRating.Good : EvaluationRating.Unacceptable, failed: !ok, reason),
    };
}
