using FinRag.Core;
using FinRag.Core.Answering;
using Microsoft.Extensions.AI;

namespace FinRag.Evals;

/// <summary>LLM-судья: сравнивает ответ с эталоном и проверяет, что он опирается на контекст.</summary>
public sealed class Judge(IChatClient chat, RagOptions options)
{
    private const string System = """
        Ты — строгий проверяющий ответов RAG-системы по банковским тарифам.
        Тебе дают вопрос, эталонный ответ, ответ системы и фрагменты документов, которые видела система.

        Оцени ответ системы:
        - verdict = "correct", если ответ системы содержит все ключевые факты эталона (суммы, проценты, условия) и не противоречит ему.
          Лишние верные подробности допустимы. Формат чисел может отличаться («50000» = «50 000,00»).
        - verdict = "partial", если часть ключевых фактов верна, а часть пропущена, или ответ верен лишь частично.
        - verdict = "incorrect", если ключевой факт неверен, ответ о другой карточке/пакете, или система отказалась отвечать, хотя эталон содержит ответ.
        - Если эталон — «В документах нет ответа на этот вопрос.», то "correct" — только если система тоже отказалась отвечать;
          любой выдуманный ответ — "incorrect".
        - faithful = true, если все утверждения ответа системы подтверждаются фрагментами документов (или ответ — отказ).
          faithful = false, если в ответе есть факты, которых нет во фрагментах.
        - comment — одно короткое предложение на русском с объяснением.

        Верни только JSON с полями verdict, faithful, comment.
        """;

    public async Task<JudgeVerdict> EvaluateAsync(
        EvalQuestion q, string answer, IReadOnlyList<RetrievedChunk> context, CancellationToken ct = default)
    {
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, System),
            new(ChatRole.User, $"""
                Вопрос: {q.Question}

                Эталонный ответ: {q.Answer}

                Ответ системы: {answer}

                Фрагменты документов, которые видела система:
                {PromptBuilder.BuildContext(context)}
                """),
        };

        var chatOptions = OllamaClients.ChatOptions(options, temperature: 0);
        try
        {
            var response = await chat.GetResponseAsync<JudgeVerdict>(messages, chatOptions, cancellationToken: ct);
            var verdict = response.Result;
            return verdict with { Verdict = NormalizeVerdict(verdict.Verdict) };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new JudgeVerdict { Failed = true, Comment = $"judge error: {ex.Message}" };
        }
    }

    private static string NormalizeVerdict(string? verdict) => verdict?.Trim().ToLowerInvariant() switch
    {
        JudgeVerdict.Correct => JudgeVerdict.Correct,
        JudgeVerdict.Partial => JudgeVerdict.Partial,
        _ => JudgeVerdict.Incorrect,
    };
}
