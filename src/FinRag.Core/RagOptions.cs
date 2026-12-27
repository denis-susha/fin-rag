namespace FinRag.Core;

public sealed class RagOptions
{
    public const string Section = "Rag";

    public string ConnectionString { get; set; } = "Host=localhost;Port=5433;Username=finrag;Password=finrag;Database=finrag";
    public string OllamaUrl { get; set; } = "http://localhost:11434";
    public string ChatModel { get; set; } = "qwen2.5:7b";
    /// <summary>
    /// Рассуждения модели генерации (поле think запроса Ollama). null — не передавать, как для qwen2.5;
    /// false — выключить. qwen3 по умолчанию рассуждает: E9b дал пустой ответ и лишние отказы.
    /// </summary>
    public bool? Think { get; set; }
    public string EmbeddingModel { get; set; } = "bge-m3";
    public string JudgeModel { get; set; } = "qwen2.5:7b";

    /// <summary>Каталог с PDF относительно корня репозитория.</summary>
    public string DocsPath { get; set; } = "docs/alfabank";

    /// <summary>Вариант индекса по умолчанию для API и evals.</summary>
    public string Variant { get; set; } = "rows-1200-o200-hdr";
    public SearchMode SearchMode { get; set; } = SearchMode.Hybrid;

    /// <summary>Сколько чанков отдавать в генерацию (E8: 12 лучше 4 и 8; ~6 тыс. токенов, влезает в NumCtx 8192).</summary>
    public int TopK { get; set; } = 12;
    /// <summary>
    /// Потолок k для /api/chat. При k=20 промпт занимает 8,5–10,4 тыс. токенов, не влезает в NumCtx,
    /// и Ollama молча отрезает его начало. Увеличивать только вместе с NumCtx.
    /// </summary>
    public int MaxTopK { get; set; } = 14;
    /// <summary>Сколько кандидатов брать из каждого ретривера до RRF.</summary>
    public int CandidatePool { get; set; } = 50;
    public int RrfK { get; set; } = 60;
    public int HnswEfSearch { get; set; } = 100;

    /// <summary>Ранжирование полнотекстовой ветки.</summary>
    public FtsRanking FtsRanking { get; set; } = FtsRanking.Bm25;
    public double Bm25K1 { get; set; } = 1.2;
    public double Bm25B { get; set; } = 0.75;
    /// <summary>Во сколько раз вхождение леммы в заголовок чанка (вес A) весомее вхождения в текст.</summary>
    public double Bm25HeaderBoost { get; set; } = 2.0;

    /// <summary>Нормализация ts_rank_cd по длине (битовая маска Postgres: 0 — нет, 1 — log длины, 2 — длина, 32 — rank/(rank+1)).</summary>
    public int FtsNormalization { get; set; } = 0;
    /// <summary>Веса {D,C,B,A} для ts_rank_cd; заголовок чанка — A, текст — B. {1,1,1,1} — без весов.</summary>
    public string FtsWeights { get; set; } = "{1,1,1,1}";

    public PromptLayout PromptLayout { get; set; } = PromptLayout.QuestionFirstAndLast;
    public int NumCtx { get; set; } = 8192;
    public float Temperature { get; set; } = 0.1f;
}
