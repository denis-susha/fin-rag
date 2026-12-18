using System.Diagnostics;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using FinRag.Core;
using FinRag.Core.Answering;
using FinRag.Core.Retrieval;
using Microsoft.Extensions.Options;

namespace FinRag.Api;

/// <summary>Поток событий /api/chat: поиск, генерация, итоги.</summary>
public sealed class ChatStream(
    HybridRetriever retriever, AnswerService answers, IOptions<RagOptions> options, ILogger<ChatStream> logger)
{
    private readonly RagOptions _o = options.Value;

    /// <summary>
    /// К моменту сбоя ответ 200 обычно уже начат, и статус не поменять,
    /// поэтому об ошибке сообщаем отдельным событием, а не обрывом соединения.
    /// </summary>
    public async IAsyncEnumerable<SseItem<object>> RunAsync(
        string question, ChatRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var events = GenerateAsync(question, request, ct).GetAsyncEnumerator(ct);
        while (true)
        {
            SseItem<object> item;
            var failed = false;
            try
            {
                if (!await events.MoveNextAsync()) yield break;
                item = events.Current;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Не удалось ответить на вопрос");
                item = new(new ErrorEvent("Не удалось получить ответ. Проверьте, что запущены PostgreSQL и Ollama."), "error");
                failed = true;
            }
            yield return item;
            if (failed) yield break;
        }
    }

    private async IAsyncEnumerable<SseItem<object>> GenerateAsync(
        string question, ChatRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        var mode = request.Mode ?? _o.SearchMode;
        var variant = request.Variant ?? _o.Variant;

        var total = Stopwatch.StartNew();
        var hits = await retriever.SearchAsync(question, mode, request.K, variant, ct);
        var retrievalMs = total.ElapsedMilliseconds;
        yield return new(new SourcesEvent(mode, variant, retrievalMs, SourceDto.FromHits(hits)), "sources");

        var answer = new StringBuilder();
        var generation = Stopwatch.StartNew();
        long? firstTokenMs = null;
        await foreach (var token in answers.StreamAsync(question, hits, ct))
        {
            firstTokenMs ??= generation.ElapsedMilliseconds;
            answer.Append(token);
            yield return new(new DeltaEvent(token), "delta");
        }

        yield return new(new DoneEvent(Citations.Parse(answer.ToString(), hits.Count), retrievalMs, firstTokenMs,
            generation.ElapsedMilliseconds, total.ElapsedMilliseconds), "done");
    }
}
