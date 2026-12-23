using System.Text.Json;
using FinRag.Core;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.AI.Evaluation;
using Microsoft.Extensions.AI.Evaluation.Quality;
using Microsoft.Extensions.AI.Evaluation.Reporting;
using Microsoft.Extensions.AI.Evaluation.Reporting.Storage;
using OllamaSharp;
using OllamaSharp.Models;

namespace FinRag.QualityTests;

/// <summary>Оценивает уже сохранённые ответы прогона: ни Postgres, ни генерация не нужны.</summary>
[Trait("Category", "Quality")]
public class SavedAnswersTests
{
    private const string Run = "eval/results/20261215-102155_rows-1200-o200-hdr_hybrid_k12.json";

    private static readonly ReportingConfiguration Reporting = DiskBasedReportingConfiguration.Create(
        storageRootPath: RepoPaths.Resolve("eval/meai"),
        evaluators: [new KeyFactsEvaluator(), new CorrectnessEvaluator(), new EquivalenceEvaluator()],
        chatConfiguration: new ChatConfiguration(JudgeClient()),
        enableResponseCaching: true,
        executionName: $"saved-{DateTime.Now:yyyyMMdd-HHmmss}");

    public static TheoryData<string> Ids => new(Answers().Keys);

    [Theory, MemberData(nameof(Ids))]
    public async Task Saved_answer_is_scored(string id)
    {
        var question = GoldenSet.Load().Single(q => q.Id == id);

        await using var run = await Reporting.CreateScenarioRunAsync($"mini-rag.{question.Type}.{id}");
        var result = await run.EvaluateAsync(
            question.Question, Answers()[id],
            additionalContext: [new GoldenContext(question), new EquivalenceEvaluatorContext(question.Answer)]);

        // Тест падает, только если оценка не посчиталась. Качество смотрим в отчёте.
        // Исключение оценщика ScenarioRun превращает в метрику с ошибкой в Diagnostics и без Interpretation.
        Assert.DoesNotContain(result.Metrics.Values, m =>
            m.Interpretation?.Rating == EvaluationRating.Inconclusive ||
            m.ContainsDiagnostics(d => d.Severity == EvaluationDiagnosticSeverity.Error));
    }

    private static Dictionary<string, string> Answers()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(RepoPaths.Resolve(Run)));
        return json.RootElement.GetProperty("results").EnumerateArray()
            .ToDictionary(r => r.GetProperty("id").GetString()!, r => r.GetProperty("answer").GetString()!);
    }

    /// <summary>Встроенные оценщики сами не задают num_ctx, и Ollama молча обрежет длинный промпт.</summary>
    internal static IChatClient JudgeClient()
    {
        var rag = new RagOptions();
        return ((IChatClient)OllamaClients.Create(rag, rag.JudgeModel)).AsBuilder()
            .ConfigureOptions(o => o.AddOllamaOption(OllamaOption.NumCtx, rag.NumCtx))
            .Build();
    }
}
