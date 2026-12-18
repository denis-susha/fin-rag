using FinRag.Core;
using FinRag.Core.Storage;
using FinRag.Ingest;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine(IngestOptions.Help);
    return 0;
}

try
{
    var cli = IngestOptions.ParseArgs(args);
    if (cli.Get("--dump") is { } pdf)
    {
        DumpCommand.Run(pdf, cli);
        return 0;
    }

    var options = IngestOptions.From(cli);
    var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
    {
        Args = cli.ConfigArgs,
        ContentRootPath = AppContext.BaseDirectory,
    });
    builder.Services.AddFinRag(builder.Configuration);
    using var host = builder.Build();

    var store = host.Services.GetRequiredService<ChunkStore>();
    await store.EnsureSchemaAsync();

    if (cli.Has("--list"))
    {
        foreach (var v in await store.ListVariantsAsync())
            Console.WriteLine($"{v.Name,-28} chunks={v.Chunks,5} docs={v.Documents}");
        return 0;
    }

    var rag = host.Services.GetRequiredService<IOptions<RagOptions>>().Value;
    var embedder = host.Services.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();
    await new Indexer(store, embedder, options).RunAsync(RepoPaths.Resolve(options.DocsPath ?? rag.DocsPath));
    return 0;
}
catch (CliException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}
