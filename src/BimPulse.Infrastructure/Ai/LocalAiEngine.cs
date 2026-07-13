using BimPulse.Core.Models;
using BimPulse.Core.Services;
using HtmlAgilityPack;

namespace BimPulse.Infrastructure.Ai;

// Default IAiEngine: no external API calls, no cost. Summarizes by cleaning up the
// feed's own text, scores novelty with the same title-overlap heuristic used for
// deduplication, and gives type-based generic guidance. Swap in ClaudeAiEngine
// (see Program.cs) if you want real summarization/classification later.
public class LocalAiEngine(IDeduplicationService dedup) : IAiEngine
{
    private const int SummaryMaxLength = 400;

    public Task<SignalEnrichment> EnrichAsync(Signal signal, IReadOnlyList<Signal> recentRelated, CancellationToken ct = default)
    {
        var summary = Truncate(StripHtml(signal.RawSummary ?? signal.Title), SummaryMaxLength);
        var noveltyScore = dedup.ComputeNoveltyScore(signal.Title, recentRelated);
        var guidance = GuidanceFor(signal.SignalType);

        return Task.FromResult(new SignalEnrichment(summary, guidance, signal.Category, noveltyScore));
    }

    public Task<string> GenerateLinkedInDraftAsync(IReadOnlyList<Signal> signals, CancellationToken ct = default)
    {
        var lines = new List<string> { "Novedades en BIM + IA:", string.Empty };
        lines.AddRange(signals.Select(s => $"- {s.Title} ({s.Source?.Name})\n  {s.Url}"));
        lines.Add(string.Empty);
        lines.Add("#BIM #InteligenciaArtificial #Construccion");

        return Task.FromResult(string.Join("\n", lines));
    }

    private static string GuidanceFor(SignalType type) => type switch
    {
        SignalType.Paper => "Revisa el paper completo para validar metodología y reproducibilidad antes de aplicarlo en un proyecto real.",
        SignalType.Release or SignalType.Changelog => "Pruébalo en un proyecto piloto antes de adoptarlo en producción.",
        SignalType.Patent => "Evalúa con tu equipo legal si afecta herramientas o procesos que ya usas.",
        _ => "Lee la fuente original y evalúa si aplica a tu flujo de trabajo actual."
    };

    private static string StripHtml(string html)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        return doc.DocumentNode.InnerText.Trim();
    }

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength].TrimEnd() + "…";
}
