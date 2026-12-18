using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Npgsql;
using Pgvector;

namespace FinRag.Core.Retrieval;

/// <summary>
/// Поиск по чанкам: HNSW (косинус) + полнотекстовый tsvector, слияние по Reciprocal Rank Fusion.
/// Всё делается одним SQL-запросом; режимы Vector/Fts — тот же запрос с отключённой второй веткой.
/// </summary>
public sealed class HybridRetriever(
    NpgsqlDataSource db,
    IEmbeddingGenerator<string, Embedding<float>> embedder,
    IOptions<RagOptions> options)
{
    // Размерность bge-m3, она же в db/schema.sql: chunks.embedding vector(1024).
    private const int EmbeddingDimensions = 1024;

    private readonly RagOptions _o = options.Value;

    // Векторная ветка: top-N по косинусному расстоянию (HNSW).
    private const string VectorCte = """
        vec AS (
            SELECT id, ROW_NUMBER() OVER (ORDER BY dist) AS rnk
            FROM (
                SELECT c.id, c.embedding <=> $1 AS dist
                FROM chunks c
                WHERE c.variant = $3
                ORDER BY c.embedding <=> $1
                LIMIT $4
            ) v
        )
        """;

    // Полнотекстовая ветка, вариант ts_rank_cd: OR по леммам вопроса (plainto/websearch_to_tsquery
    // требуют всех слов сразу и на вопросах естественным языком почти ничего не находят).
    // У ts_rank_cd нет IDF: частые слова («карточка», «обслуживание») весят как редкие.
    private const string TsRankCte = """
        q AS (
            SELECT NULLIF(replace(plainto_tsquery('russian', $2)::text, ' & ', ' | '), '')::tsquery AS query
        ),
        fts AS (
            SELECT id, ROW_NUMBER() OVER (ORDER BY rank DESC, id) AS rnk
            FROM (
                SELECT c.id, ts_rank_cd($8::float4[], c.tsv, q.query, $9) AS rank
                FROM chunks c, q
                WHERE c.variant = $3 AND q.query IS NOT NULL AND c.tsv @@ q.query
                ORDER BY rank DESC, c.id
                LIMIT $5
            ) f
        )
        """;

    // Полнотекстовая ветка, вариант BM25 поверх tsvector: tf — число позиций леммы в чанке
    // (позиции в заголовке, вес A, умножаются на $8), df и средняя длина — по чанкам варианта.
    private const string Bm25Cte = """
        qterms AS (
            SELECT DISTINCT lexeme FROM unnest(to_tsvector('russian', $2))
        ),
        docs AS (
            SELECT c.id, c.tsv FROM chunks c WHERE c.variant = $3
        ),
        stats AS (
            SELECT count(*)::float8 AS n, avg(length(tsv))::float8 AS avgdl FROM docs
        ),
        tf AS (
            SELECT d.id, u.lexeme, length(d.tsv)::float8 AS dl,
                   (SELECT sum(CASE WHEN w = 'A' THEN $8 ELSE 1 END) FROM unnest(u.weights) w)::float8 AS tf
            FROM docs d, unnest(d.tsv) u
            WHERE u.lexeme IN (SELECT lexeme FROM qterms)
        ),
        df AS (
            SELECT lexeme, count(*)::float8 AS df FROM tf GROUP BY lexeme
        ),
        bm25 AS (
            SELECT tf.id,
                   sum(ln(1 + (s.n - df.df + 0.5) / (df.df + 0.5))
                       * tf.tf * ($9 + 1) / (tf.tf + $9 * (1 - $10 + $10 * tf.dl / s.avgdl))) AS rank
            FROM tf JOIN df USING (lexeme) CROSS JOIN stats s
            GROUP BY tf.id
        ),
        fts AS (
            SELECT id, ROW_NUMBER() OVER (ORDER BY rank DESC, id) AS rnk
            FROM (SELECT id, rank FROM bm25 ORDER BY rank DESC, id LIMIT $5) f
        )
        """;

    // RRF: score = Σ 1/(k + rank) по веткам, где чанк нашёлся.
    private const string FuseAndSelect = """
        fused AS (
            SELECT COALESCE(v.id, f.id) AS id, v.rnk AS vrank, f.rnk AS frank,
                   COALESCE(1.0 / ($6 + v.rnk), 0) + COALESCE(1.0 / ($6 + f.rnk), 0) AS score
            FROM vec v FULL OUTER JOIN fts f ON v.id = f.id
        )
        SELECT c.id, d.id, d.file_name, d.title, c.page_from, c.page_to, c.header, c.content,
               fused.score::float8, fused.vrank::int, fused.frank::int
        FROM fused
        JOIN chunks c ON c.id = fused.id
        JOIN documents d ON d.id = c.document_id
        ORDER BY fused.score DESC, c.id
        LIMIT $7
        """;

    public async Task<IReadOnlyList<RetrievedChunk>> SearchAsync(
        string query, SearchMode? mode = null, int? k = null, string? variant = null, CancellationToken ct = default)
    {
        var limit = k ?? _o.TopK;
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit, nameof(k));

        var searchMode = mode ?? _o.SearchMode;
        var vectorPool = searchMode == SearchMode.Fts ? 0 : _o.CandidatePool;
        var ftsPool = searchMode == SearchMode.Vector ? 0 : _o.CandidatePool;

        var vector = vectorPool > 0
            ? await EmbedQueryAsync(query, ct)
            : new Vector(new float[EmbeddingDimensions]); // ветка отключена (LIMIT 0), значение не используется

        await using var conn = await db.OpenConnectionAsync(ct);
        await using (var set = new NpgsqlCommand(
            $"SET hnsw.ef_search = {_o.HnswEfSearch}; SET hnsw.iterative_scan = strict_order;", conn))
        {
            await set.ExecuteNonQueryAsync(ct);
        }

        var bm25 = _o.FtsRanking == FtsRanking.Bm25;
        var sql = $"WITH {VectorCte},\n{(bm25 ? Bm25Cte : TsRankCte)},\n{FuseAndSelect}";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue(vector);
        cmd.Parameters.AddWithValue(query);
        cmd.Parameters.AddWithValue(variant ?? _o.Variant);
        cmd.Parameters.AddWithValue(vectorPool);
        cmd.Parameters.AddWithValue(ftsPool);
        cmd.Parameters.AddWithValue(_o.RrfK);
        cmd.Parameters.AddWithValue(limit);
        if (bm25)
        {
            cmd.Parameters.AddWithValue(_o.Bm25HeaderBoost);
            cmd.Parameters.AddWithValue(_o.Bm25K1);
            cmd.Parameters.AddWithValue(_o.Bm25B);
        }
        else
        {
            cmd.Parameters.AddWithValue(_o.FtsWeights);
            cmd.Parameters.AddWithValue(_o.FtsNormalization);
        }

        var result = new List<RetrievedChunk>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            result.Add(new RetrievedChunk(
                ChunkId: r.GetInt64(0),
                DocumentId: r.GetInt32(1),
                FileName: r.GetString(2),
                Title: r.GetString(3),
                PageFrom: r.GetInt32(4),
                PageTo: r.GetInt32(5),
                Header: r.GetString(6),
                Content: r.GetString(7),
                Score: r.GetDouble(8),
                VectorRank: r.IsDBNull(9) ? null : r.GetInt32(9),
                FtsRank: r.IsDBNull(10) ? null : r.GetInt32(10)));
        }
        return result;
    }

    private async Task<Vector> EmbedQueryAsync(string query, CancellationToken ct) =>
        new(await embedder.GenerateVectorAsync(query, cancellationToken: ct));
}
