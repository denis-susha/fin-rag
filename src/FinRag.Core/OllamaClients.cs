using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;

namespace FinRag.Core;

public static class OllamaClients
{
    /// <summary>Ответ 7–8B модели на длинном контексте на CPU/слабом GPU может идти минутами.</summary>
    public static OllamaApiClient Create(RagOptions o, string model) =>
        new(new HttpClient { BaseAddress = new Uri(o.OllamaUrl), Timeout = TimeSpan.FromMinutes(10) }, model);

    /// <summary>NumCtx задаём всегда: по умолчанию окно Ollama меньше, и длинный промпт молча обрезается.</summary>
    public static ChatOptions ChatOptions(RagOptions o, float temperature)
    {
        var options = new ChatOptions { Temperature = temperature };
        options.AddOllamaOption(OllamaOption.NumCtx, o.NumCtx);
        return options;
    }
}
