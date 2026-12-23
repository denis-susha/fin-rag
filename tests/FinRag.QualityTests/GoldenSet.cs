using System.Text.Json;
using FinRag.Core;
using FinRag.Evals;
using Microsoft.Extensions.AI.Evaluation;

namespace FinRag.QualityTests;

public static class GoldenSet
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public static IReadOnlyList<EvalQuestion> Load() =>
        File.ReadLines(RepoPaths.Resolve("eval/questions.jsonl"))
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => JsonSerializer.Deserialize<EvalQuestion>(l, Json)!)
            .ToList();
}

/// <summary>Эталон вопроса: так свои оценщики узнают, с чем сравнивать.</summary>
public sealed class GoldenContext(EvalQuestion question) : EvaluationContext("Эталон", question.Answer)
{
    public EvalQuestion Question { get; } = question;
}
