using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BimPulse.Core.Models;
using BimPulse.Core.Services;
using BimPulse.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BimPulse.Infrastructure.Dedup;

public partial class DeduplicationService(IDbContextFactory<BimPulseDbContext> dbFactory) : IDeduplicationService
{
    // Same real-world event reported around the same date is treated as a duplicate
    // once titles overlap by this much (Jaccard similarity over word sets).
    private const double SimilarityThreshold = 0.6;
    private static readonly TimeSpan MatchWindow = TimeSpan.FromDays(3);

    public string ComputeContentHash(string title, string sourceName)
    {
        var normalized = $"{Normalize(title)}|{Normalize(sourceName)}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(bytes);
    }

    public async Task<Signal?> FindLikelyDuplicateAsync(string title, DateTime publishedAt, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var windowStart = publishedAt - MatchWindow;
        var windowEnd = publishedAt + MatchWindow;

        var candidates = await db.Signals
            .Where(s => s.VerificationStatus != VerificationStatus.Duplicate
                        && s.PublishedAt >= windowStart && s.PublishedAt <= windowEnd)
            .ToListAsync(ct);

        var titleTokens = Tokenize(title);
        if (titleTokens.Count == 0) return null;

        Signal? best = null;
        var bestScore = 0.0;

        foreach (var candidate in candidates)
        {
            var score = JaccardSimilarity(titleTokens, Tokenize(candidate.Title));
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return bestScore >= SimilarityThreshold ? best : null;
    }

    public double ComputeNoveltyScore(string title, IReadOnlyList<Signal> recentRelated)
    {
        if (recentRelated.Count == 0) return 100;

        var titleTokens = Tokenize(title);
        var maxSimilarity = recentRelated.Max(s => JaccardSimilarity(titleTokens, Tokenize(s.Title)));
        return Math.Round((1 - maxSimilarity) * 100, 0);
    }

    private static HashSet<string> Tokenize(string text) =>
        NonWordRegex().Split(Normalize(text))
            .Where(t => t.Length > 2)
            .ToHashSet();

    private static double JaccardSimilarity(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0;
        var intersection = a.Intersect(b).Count();
        var union = a.Union(b).Count();
        return union == 0 ? 0 : (double)intersection / union;
    }

    private static string Normalize(string text) => text.Trim().ToLowerInvariant();

    [GeneratedRegex(@"[^\w]+")]
    private static partial Regex NonWordRegex();
}
