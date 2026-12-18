using FinRag.Core.Answering;
using FinRag.Core.Retrieval;
using FinRag.Core.Storage;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace FinRag.Core;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddFinRag(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RagOptions>(configuration.GetSection(RagOptions.Section));

        services.AddSingleton(sp =>
        {
            var builder = new NpgsqlDataSourceBuilder(Options(sp).ConnectionString);
            builder.UseVector();
            return builder.Build();
        });
        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(
            sp => OllamaClients.Create(Options(sp), Options(sp).EmbeddingModel));
        services.AddSingleton<IChatClient>(
            sp => OllamaClients.Create(Options(sp), Options(sp).ChatModel));

        services.AddSingleton<ChunkStore>();
        services.AddSingleton<HybridRetriever>();
        services.AddSingleton<AnswerService>();
        return services;
    }

    private static RagOptions Options(IServiceProvider sp) => sp.GetRequiredService<IOptions<RagOptions>>().Value;
}
