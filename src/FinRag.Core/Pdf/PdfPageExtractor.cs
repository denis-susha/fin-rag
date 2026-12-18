using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace FinRag.Core.Pdf;

public static class PdfPageExtractor
{
    public static IReadOnlyList<PageText> Extract(string path, ExtractionMode mode)
    {
        using var doc = PdfDocument.Open(path);
        var pages = new List<PageText>(doc.NumberOfPages);
        foreach (var page in doc.GetPages())
        {
            IReadOnlyList<string> lines = mode switch
            {
                ExtractionMode.Naive => SplitLines(ContentOrderTextExtractor.GetText(page)),
                ExtractionMode.Rows => TableRowReconstructor.Reconstruct(page),
                _ => throw new ArgumentOutOfRangeException(nameof(mode)),
            };
            pages.Add(new PageText(page.Number, lines));
        }
        return pages;
    }

    private static List<string> SplitLines(string text) =>
        text.Split('\n')
            .Select(TextNormalizer.Collapse)
            .Where(l => l.Length > 0)
            .ToList();
}
