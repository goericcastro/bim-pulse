using BimPulse.Core.Models;

namespace BimPulse.Core.Services;

public interface IDeduplicationService
{
    // Deterministic hash used to catch the same signal re-fetched from the same source.
    string ComputeContentHash(string title, string sourceName);

    // Finds an existing verified signal that is very likely the same real-world event,
    // even if it came from a different source with a different URL (e.g. a release
    // covered by two different news outlets).
    Task<Signal?> FindLikelyDuplicateAsync(string title, DateTime publishedAt, CancellationToken ct = default);

    // Pure heuristic (no AI call): 100 minus the highest title overlap against
    // recentRelated. Used as NoveltyScore when no AI engine is configured.
    double ComputeNoveltyScore(string title, IReadOnlyList<Signal> recentRelated);
}
