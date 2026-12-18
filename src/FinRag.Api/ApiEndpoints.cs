using System.Diagnostics;
using FinRag.Core;
using FinRag.Core.Retrieval;
using FinRag.Core.Storage;
using Microsoft.Extensions.Options;

namespace FinRag.Api;

public static class ApiEndpoints
{
    private const int MaxSearchK = 100;

    public static void MapFinRagApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");
        api.MapPost("/chat", Chat);
        api.MapGet("/search", Search);
        api.MapGet("/docs", async (ChunkStore store, CancellationToken ct) => await store.ListDocumentsAsync(ct));
        api.MapGet("/docs/{id:int}/file", DocumentFile);
        api.MapGet("/variants", Variants);
        // Иначе опечатка в пути API попадёт в fallback фронтенда и вернёт index.html со статусом 200.
        api.MapFallback(() => Results.NotFound());
    }

    private static IResult Chat(ChatRequest request, ChatStream chat, IOptions<RagOptions> options, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question)) return Error("question: обязательное поле");
        if (InvalidK(request.K, options.Value.MaxTopK) is { } error) return error;
        return TypedResults.ServerSentEvents(chat.RunAsync(request.Question, request, ct));
    }

    private static async Task<IResult> Search(
        string q, SearchMode? mode, int? k, string? variant, HybridRetriever retriever, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q)) return Error("q: обязательный параметр");
        if (InvalidK(k, MaxSearchK) is { } error) return error;

        var sw = Stopwatch.StartNew();
        var hits = await retriever.SearchAsync(q, mode, k, variant, ct);
        return Results.Ok(new { query = q, ms = sw.ElapsedMilliseconds, hits = SourceDto.FromHits(hits) });
    }

    private static async Task<IResult> DocumentFile(int id, ChunkStore store, IOptions<RagOptions> options, CancellationToken ct)
    {
        if (await store.GetDocumentAsync(id, ct) is not { } doc) return Results.NotFound();
        // GetFileName: имя из БД не должно вывести за пределы каталога с документами.
        var path = Path.Combine(RepoPaths.Resolve(options.Value.DocsPath), Path.GetFileName(doc.FileName));
        return File.Exists(path) ? Results.File(path, "application/pdf", enableRangeProcessing: true) : Results.NotFound();
    }

    private static async Task<IResult> Variants(ChunkStore store, IOptions<RagOptions> options, CancellationToken ct) =>
        Results.Ok(new
        {
            @default = options.Value.Variant,
            variants = (await store.ListVariantsAsync(ct)).Select(v => new { name = v.Name, chunks = v.Chunks, docs = v.Documents }),
        });

    private static IResult? InvalidK(int? k, int max) =>
        k is < 1 || k > max ? Error($"k: допустимо от 1 до {max}") : null;

    private static IResult Error(string message) => Results.BadRequest(new { error = message });
}
