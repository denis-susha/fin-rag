using Npgsql;
using NpgsqlTypes;
using Pgvector;

namespace FinRag.Core.Storage;

public sealed record VariantInfo(string Name, int Chunks, int Documents);

public sealed class ChunkStore(NpgsqlDataSource db)
{
    public async Task EnsureSchemaAsync(CancellationToken ct = default)
    {
        var sql = await File.ReadAllTextAsync(RepoPaths.Resolve("db/schema.sql"), ct);
        await using (var cmd = db.CreateCommand(sql)) await cmd.ExecuteNonQueryAsync(ct);
        // Npgsql читает типы БД при первом подключении. Если расширение vector создал этот скрипт,
        // без перечитывания типов запись эмбеддингов упадёт.
        await db.ReloadTypesAsync(ct);
    }

    /// <summary>
    /// Создаёт или обновляет документ. Если содержимое файла изменилось (другой sha256),
    /// все его чанки во всех вариантах удаляются как устаревшие.
    /// </summary>
    public async Task<int> UpsertDocumentAsync(string fileName, string title, int pageCount, string sha256, CancellationToken ct = default)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using (var deleteStale = new NpgsqlCommand("""
            DELETE FROM chunks c USING documents d
            WHERE c.document_id = d.id AND d.file_name = $1 AND d.sha256 <> $2
            """, conn, tx))
        {
            deleteStale.Parameters.AddWithValue(fileName);
            deleteStale.Parameters.AddWithValue(sha256);
            await deleteStale.ExecuteNonQueryAsync(ct);
        }

        await using var upsert = new NpgsqlCommand("""
            INSERT INTO documents (file_name, title, page_count, sha256) VALUES ($1, $2, $3, $4)
            ON CONFLICT (file_name) DO UPDATE
                SET title = EXCLUDED.title, page_count = EXCLUDED.page_count, sha256 = EXCLUDED.sha256
            RETURNING id
            """, conn, tx);
        upsert.Parameters.AddWithValue(fileName);
        upsert.Parameters.AddWithValue(title);
        upsert.Parameters.AddWithValue(pageCount);
        upsert.Parameters.AddWithValue(sha256);
        var id = (int)(await upsert.ExecuteScalarAsync(ct))!;

        await tx.CommitAsync(ct);
        return id;
    }

    public async Task<bool> HasChunksAsync(int documentId, string variant, CancellationToken ct = default)
    {
        await using var cmd = db.CreateCommand("SELECT EXISTS (SELECT 1 FROM chunks WHERE document_id = $1 AND variant = $2)");
        cmd.Parameters.AddWithValue(documentId);
        cmd.Parameters.AddWithValue(variant);
        return (bool)(await cmd.ExecuteScalarAsync(ct))!;
    }

    /// <summary>Заменяет чанки документа в варианте одной транзакцией (DELETE + binary COPY).</summary>
    public async Task ReplaceChunksAsync(int documentId, string variant, IReadOnlyList<Chunk> chunks,
        IReadOnlyList<float[]> embeddings, CancellationToken ct = default)
    {
        if (chunks.Count != embeddings.Count)
            throw new ArgumentException($"чанков {chunks.Count}, а эмбеддингов {embeddings.Count}", nameof(embeddings));

        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        await using (var delete = new NpgsqlCommand("DELETE FROM chunks WHERE document_id = $1 AND variant = $2", conn, tx))
        {
            delete.Parameters.AddWithValue(documentId);
            delete.Parameters.AddWithValue(variant);
            await delete.ExecuteNonQueryAsync(ct);
        }

        await using (var writer = await conn.BeginBinaryImportAsync(
            "COPY chunks (document_id, variant, ord, page_from, page_to, header, content, embedding) FROM STDIN (FORMAT BINARY)", ct))
        {
            foreach (var (chunk, embedding) in chunks.Zip(embeddings))
            {
                await writer.StartRowAsync(ct);
                await writer.WriteAsync(documentId, NpgsqlDbType.Integer, ct);
                await writer.WriteAsync(variant, NpgsqlDbType.Text, ct);
                await writer.WriteAsync(chunk.Ord, NpgsqlDbType.Integer, ct);
                await writer.WriteAsync(chunk.PageFrom, NpgsqlDbType.Integer, ct);
                await writer.WriteAsync(chunk.PageTo, NpgsqlDbType.Integer, ct);
                await writer.WriteAsync(chunk.Header, NpgsqlDbType.Text, ct);
                await writer.WriteAsync(chunk.Content, NpgsqlDbType.Text, ct);
                await writer.WriteAsync(new Vector(embedding), ct);
            }
            await writer.CompleteAsync(ct);
        }
        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<VariantInfo>> ListVariantsAsync(CancellationToken ct = default)
    {
        await using var cmd = db.CreateCommand(
            "SELECT variant, count(*)::int, count(DISTINCT document_id)::int FROM chunks GROUP BY variant ORDER BY variant");
        return await ReadAllAsync(cmd, r => new VariantInfo(r.GetString(0), r.GetInt32(1), r.GetInt32(2)), ct);
    }

    public async Task<IReadOnlyList<DocumentInfo>> ListDocumentsAsync(CancellationToken ct = default)
    {
        await using var cmd = db.CreateCommand("SELECT id, file_name, title, page_count FROM documents ORDER BY file_name");
        return await ReadAllAsync(cmd, ReadDocument, ct);
    }

    public async Task<DocumentInfo?> GetDocumentAsync(int id, CancellationToken ct = default)
    {
        await using var cmd = db.CreateCommand("SELECT id, file_name, title, page_count FROM documents WHERE id = $1");
        cmd.Parameters.AddWithValue(id);
        return (await ReadAllAsync(cmd, ReadDocument, ct)).SingleOrDefault();
    }

    private static DocumentInfo ReadDocument(NpgsqlDataReader r) =>
        new(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3));

    private static async Task<List<T>> ReadAllAsync<T>(NpgsqlCommand cmd, Func<NpgsqlDataReader, T> read, CancellationToken ct)
    {
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var rows = new List<T>();
        while (await reader.ReadAsync(ct)) rows.Add(read(reader));
        return rows;
    }
}
