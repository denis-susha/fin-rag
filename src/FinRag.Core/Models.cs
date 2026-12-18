namespace FinRag.Core;

/// <summary>Текст одной страницы PDF в виде логических строк (строки таблиц или строки текста).</summary>
public sealed record PageText(int PageNumber, IReadOnlyList<string> Lines);

public enum ExtractionMode
{
    /// <summary>Текст в порядке content stream (baseline: таблицы «рассыпаются»).</summary>
    Naive,
    /// <summary>Восстановление строк таблиц по сетке линий и координатам слов.</summary>
    Rows,
}

public enum SearchMode { Hybrid, Vector, Fts }

public enum FtsRanking { TsRank, Bm25 }

public enum PromptLayout { QuestionLast, QuestionFirstAndLast }

public sealed record Chunk(int Ord, int PageFrom, int PageTo, string Header, string Content);

public sealed record DocumentInfo(int Id, string FileName, string Title, int PageCount);

public sealed record RetrievedChunk(
    long ChunkId,
    int DocumentId,
    string FileName,
    string Title,
    int PageFrom,
    int PageTo,
    string Header,
    string Content,
    double Score,
    int? VectorRank,
    int? FtsRank)
{
    public bool Covers(int page) => page >= PageFrom && page <= PageTo;
}
