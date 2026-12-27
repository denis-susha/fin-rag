using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;
using OllamaSharp.Models.Chat;

namespace FinRag.Core;

public static class OllamaClients
{
    /// <summary>Ответ 7–8B модели на длинном контексте на CPU/слабом GPU может идти минутами.</summary>
    public static OllamaApiClient Create(RagOptions o, string model) =>
        new(new HttpClient { BaseAddress = new Uri(o.OllamaUrl), Timeout = TimeSpan.FromMinutes(10) }, model);

    /// <summary>NumCtx задаём всегда: по умолчанию окно Ollama меньше, и длинный промпт молча обрезается.</summary>
    /// <param name="think">null — поле think не передаётся; модели без рассуждений (qwen2.5) его не поддерживают.</param>
    public static ChatOptions ChatOptions(RagOptions o, float temperature, bool? think = null)
    {
        var options = new ChatOptions { Temperature = temperature };
        options.AddOllamaOption(OllamaOption.NumCtx, o.NumCtx);
        // think — поле самого запроса /api/chat, а не параметр модели, поэтому задаём его через запрос OllamaSharp.
        if (think is { } t) options.RawRepresentationFactory = _ => new ChatRequest { Think = t };
        return options;
    }
}
