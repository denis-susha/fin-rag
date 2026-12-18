CREATE EXTENSION IF NOT EXISTS vector;

CREATE TABLE IF NOT EXISTS documents (
    id          serial PRIMARY KEY,
    file_name   text NOT NULL UNIQUE,
    title       text NOT NULL,
    page_count  int  NOT NULL,
    sha256      text NOT NULL
);

-- variant: имя конфигурации индекса (экстракция + чанкинг + заголовок),
-- чтобы несколько вариантов жили рядом и сравнивались в evals.
CREATE TABLE IF NOT EXISTS chunks (
    id          bigserial PRIMARY KEY,
    document_id int  NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
    variant     text NOT NULL,
    ord         int  NOT NULL,
    page_from   int  NOT NULL,
    page_to     int  NOT NULL,
    header      text NOT NULL DEFAULT '',
    content     text NOT NULL,
    embedding   vector(1024) NOT NULL,
    -- заголовок (документ › подраздел) с весом A, текст — с весом B:
    -- BM25 считает позиции A с множителем Rag:Bm25HeaderBoost; в режиме ts_rank веса задаёт Rag:FtsWeights
    tsv         tsvector GENERATED ALWAYS AS (
                    setweight(to_tsvector('russian', header), 'A') ||
                    setweight(to_tsvector('russian', content), 'B')) STORED
);

CREATE INDEX IF NOT EXISTS chunks_variant_idx ON chunks (variant);
CREATE INDEX IF NOT EXISTS chunks_doc_idx     ON chunks (document_id, variant);
CREATE INDEX IF NOT EXISTS chunks_tsv_idx     ON chunks USING gin (tsv);
CREATE INDEX IF NOT EXISTS chunks_hnsw_idx    ON chunks USING hnsw (embedding vector_cosine_ops);
