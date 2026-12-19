using System.Diagnostics;
using System.Text.RegularExpressions;
using FinRag.Core;
using FinRag.Core.Answering;
using FinRag.Core.Retrieval;

namespace FinRag.Evals;

/// <summary>Прогоняет один вопрос через поиск, генерацию и проверки.</summary>
public sealed partial class EvalRunner(HybridRetriever retriever, AnswerService answers, Judge judge, EvalOptions options)
{
    /// <summary>Глубина, на которой считаются hit@k и MRR.</summary>
    private const int RetrievalDepth = 10;

    public async Task<(QuestionResult Result, IReadOnlyList<RetrievedChunk> Context)> RunAsync(EvalQuestion q)
    {
        var sw = Stopwatch.StartNew();
        var hits = await retriever.SearchAsync(q.Question, options.Mode, Math.Max(RetrievalDepth, options.K), options.Variant);
        var retrievalMs = sw.ElapsedMilliseconds;

        var retrieved = hits.Take(RetrievalDepth)
            .Select((c, i) => new RetrievedRef(i + 1, c.FileName, c.PageFrom, c.Score, c.VectorRank, c.FtsRank, q.IsGold(c)))
            .ToList();
        var context = hits.Take(options.K).ToList();

        var result = new QuestionResult
        {
            Id = q.Id,
            Type = q.Type,
            Question = q.Question,
            ExpectsRefusal = q.ExpectsRefusal,
            GoldRank = retrieved.FirstOrDefault(r => r.Gold)?.Rank,
            DocRank = retrieved.FirstOrDefault(r => q.Sources.Any(s => s.Doc == r.Doc))?.Rank,
            SourceRecall = SourceRecall(q, context),
            Retrieved = retrieved,
            RetrievalMs = retrievalMs,
        };
        return (options.RetrievalOnly ? result : await AnswerAsync(q, context, result), context);
    }

    private async Task<QuestionResult> AnswerAsync(EvalQuestion q, List<RetrievedChunk> context, QuestionResult result)
    {
        var sw = Stopwatch.StartNew();
        var answer = await answers.AnswerAsync(q.Question, context);
        var answerMs = sw.ElapsedMilliseconds;

        var citations = Citations.Parse(answer, context.Count);
        var refused = AnswerService.IsRefusal(answer);
        return result with
        {
            Answer = answer,
            AnswerMs = answerMs,
            Citations = citations,
            CitationOk = q.ExpectsRefusal ? refused : citations.Any(n => q.IsGold(context[n - 1])),
            KeyFactsOk = q.ExpectsRefusal ? refused : ContainsAll(answer, q.KeyFacts),
            Refused = refused,
            Judge = options.UseJudge ? await JudgeAsync(q, answer, refused, context) : null,
        };
    }

    /// <summary>Отказ проверяется детерминированно: 7B-судья иногда засчитывает «нет ответа» как верный ответ.</summary>
    private async Task<JudgeVerdict> JudgeAsync(EvalQuestion q, string answer, bool refused, List<RetrievedChunk> context) =>
        (refused, q.ExpectsRefusal) switch
        {
            (true, true) => new JudgeVerdict { Verdict = JudgeVerdict.Correct, Faithful = true, Comment = "корректный отказ" },
            (true, false) => new JudgeVerdict { Verdict = JudgeVerdict.Incorrect, Faithful = true, Comment = "ложный отказ: ответ есть в документах" },
            _ => await judge.EvaluateAsync(q, answer, context),
        };

    private static double? SourceRecall(EvalQuestion q, List<RetrievedChunk> context)
    {
        if (q.ExpectsRefusal) return null;
        var expected = q.Sources.SelectMany(s => s.Pages.Select(page => (s.Doc, Page: page))).ToList();
        return expected.Count(e => context.Any(c => c.FileName == e.Doc && c.Covers(e.Page))) / (double)expected.Count;
    }

    private static bool ContainsAll(string answer, string[] facts)
    {
        var normalized = Normalize(answer);
        foreach (var fact in facts)
        {
            var strFact = fact.Split("|");
            var contains = strFact.Any(f => normalized.Contains(Normalize(f)));

            if (!contains)
            {
                return false;
            }
        }
        return true;
    }

    // «50 000,00» ~ «50000,00», неразрывные пробелы (входят в \s), регистр.
    private static string Normalize(string s) => Spaces().Replace(s.ToLowerInvariant(), "");

    [GeneratedRegex(@"\s")]
    private static partial Regex Spaces();
}
