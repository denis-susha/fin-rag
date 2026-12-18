using System.Text;
using Microsoft.Extensions.AI;

namespace FinRag.Core.Answering;

/// <summary>Промпт генерации: системные правила, пронумерованные фрагменты и вопрос.</summary>
public static class PromptBuilder
{
    /// <summary>Фраза отказа, которую модель должна вернуть дословно, если ответа во фрагментах нет.</summary>
    public const string NoAnswer = "В документах нет ответа на этот вопрос.";

    private const string SystemPrompt = $"""
        Ты — ассистент по тарифам и условиям ЗАО «Альфа-Банк» (Беларусь). Отвечай на русском языке
        только на основе пронумерованных фрагментов документов, которые даны в сообщении пользователя.

        Правила:
        1. После каждого утверждения ставь ссылку на фрагмент в квадратных скобках: [1], [2]. Используй только номера из контекста.
        2. Суммы, проценты, лимиты и валюты переписывай из фрагмента дословно, ничего не пересчитывай.
        3. Смотри на заголовок фрагмента: он говорит, к какой карточке или пакету относится тариф. Не переноси тарифы одной карточки на другую.
        4. В таблицах пакетов решений «+» означает, что услуга включена в единое вознаграждение, «—» — услуга не оказывается.
           Запись «BYN/USD: 2%» означает значение для счетов в BYN и USD.
        5. Если во фрагментах нет ответа, ответь ровно: «{NoAnswer}» — и ничего не придумывай.
        6. Отвечай кратко: 1–4 предложения или короткий список.
        """;

    public static string BuildContext(IReadOnlyList<RetrievedChunk> chunks)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < chunks.Count; i++)
        {
            var c = chunks[i];
            var title = string.IsNullOrEmpty(c.Header) ? c.Title : c.Header;
            sb.Append('[').Append(i + 1).Append("] ").Append(title)
              .Append(" (файл ").Append(c.FileName).Append(", стр. ").Append(c.PageFrom).AppendLine(")");
            sb.AppendLine(c.Content);
            sb.AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>
    /// Сообщения для модели. 7B-модель, которая видит вопрос только после ~4 тыс. токенов таблиц,
    /// часто отвечает «нет ответа»; вопрос перед контекстом подсказывает, что искать при чтении.
    /// </summary>
    public static List<ChatMessage> BuildMessages(string question, IReadOnlyList<RetrievedChunk> chunks,
        PromptLayout layout) =>
    [
        new(ChatRole.System, SystemPrompt),
        new(ChatRole.User, layout switch
        {
            PromptLayout.QuestionLast => $"""
                Фрагменты документов:

                {BuildContext(chunks)}
                Вопрос: {question}
                """,
            _ => $"""
                Вопрос: {question}

                Фрагменты документов:

                {BuildContext(chunks)}
                Ответь на вопрос: {question}
                """,
        }),
    ];
}
