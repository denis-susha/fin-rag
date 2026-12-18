using FinRag.Core.Answering;
using Microsoft.Extensions.AI;

namespace FinRag.Core.Tests;

public class AnsweringTests
{
    [Theory]
    [InlineData("Стоимость 14,90 BYN [5].", 8, new[] { 5 })]
    [InlineData("См. [1, 3] и [3; 2].", 8, new[] { 1, 2, 3 })]
    [InlineData("Ссылка на несуществующий [9] и [0].", 8, new int[0])]
    [InlineData("Слишком большое число [99999999999].", 8, new int[0])]
    [InlineData("Без ссылок.", 8, new int[0])]
    public void Citations_are_existing_source_numbers(string answer, int count, int[] expected) =>
        Assert.Equal(expected, Citations.Parse(answer, count));

    [Fact]
    public void Refusal_is_detected() =>
        Assert.True(AnswerService.IsRefusal(PromptBuilder.NoAnswer));

    [Theory]
    [InlineData(PromptLayout.QuestionLast, 1)]
    [InlineData(PromptLayout.QuestionFirstAndLast, 2)]
    public void Prompt_numbers_chunks_and_places_question(PromptLayout layout, int questionCount)
    {
        RetrievedChunk[] chunks =
        [
            new(1, 1, "a.pdf", "Документ А", 1, 1, "Документ А › 1.1", "строка А", 0.1, 1, null),
            new(2, 2, "b.pdf", "Документ Б", 3, 3, "", "строка Б", 0.1, null, 1),
        ];
        var messages = PromptBuilder.BuildMessages("Сколько стоит?", chunks, layout);

        Assert.Equal([ChatRole.System, ChatRole.User], messages.Select(m => m.Role));
        var user = messages[1].Text;
        Assert.Contains("[1] Документ А › 1.1 (файл a.pdf, стр. 1)", user);
        Assert.Contains("[2] Документ Б (файл b.pdf, стр. 3)", user); // без заголовка — название документа
        Assert.Equal(questionCount, user.Split("Сколько стоит?").Length - 1);
    }
}
