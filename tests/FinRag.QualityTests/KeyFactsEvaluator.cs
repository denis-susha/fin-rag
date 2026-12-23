using FinRag.Core.Answering;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.AI.Evaluation;
using System.Text.RegularExpressions;

namespace FinRag.QualityTests;

public sealed class KeyFactsEvaluator : IEvaluator
{
    public const string MetricName = "Key facts";
    public IReadOnlyCollection<string> EvaluationMetricNames => [MetricName];

    public ValueTask<EvaluationResult> EvaluateAsync(
        IEnumerable<ChatMessage> messages, ChatResponse modelResponse,
        ChatConfiguration? chatConfiguration = null,
        IEnumerable<EvaluationContext>? additionalContext = null,
        CancellationToken cancellationToken = default)
    {
        var golden = additionalContext?.OfType<GoldenContext>().SingleOrDefault()
            ?? throw new InvalidOperationException("Передайте GoldenContext в additionalContext.");
        var q = golden.Question;
        var answer = modelResponse.Text;

        var missing = q.KeyFacts
            .Where(f => !f.Split('|').Any(v => Normalize(answer).Contains(Normalize(v)))).ToList();
        var ok = q.ExpectsRefusal ? AnswerService.IsRefusal(answer) : missing.Count == 0;
        var reason = ok ? "все ключевые факты на месте" : $"не найдено: {string.Join("; ", missing)}";
        
        var metric = new BooleanMetric(MetricName, ok, reason)
        {
            Interpretation = new EvaluationMetricInterpretation(
                ok ? EvaluationRating.Good : EvaluationRating.Unacceptable, failed: !ok, reason),
        };
        return ValueTask.FromResult(new EvaluationResult(metric));
    }
    
    private static string Normalize(string s) => Regex.Replace(s.ToLowerInvariant(), @"\s", "");
}
