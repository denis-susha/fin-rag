using FinRag.Core.Pdf;

namespace FinRag.Core.Tests;

/// <summary>Проверки на реальных PDF из docs/alfabank (корпус лежит в репозитории).</summary>
public class PdfExtractionTests
{
    private static string Doc(string name) => RepoPaths.Resolve(Path.Combine("docs", "alfabank", name));

    [Fact]
    public void Rows_mode_keeps_item_label_and_value_in_one_line()
    {
        var lines = PdfPageExtractor.Extract(Doc("8.20-Smart-Gold.pdf"), ExtractionMode.Rows)[0].Lines;

        Assert.Contains("8.20.2. | Ежемесячное обслуживание основной или дополнительной карточки | BYN/USD/EUR/RUB: 14,90 BYN", lines);
        // перед подпунктом может стоять номер объединённой родительской ячейки «8.20.4.»
        Assert.Contains(lines, l => l.Contains("8.20.4.2. | в банкоматах банков-партнеров | BYN: 1% (минимум 4,50 BYN)"));
    }

    [Fact]
    public void Naive_mode_loses_row_structure()
    {
        var lines = PdfPageExtractor.Extract(Doc("8.20-Smart-Gold.pdf"), ExtractionMode.Naive)[0].Lines;
        Assert.DoesNotContain(lines, l => l.Contains("8.20.2.") && l.Contains("14,90"));
    }

    [Fact]
    public void Footnote_superscripts_are_dropped()
    {
        var lines = PdfPageExtractor.Extract(Doc("PR-Smart-Gold.pdf"), ExtractionMode.Rows).SelectMany(p => p.Lines).ToList();
        Assert.Contains(lines, l => l.StartsWith("3.3.2.3. |") && l.EndsWith("| минус 30%"));
    }

    [Fact]
    public void Text_outside_page_bounds_is_ignored()
    {
        // В Obshch-usl-PR ячейка, перенесённая со стр. 2, повторно рисуется за верхним краем стр. 3.
        var pages = PdfPageExtractor.Extract(Doc("Obshch-usl-PR.pdf"), ExtractionMode.Rows);
        const string marker = "Банк выпускает по выбору Клиента карточку на физическом носителе";
        Assert.Single(pages, p => p.Lines.Any(l => l.Contains(marker)));
    }
}
