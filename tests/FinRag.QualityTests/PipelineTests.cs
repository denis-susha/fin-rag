using FinRag.Core;
using FinRag.Core.Answering;
using FinRag.Core.Retrieval;
using Microsoft.Extensions.AI.Evaluation;
using Microsoft.Extensions.AI.Evaluation.Quality;
using Microsoft.Extensions.AI.Evaluation.Reporting;
using Microsoft.Extensions.AI.Evaluation.Reporting.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinRag.QualityTests;

/// <summary>Весь пайплайн на золотом наборе. Нужны Postgres с индексом и Ollama.</summary>
[Trait("Category", "Pipeline")]
public class PipelineTests
{
    private static readonly ServiceProvider Services = new ServiceCollection()
        .AddFinRag(new ConfigurationBuilder()
            .AddJsonFile(RepoPaths.Resolve("src/FinRag.Api/appsettings.json")).Build())
        .BuildServiceProvider();

    private static readonly ReportingConfiguration Reporting = DiskBasedReportingConfiguration.Create(
        storageRootPath: RepoPaths.Resolve("eval/meai"),
        evaluators: [new GoldPageEvaluator(), new KeyFactsEvaluator(), new EquivalenceEvaluator(), new GroundednessEvaluator()],
        chatConfiguration: new ChatConfiguration(SavedAnswersTests.JudgeClient()),
        executionName: $"pipeline-{DateTime.Now:yyyyMMdd-HHmmss}");

    public static TheoryData<string> Ids => new(GoldenSet.Load().Select(q => q.Id));

    [Theory, MemberData(nameof(Ids))]
    public async Task Question_is_answered_and_scored(string id)
    {
        var question = GoldenSet.Load().Single(q => q.Id == id);

        var chunks = await Services.GetRequiredService<HybridRetriever>()
            .SearchAsync(question.Question, SearchMode.Hybrid, 12, "rows-1200-o200-hdr");
        var answer = await Services.GetRequiredService<AnswerService>().AnswerAsync(question.Question, chunks);

        await using var run = await Reporting.CreateScenarioRunAsync($"mini-rag.{question.Type}.{id}");
        var result = await run.EvaluateAsync(question.Question, answer, additionalContext:
        [
            new GoldenContext(question),
            new RetrievedContext(chunks),
            new EquivalenceEvaluatorContext(question.Answer),
            new GroundednessEvaluatorContext(PromptBuilder.BuildContext(chunks)),
        ]);

        // Как в SavedAnswersTests: тест падает, только если оценка не посчиталась. Качество смотрим в отчёте.
        Assert.DoesNotContain(result.Metrics.Values, m =>
            m.Interpretation?.Rating == EvaluationRating.Inconclusive ||
            m.ContainsDiagnostics(d => d.Severity == EvaluationDiagnosticSeverity.Error));
    }
}
