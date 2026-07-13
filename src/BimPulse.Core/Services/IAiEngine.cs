using BimPulse.Core.Models;

namespace BimPulse.Core.Services;

public record SignalEnrichment(
    string AiSummary,
    string ActionGuidance,
    Category Category,
    double NoveltyScore);

public interface IAiEngine
{
    // Summarizes, classifies, and scores novelty for a freshly-ingested signal.
    // recentRelated gives the model the signals we already know about (same category,
    // last ~30 days) so novelty is judged relative to what's already been reported,
    // not in isolation.
    Task<SignalEnrichment> EnrichAsync(Signal signal, IReadOnlyList<Signal> recentRelated, CancellationToken ct = default);

    // Drafts a LinkedIn-ready post from one or more signals for Modo LinkedIn.
    Task<string> GenerateLinkedInDraftAsync(IReadOnlyList<Signal> signals, CancellationToken ct = default);
}
