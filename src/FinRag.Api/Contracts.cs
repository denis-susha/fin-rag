using FinRag.Core;

namespace FinRag.Api;

public sealed record ChatRequest(string? Question, SearchMode? Mode, int? K, string? Variant);

/// <param name="N">Номер фрагмента, на который ссылается ответ: [n].</param>
public sealed record SourceDto(int N, long ChunkId, int DocumentId, string FileName, string Title, string Header, int Page,
    string Content, double Score, int? VectorRank, int? FtsRank)
{
    public static IEnumerable<SourceDto> FromHits(IEnumerable<RetrievedChunk> hits) =>
        hits.Select((c, i) => new SourceDto(i + 1, c.ChunkId, c.DocumentId, c.FileName, c.Title, c.Header, c.PageFrom,
            c.Content, c.Score, c.VectorRank, c.FtsRank));
}

// События SSE в /api/chat: sources → delta… → done; при сбое вместо done приходит error.
public sealed record SourcesEvent(SearchMode Mode, string Variant, long RetrievalMs, IEnumerable<SourceDto> Sources);
public sealed record DeltaEvent(string Text);
public sealed record DoneEvent(IReadOnlyList<int> Citations, long RetrievalMs, long? FirstTokenMs, long GenerationMs, long TotalMs);
public sealed record ErrorEvent(string Message);
