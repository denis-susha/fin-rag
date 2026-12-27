using System.Globalization;
using System.Text;
using System.Text.Json;
using FinRag.Core;
using FinRag.Core.Answering;
using FinRag.Core.Retrieval;
using FinRag.Evals;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

Console.OutputEncoding = Encoding.UTF8;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

if (args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine(EvalOptions.Help);
    return 0;
}

if (args is ["--compare", var fileA, var fileB])
{
    RunComparison.Print(fileA, fileB);
    return 0;
}

try
{
    await RunAsync(EvalOptions.ParseArgs(args));
    return 0;
}
catch (CliException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}

static async Task RunAsync(CliArgs cli)
{
    var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
    {
        Args = cli.ConfigArgs,
        ContentRootPath = AppContext.BaseDirectory,
    });
    builder.Services.AddFinRag(builder.Configuration);
    builder.Services.PostConfigure<RagOptions>(o => EvalOptions.Override(o, cli));
    using var host = builder.Build();

    var rag = host.Services.GetRequiredService<IOptions<RagOptions>>().Value;
    var options = EvalOptions.From(cli, rag);
    var questions = LoadQuestions(options.QuestionsPath, options.Only);
    var runner = new EvalRunner(
        host.Services.GetRequiredService<HybridRetriever>(),
        host.Services.GetRequiredService<AnswerService>(),
        new Judge(OllamaClients.Create(rag, rag.JudgeModel), rag),
        options);

    // Режим рассуждений пишем рядом с моделью, чтобы он остался в файле прогона.
    var chatModel = rag.Think is { } think ? $"{rag.ChatModel} think={(think ? "true" : "false")}" : rag.ChatModel;
    var startedAt = DateTimeOffset.Now;
    Console.WriteLine($"{options.Label}: {questions.Count} вопросов, variant={options.Variant}, mode={options.Mode}, k={options.K}, " +
                      (options.RetrievalOnly ? "только поиск" : $"chat={chatModel}" + (options.UseJudge ? $", judge={rag.JudgeModel}" : "")));

    var results = new List<QuestionResult>();
    foreach (var question in questions)
    {
        var (result, context) = await runner.RunAsync(question);
        results.Add(result);

        if (options.DumpPromptPath is { } path)
        {
            var messages = PromptBuilder.BuildMessages(question.Question, context, rag.PromptLayout)
                .Select(m => new { role = m.Role.Value, content = m.Text });
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(messages, EvalReport.Json));
        }
        if (options.ShowContext) Console.WriteLine(PromptBuilder.BuildContext(context));
        EvalReport.PrintQuestion(result, withAnswer: options.Only is not null);
    }

    var summary = EvalMetrics.Summarize(results, options, chatModel, rag.JudgeModel, startedAt);
    EvalReport.PrintSummary(summary);

    var judgeErrors = results.Count(r => r.Judge is { Failed: true });
    if (judgeErrors > 0)
        Console.WriteLine($"ВНИМАНИЕ: судья не смог оценить ответов: {judgeErrors}; они засчитаны как incorrect, score занижен");

    if (options.Only is null)
    {
        var file = await EvalReport.SaveAsync(RepoPaths.Resolve("eval/results"), summary, results, options.RetrievalOnly);
        Console.WriteLine($"\nрезультаты: {file}");
    }
}

static List<EvalQuestion> LoadQuestions(string path, IReadOnlySet<string>? only)
{
    var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    var file = RepoPaths.Resolve(path);
    if (!File.Exists(file)) throw new CliException($"--questions: нет файла {file}");

    var questions = File.ReadLines(file)
        .Where(l => !string.IsNullOrWhiteSpace(l))
        .Select(l => JsonSerializer.Deserialize<EvalQuestion>(l, json)!)
        .ToList();
    if (only is null) return questions;

    var unknown = only.Except(questions.Select(q => q.Id)).ToList();
    if (unknown.Count > 0) throw new CliException($"--only: нет вопросов {string.Join(", ", unknown)}");
    return questions.Where(q => only.Contains(q.Id)).ToList();
}
