using FinRag.Core;
using FinRag.Core.Chunking;
using FinRag.Core.Pdf;
using UglyToad.PdfPig;

namespace FinRag.Ingest;

/// <summary>Отладка извлечения: показывает, что получается из PDF, без БД и моделей.</summary>
public static class DumpCommand
{
    public static void Run(string path, CliArgs args)
    {
        var mode = args.Has("--naive") ? ExtractionMode.Naive : ExtractionMode.Rows;
        if (args.Has("--chunks")) DumpChunks(path, mode);
        else if (args.Has("--debug") && mode == ExtractionMode.Rows) DumpRowsWithGridStats(path);
        else DumpLines(path, mode);
    }

    private static void DumpChunks(string path, ExtractionMode mode)
    {
        var pages = PdfPageExtractor.Extract(path, mode);
        var title = Chunker.DetectTitle(pages, Path.GetFileNameWithoutExtension(path));
        foreach (var c in Chunker.Split(title, pages, new ChunkingOptions()))
            Console.WriteLine($"----- chunk {c.Ord} p{c.PageFrom} ({c.Content.Length} chars)\n# {c.Header}\n{c.Content}");
    }

    private static void DumpRowsWithGridStats(string path)
    {
        using var doc = PdfDocument.Open(path);
        foreach (var page in doc.GetPages())
            PrintPage(page.Number, TableRowReconstructor.Reconstruct(page, Console.Out));
    }

    private static void DumpLines(string path, ExtractionMode mode)
    {
        foreach (var page in PdfPageExtractor.Extract(path, mode))
            PrintPage(page.PageNumber, page.Lines);
    }

    private static void PrintPage(int number, IReadOnlyList<string> lines)
    {
        Console.WriteLine($"===== page {number} =====");
        foreach (var line in lines) Console.WriteLine(line);
    }
}
