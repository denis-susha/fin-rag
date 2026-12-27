using FinRag.Core;

namespace FinRag.Evals;

/// <summary>Параметры прогона evals.</summary>
public sealed record EvalOptions
{
    public const string Help = """
        Прогон evals по eval/questions.jsonl.
          --variant NAME       вариант индекса (Rag:Variant)
          --mode hybrid|vector|fts
          --k N                сколько чанков отдавать в генерацию (Rag:TopK)
          --retrieval-only     только метрики поиска, без генерации и судьи
          --no-judge           генерация без LLM-судьи
          --chat-model M       модель генерации (Rag:ChatModel)
          --judge-model M      модель судьи (Rag:JudgeModel)
          --think true|false   рассуждения модели генерации (Rag:Think); для qwen3 — false
          --label TEXT         название эксперимента для EXPERIMENTS.md
          --prompt questionlast|questionfirstandlast
          --fts tsrank|bm25    ранжирование полнотекстовой ветки (Rag:FtsRanking)
          --bm25-k1 X / --bm25-b X / --header-boost X
          --fts-norm N         нормализация ts_rank_cd (Rag:FtsNormalization)
          --fts-weights W      веса {D,C,B,A} (Rag:FtsWeights)
          --rrf-k N            константа RRF (Rag:RrfK)
          --Rag:Имя=значение   переопределить любую другую настройку из секции Rag
          --only q01,q02       прогнать только эти вопросы (в EXPERIMENTS.md не пишется)
          --show-context       печатать фрагменты, попавшие в контекст
          --dump-prompt PATH   сохранить промпт (последнего вопроса прогона) в JSON
          --questions PATH     использовать другой файл вопросов (по умолчанию eval/questions.jsonl)
          --compare PATH PATH  сравнить прогоны между собой
        """;

    public required string Variant { get; init; }
    public required SearchMode Mode { get; init; }
    public required int K { get; init; }
    public required string Label { get; init; }
    public bool RetrievalOnly { get; init; }
    public bool UseJudge { get; init; }
    public IReadOnlySet<string>? Only { get; init; }
    public bool ShowContext { get; init; }
    public string? DumpPromptPath { get; init; }
    public string QuestionsPath { get; init; } = DefaultQuestions;

    private const string DefaultQuestions = "eval/questions.jsonl";

    public static CliArgs ParseArgs(string[] args) => CliArgs.Parse(args,
        flags: ["--retrieval-only", "--no-judge", "--show-context"],
        options:
        [
            "--variant", "--mode", "--k", "--chat-model", "--judge-model", "--think", "--label", "--prompt", "--fts",
            "--bm25-k1", "--bm25-b", "--header-boost", "--fts-norm", "--fts-weights", "--rrf-k", "--only", "--dump-prompt",
            "--questions"
        ]);

    /// <summary>Переносит в RagOptions параметры пайплайна, заданные флагами.</summary>
    public static void Override(RagOptions o, CliArgs args)
    {
        o.ChatModel = args.Get("--chat-model") ?? o.ChatModel;
        o.JudgeModel = args.Get("--judge-model") ?? o.JudgeModel;
        o.Think = args.Get("--think") switch
        {
            null => o.Think,
            "true" => true,
            "false" => false,
            var s => throw new CliException($"--think: «{s}» — нужно true или false"),
        };
        o.PromptLayout = args.GetEnum<PromptLayout>("--prompt") ?? o.PromptLayout;
        o.FtsRanking = args.GetEnum<FtsRanking>("--fts") ?? o.FtsRanking;
        o.Bm25K1 = args.GetDouble("--bm25-k1") ?? o.Bm25K1;
        o.Bm25B = args.GetDouble("--bm25-b") ?? o.Bm25B;
        o.Bm25HeaderBoost = args.GetDouble("--header-boost") ?? o.Bm25HeaderBoost;
        o.FtsNormalization = args.GetInt("--fts-norm") ?? o.FtsNormalization;
        o.FtsWeights = args.Get("--fts-weights") ?? o.FtsWeights;
        o.RrfK = args.GetInt("--rrf-k") ?? o.RrfK;
    }

    public static EvalOptions From(CliArgs args, RagOptions rag)
    {
        var variant = args.Get("--variant") ?? rag.Variant;
        var mode = args.GetEnum<SearchMode>("--mode") ?? rag.SearchMode;
        var k = args.GetInt("--k") ?? rag.TopK;
        if (k <= 0) throw new CliException("--k: должно быть больше 0");
        var retrievalOnly = args.Has("--retrieval-only");

        return new EvalOptions
        {
            Variant = variant,
            Mode = mode,
            K = k,
            Label = args.Get("--label") ?? $"{variant} / {mode.ToString().ToLowerInvariant()} / k={k}",
            RetrievalOnly = retrievalOnly,
            UseJudge = !retrievalOnly && !args.Has("--no-judge"),
            Only = args.Get("--only")?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet(),
            ShowContext = args.Has("--show-context"),
            DumpPromptPath = args.Get("--dump-prompt"),
            QuestionsPath = args.Get("--questions") ?? DefaultQuestions,
        };
    }
}
