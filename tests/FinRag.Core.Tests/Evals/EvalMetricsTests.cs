using FinRag.Evals;

namespace FinRag.Core.Tests.Evals;

public class EvalMetricsTests
{
    private static readonly EvalOptions Options = new() { Variant = "v", Mode = SearchMode.Hybrid, K = 12, Label = "test", UseJudge = true };

    private static QuestionResult Result(int? goldRank, string? verdict = null, bool expectsRefusal = false, bool refused = false) => new()
    {
        Id = "q", Type = "fact", Question = "?", Retrieved = [],
        GoldRank = goldRank, ExpectsRefusal = expectsRefusal,
        Answer = verdict is null ? null : "ответ", AnswerMs = 10, Refused = refused,
        Judge = verdict is null ? null : new JudgeVerdict { Verdict = verdict },
    };

    private static RunSummary Summarize(params QuestionResult[] results) =>
        EvalMetrics.Summarize(results, Options, "chat", "judge", DateTimeOffset.UnixEpoch);

    [Fact]
    public void Retrieval_metrics_ignore_questions_without_gold_source()
    {
        var s = Summarize(Result(1), Result(4), Result(null), Result(null, expectsRefusal: true));

        Assert.Equal(3, s.RetrievalQuestions);
        Assert.Equal(1 / 3.0, s.Hit1, 6);
        Assert.Equal(2 / 3.0, s.Hit5, 6);
        Assert.Equal((1 + 0.25) / 3, s.Mrr, 6);
    }

    [Fact]
    public void Answer_metrics_are_null_when_there_are_no_answers()
    {
        var s = Summarize(Result(1));
        Assert.Null(s.AnswerScore);
        Assert.Null(s.RefusalOk);
        Assert.Null(s.MedianAnswerMs);
    }

    [Fact]
    public void Score_counts_partial_as_half_and_refusals_are_split()
    {
        var s = Summarize(
            Result(1, JudgeVerdict.Correct), Result(1, JudgeVerdict.Partial),
            Result(1, JudgeVerdict.Incorrect, refused: true), Result(null, JudgeVerdict.Correct, expectsRefusal: true, refused: true));

        Assert.Equal(2.5 / 4, s.AnswerScore);
        Assert.Equal(1, s.RefusalOk);
        Assert.Equal(1 / 3.0, s.FalseRefusals!.Value, 6);
    }
}
