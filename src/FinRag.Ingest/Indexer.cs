using System.Diagnostics;
using System.Security.Cryptography;
using FinRag.Core;
using FinRag.Core.Chunking;
using FinRag.Core.Pdf;
using FinRag.Core.Storage;
using Microsoft.Extensions.AI;

namespace FinRag.Ingest;

/// <summary>Индексирует каталог PDF в один вариант: извлечение → чанки → эмбеддинги → БД.</summary>
public sealed class Indexer(ChunkStore store, IEmbeddingGenerator<string, Embedding<float>> embedder, IngestOptions options)
{
    private const int EmbeddingBatchSize = 32;

    public async Task RunAsync(string docsDir)
    {
        var files = Directory.GetFiles(docsDir, "*.pdf").Order(StringComparer.OrdinalIgnoreCase).ToList();
        var chunking = options.Chunking;
        Console.WriteLine($"variant={options.Variant} mode={options.Mode} max={chunking.MaxChars} overlap={chunking.OverlapChars} header={chunking.IncludeHeader}");
        Console.WriteLine($"{files.Count} PDF в {docsDir}");

        var total = Stopwatch.StartNew();
        int indexed = 0, skipped = 0, chunkCount = 0;
        foreach (var file in files)
        {
            if (await IndexFileAsync(file) is { } chunks)
            {
                indexed++;
                chunkCount += chunks;
            }
            else
            {
                skipped++;
            }
        }
        Console.WriteLine($"готово: проиндексировано {indexed}, пропущено {skipped}, чанков {chunkCount}, {total.Elapsed.TotalSeconds:F1} s");
    }

    /// <returns>Число чанков или null, если документ в этом варианте уже проиндексирован.</returns>
    private async Task<int?> IndexFileAsync(string file)
    {
        var sw = Stopwatch.StartNew();
        var name = Path.GetFileName(file);
        var sha = Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(file)));

        // Название документа всегда берём из Rows-извлечения: оно не зависит от экспериментального варианта.
        var rowsPages = PdfPageExtractor.Extract(file, ExtractionMode.Rows);
        var title = Chunker.DetectTitle(rowsPages, Path.GetFileNameWithoutExtension(file));
        var docId = await store.UpsertDocumentAsync(name, title, rowsPages.Count, sha);

        if (!options.Force && await store.HasChunksAsync(docId, options.Variant)) return null;

        var pages = options.Mode == ExtractionMode.Rows ? rowsPages : PdfPageExtractor.Extract(file, options.Mode);
        var chunks = Chunker.Split(title, pages, options.Chunking);
        await store.ReplaceChunksAsync(docId, options.Variant, chunks, await EmbedAsync(chunks));

        Console.WriteLine($"  {name,-70} pages={pages.Count,2} chunks={chunks.Count,3} {sw.ElapsedMilliseconds,6} ms");
        return chunks.Count;
    }

    private async Task<List<float[]>> EmbedAsync(IReadOnlyList<Chunk> chunks)
    {
        var embeddings = new List<float[]>(chunks.Count);
        foreach (var batch in chunks.Chunk(EmbeddingBatchSize))
        {
            var inputs = batch.Select(c => string.IsNullOrEmpty(c.Header) ? c.Content : c.Header + "\n" + c.Content);
            var result = await embedder.GenerateAsync(inputs);
            embeddings.AddRange(result.Select(e => e.Vector.ToArray()));
        }
        return embeddings;
    }
}
