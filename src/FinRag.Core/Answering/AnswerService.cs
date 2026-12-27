using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace FinRag.Core.Answering;

/// <summary>Генерация ответа по найденным фрагментам.</summary>
public sealed class AnswerService(IChatClient chat, IOptions<RagOptions> options)
{
    private readonly RagOptions _o = options.Value;

    public async IAsyncEnumerable<string> StreamAsync(
        string question, IReadOnlyList<RetrievedChunk> chunks, [EnumeratorCancellation] CancellationToken ct = default)
    {
        if (chunks.Count == 0)
        {
            yield return PromptBuilder.NoAnswer;
            yield break;
        }

        var messages = PromptBuilder.BuildMessages(question, chunks, _o.PromptLayout);
        var chatOptions = OllamaClients.ChatOptions(_o, _o.Temperature, _o.Think);
        await foreach (var update in chat.GetStreamingResponseAsync(messages, chatOptions, ct))
        {
            if (!string.IsNullOrEmpty(update.Text)) yield return update.Text;
        }
    }

    public async Task<string> AnswerAsync(string question, IReadOnlyList<RetrievedChunk> chunks, CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        await foreach (var token in StreamAsync(question, chunks, ct)) sb.Append(token);
        return sb.ToString().Trim();
    }

    public static bool IsRefusal(string answer) =>
        answer.Contains("нет ответа", StringComparison.OrdinalIgnoreCase);
}
