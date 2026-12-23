using FinRag.Core.Answering;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.AI.Evaluation;

namespace FinRag.QualityTests;

/// <summary>LLM-судья с одним вопросом: совпадает ли ответ с эталоном. Отказы проверяет код.</summary>
public sealed class CorrectnessEvaluator : IEvaluator
{
    public const string MetricName = "Correctness";
    public IReadOnlyCollection<string> EvaluationMetricNames => [MetricName];

    private const string Prompt = """
        Ты проверяешь ответ системы по банковским тарифам. Сравни его с эталоном.
        pass: все ключевые факты эталона (суммы, проценты, условия, отрицания) есть в ответе и совпадают.
              Лишние подробности допустимы.
        fail: хотя бы один ключевой факт отличается, пропущен или перевёрнут.
        verdict: только "pass" или "fail". comment: одно предложение с причиной.
        """;

    public async ValueTask<EvaluationResult> EvaluateAsync(
        IEnumerable<ChatMessage> messages, ChatResponse modelResponse,
        ChatConfiguration? chatConfiguration = null,
        IEnumerable<EvaluationContext>? additionalContext = null,
        CancellationToken cancellationToken = default)
    {
        var golden = additionalContext?.OfType<GoldenContext>().SingleOrDefault()
            ?? throw new InvalidOperationException("Передайте GoldenContext в additionalContext.");
        var q = golden.Question;
        var answer = modelResponse.Text;

        if (q.ExpectsRefusal || AnswerService.IsRefusal(answer))
        {
            var bothRefuse = q.ExpectsRefusal && AnswerService.IsRefusal(answer);
            return Result(bothRefuse, bothRefuse ? "верный отказ" : "ложный отказ или выдуманный ответ");
        }

        var client = chatConfiguration?.ChatClient
            ?? throw new InvalidOperationException("Передайте ChatConfiguration с клиентом судьи.");
        var response = await client.GetResponseAsync<Verdict>(
            [
                new(ChatRole.System, Prompt),
                new(ChatRole.User, $"Вопрос: {q.Question}\n\nЭталон: {q.Answer}\n\nОтвет системы: {answer}"),
            ],
            new ChatOptions { Temperature = 0 }, cancellationToken: cancellationToken);

        // Не JSON, verdict = null или не pass/fail: оценки нет, а не fail.
        var verdict = response.TryGetResult(out var v) ? v.verdict?.Trim().ToLowerInvariant() : null;
        if (verdict is not ("pass" or "fail"))
            return Inconclusive($"Судья вернул не pass/fail: {response.Text}");
        return Result(verdict == "pass", v!.comment);
    }

    private static EvaluationResult Result(bool ok, string reason) => new(new BooleanMetric(MetricName, ok, reason)
    {
        Interpretation = new EvaluationMetricInterpretation(
            ok ? EvaluationRating.Good : EvaluationRating.Unacceptable, failed: !ok, reason),
    });

    private static EvaluationResult Inconclusive(string reason)
    {
        var metric = new BooleanMetric(MetricName, value: null, reason)
        {
            Interpretation = new EvaluationMetricInterpretation(EvaluationRating.Inconclusive, failed: true, reason),
        };
        metric.AddDiagnostics(EvaluationDiagnostic.Error(reason));
        return new EvaluationResult(metric);
    }

    private sealed record Verdict(string verdict, string comment);
}