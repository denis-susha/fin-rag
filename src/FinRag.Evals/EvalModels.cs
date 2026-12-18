using System.Text.Json.Serialization;
using FinRag.Core;

namespace FinRag.Evals;

public sealed record EvalSource(string Doc, int[] Pages);

public sealed record EvalQuestion(
    string Id,
    string Type,
    string Question,
    string Answer,
    string[] KeyFacts,
    EvalSource[] Sources)
{
    [JsonIgnore] public bool ExpectsRefusal => Sources.Length == 0;

    /// <summary>Чанк из эталонного документа, который покрывает эталонную страницу.</summary>
    public bool IsGold(RetrievedChunk c) => Sources.Any(s => s.Doc == c.FileName && s.Pages.Any(c.Covers));
}

public sealed record RetrievedRef(int Rank, string Doc, int Page, double Score, int? VectorRank, int? FtsRank, bool Gold);

public sealed record JudgeVerdict
{
    public const string Correct = "correct";
    public const string Partial = "partial";
    public const string Incorrect = "incorrect";

    public string Verdict { get; init; } = Incorrect;
    /// <summary>Ответ опирается только на контекст, без выдуманных фактов.</summary>
    public bool Faithful { get; init; }
    public string Comment { get; init; } = "";
    /// <summary>Судья упал или вернул не JSON: оценка не относится к качеству ответа.</summary>
    [JsonIgnore] public bool Failed { get; init; }
}

public sealed record QuestionResult
{
    public required string Id { get; init; }
    public required string Type { get; init; }
    public required string Question { get; init; }
    [JsonIgnore] public bool ExpectsRefusal { get; init; }
    /// <summary>Ранг первого чанка с нужными документом и страницей (1..N), null — не найден в топ-N.</summary>
    public int? GoldRank { get; init; }
    /// <summary>Ранг первого чанка из нужного документа (страница может быть другой).</summary>
    public int? DocRank { get; init; }
    /// <summary>Доля эталонных источников (документ+страница), найденных в контексте генерации.</summary>
    public double? SourceRecall { get; init; }
    public required IReadOnlyList<RetrievedRef> Retrieved { get; init; }
    public long RetrievalMs { get; init; }

    public string? Answer { get; init; }
    public long? AnswerMs { get; init; }
    public IReadOnlyList<int>? Citations { get; init; }
    /// <summary>Хотя бы одна ссылка [n] указывает на эталонную страницу (или корректный отказ для вопросов без ответа).</summary>
    public bool? CitationOk { get; init; }
    public bool? KeyFactsOk { get; init; }
    public bool? Refused { get; init; }
    public JudgeVerdict? Judge { get; init; }
}

public sealed record RunSummary
{
    public required string Label { get; init; }
    public required string Variant { get; init; }
    public required string Mode { get; init; }
    public required int K { get; init; }
    public required string ChatModel { get; init; }
    public required string JudgeModel { get; init; }
    public required DateTimeOffset StartedAt { get; init; }
    public int Questions { get; init; }
    public int RetrievalQuestions { get; init; }
    public double Hit1 { get; init; }
    public double Hit3 { get; init; }
    public double Hit5 { get; init; }
    public double Hit10 { get; init; }
    public double Mrr { get; init; }
    public double DocHit5 { get; init; }
    public double? Correct { get; init; }
    public double? Partial { get; init; }
    public double? AnswerScore { get; init; }
    public double? Faithful { get; init; }
    public double? CitationOk { get; init; }
    public double? KeyFactsOk { get; init; }
    public double? RefusalOk { get; init; }
    public double? FalseRefusals { get; init; }
    public double MedianRetrievalMs { get; init; }
    public double? MedianAnswerMs { get; init; }
    public Dictionary<string, double> AnswerScoreByType { get; init; } = [];
    public Dictionary<string, double> Hit5ByType { get; init; } = [];
}
