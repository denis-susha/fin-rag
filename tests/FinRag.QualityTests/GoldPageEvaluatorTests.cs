using FinRag.Core;
using FinRag.Evals;
using Microsoft.Extensions.AI.Evaluation;

namespace FinRag.QualityTests;

public class GoldPageEvaluatorTests
{
    private static readonly EvalQuestion Question =
        new("q", "fact", "Сколько стоит?", "14,90 BYN", ["14,90"], [new EvalSource("gold.pdf", [1])]);

    private static RetrievedChunk Chunk(string file, int page) => new(0, 0, file, "", page, page, "", "", 0, null, null);

    private static async Task<EvaluationResult> Evaluate(string answer, params RetrievedChunk[] chunks) =>
        await new GoldPageEvaluator().EvaluateAsync(
            Question.Question, answer, additionalContext: [new GoldenContext(Question), new RetrievedContext(chunks)]);

    [Fact]
    public async Task Gold_page_on_second_place_and_cited()
    {
        var result = await Evaluate("14,90 BYN [2]", Chunk("other.pdf", 1), Chunk("gold.pdf", 1));

        Assert.True(result.Get<BooleanMetric>(GoldPageEvaluator.HitMetric).Value);
        Assert.Equal(2, result.Get<NumericMetric>(GoldPageEvaluator.RankMetric).Value);
        Assert.True(result.Get<BooleanMetric>(GoldPageEvaluator.CitationMetric).Value);
    }

    [Fact]
    public async Task Citation_of_another_page_fails()
    {
        var result = await Evaluate("14,90 BYN [1]", Chunk("other.pdf", 1), Chunk("gold.pdf", 1));
        Assert.False(result.Get<BooleanMetric>(GoldPageEvaluator.CitationMetric).Value);
    }
}
