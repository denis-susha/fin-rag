using FinRag.Core;
using FinRag.Core.Answering;
using Microsoft.Extensions.AI.Evaluation;

namespace FinRag.QualityTests;

/// <summary>Фрагменты, которые увидела модель, в порядке выдачи.</summary>
public sealed class RetrievedContext(IReadOnlyList<RetrievedChunk> chunks)
    : EvaluationContext("Фрагменты", PromptBuilder.BuildContext(chunks))
{
    public IReadOnlyList<RetrievedChunk> Chunks { get; } = chunks;
}