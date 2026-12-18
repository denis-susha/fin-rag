using FinRag.Core;
using FinRag.Core.Chunking;

namespace FinRag.Core.Tests;

public class ChunkerTests
{
    private static PageText Page(int n, params string[] lines) => new(n, lines);

    [Fact]
    public void Chunks_never_cross_pages_and_keep_page_numbers()
    {
        var pages = new[] { Page(1, "a", "b"), Page(2, "c") };
        var chunks = Chunker.Split("Doc", pages, new ChunkingOptions { MaxChars = 1000 });

        Assert.Equal(2, chunks.Count);
        Assert.Equal((1, 1), (chunks[0].PageFrom, chunks[0].PageTo));
        Assert.Equal("a\nb", chunks[0].Content);
        Assert.Equal((2, 2), (chunks[1].PageFrom, chunks[1].PageTo));
    }

    [Fact]
    public void Table_rows_are_not_split_and_overlap_repeats_last_rows()
    {
        var rows = Enumerable.Range(1, 10).Select(i => $"8.20.{i}. | услуга {i} | {i},00 BYN").ToArray();
        var chunks = Chunker.Split("Doc", [Page(1, rows)], new ChunkingOptions { MaxChars = 120, OverlapChars = 40 });

        Assert.True(chunks.Count > 1);
        Assert.All(chunks.SelectMany(c => c.Content.Split('\n')), line => Assert.Contains(line, rows));
        // последняя строка предыдущего чанка повторяется в начале следующего
        Assert.Equal(chunks[0].Content.Split('\n')[^1], chunks[1].Content.Split('\n')[0]);
    }

    [Fact]
    public void Long_paragraph_is_split_by_sentences()
    {
        var para = string.Join(" ", Enumerable.Range(1, 30).Select(i => $"Предложение номер {i} про условия."));
        var chunks = Chunker.Split("Doc", [Page(1, para)], new ChunkingOptions { MaxChars = 200, OverlapChars = 0 });

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, c => Assert.True(c.Content.Length <= 200));
        Assert.All(chunks, c => Assert.EndsWith(".", c.Content));
    }

    [Fact]
    public void Overlap_never_pushes_chunk_over_the_limit()
    {
        // длинная строка после коротких: перекрытие должно ужаться
        string[] lines = [new('a', 60), new('b', 30), new('c', 80), new('d', 30)];
        var chunks = Chunker.Split("Doc", [Page(1, lines)], new ChunkingOptions { MaxChars = 100, OverlapChars = 40 });

        Assert.All(chunks, c => Assert.True(c.Content.Length <= 100));
        Assert.Equal(lines, chunks.SelectMany(c => c.Content.Split('\n')).Distinct());
    }

    [Fact]
    public void Header_contains_title_and_current_section()
    {
        var pages = new[] { Page(1, "3.2. Операции с использованием карточек", "3.2.1. | Выпуск | 0,00 BYN") };
        var chunk = Chunker.Split("Раздел 3 \"Smart Gold\"", pages, new ChunkingOptions()).Single();

        Assert.Equal("Раздел 3 \"Smart Gold\" › 3.2. Операции с использованием карточек", chunk.Header);
    }

    [Fact]
    public void Header_is_empty_when_disabled()
    {
        var chunk = Chunker.Split("Doc", [Page(1, "x")], new ChunkingOptions { IncludeHeader = false }).Single();
        Assert.Equal("", chunk.Header);
    }

    [Theory]
    [InlineData("3.2. Операции с использованием карточек", true)]
    [InlineData("Раздел 1. ОБЩИЕ ПОЛОЖЕНИЯ", true)]
    [InlineData("Примечания к подразделу 3.2:", true)]
    [InlineData("3.2.1.7. | банкоматах Банка | +", false)]
    [InlineData("8.20.2. | Ежемесячное обслуживание | 14,90 BYN", false)]
    public void Section_heading_detection(string line, bool expected) =>
        Assert.Equal(expected, Chunker.IsSectionHeading(line));

    [Fact]
    public void Title_is_taken_from_subsection_heading()
    {
        var pages = new[] { Page(1, "Подраздел 8.20. Обслуживание держателей карточек Smart Gold", "валюта счета | колонки: BYN") };
        Assert.Equal("Подраздел 8.20. Обслуживание держателей карточек Smart Gold", Chunker.DetectTitle(pages, "fallback"));
    }
}
