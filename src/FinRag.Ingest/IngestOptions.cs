using FinRag.Core;
using FinRag.Core.Chunking;

namespace FinRag.Ingest;

/// <summary>Параметры запуска индексации. Извлечение + чанкинг + заголовок вместе задают вариант индекса.</summary>
public sealed record IngestOptions
{
    public const string Help = """
        Индексация PDF в pgvector.
          --mode rows|naive      извлечение текста (по умолчанию rows)
          --max N                макс. длина чанка в символах (1200)
          --overlap N            перекрытие в символах (200)
          --no-header            без контекстного заголовка чанка
          --variant NAME         имя варианта индекса (по умолчанию из параметров: rows-1200-o200-hdr)
          --docs PATH            каталог с PDF (Rag:DocsPath)
          --force                переиндексировать, даже если вариант уже есть
          --list                 показать варианты в БД
          --Rag:Имя=значение     переопределить любую настройку из секции Rag
        Отладка без БД:
          --dump FILE.pdf [--naive] [--debug] [--chunks]
        """;

    public required ExtractionMode Mode { get; init; }
    public required ChunkingOptions Chunking { get; init; }
    public required string Variant { get; init; }
    public string? DocsPath { get; init; }
    public bool Force { get; init; }

    public static CliArgs ParseArgs(string[] args) => CliArgs.Parse(args,
        flags: ["--no-header", "--force", "--list", "--naive", "--debug", "--chunks"],
        options: ["--mode", "--max", "--overlap", "--variant", "--docs", "--dump"]);

    public static IngestOptions From(CliArgs args)
    {
        var mode = args.GetEnum<ExtractionMode>("--mode") ?? ExtractionMode.Rows;
        var defaults = new ChunkingOptions();
        var chunking = new ChunkingOptions
        {
            MaxChars = args.GetInt("--max") ?? defaults.MaxChars,
            OverlapChars = args.GetInt("--overlap") ?? defaults.OverlapChars,
            IncludeHeader = !args.Has("--no-header"),
        };
        if (chunking.MaxChars <= 0) throw new CliException("--max: должно быть больше 0");
        if (chunking.OverlapChars < 0 || chunking.OverlapChars >= chunking.MaxChars)
            throw new CliException("--overlap: должно быть от 0 до --max");

        return new IngestOptions
        {
            Mode = mode,
            Chunking = chunking,
            Variant = args.Get("--variant") ?? DefaultVariant(mode, chunking),
            DocsPath = args.Get("--docs"),
            Force = args.Has("--force"),
        };
    }

    private static string DefaultVariant(ExtractionMode mode, ChunkingOptions c) =>
        $"{mode.ToString().ToLowerInvariant()}-{c.MaxChars}-o{c.OverlapChars}{(c.IncludeHeader ? "-hdr" : "")}";
}
