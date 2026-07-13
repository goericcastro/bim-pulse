namespace BimPulse.Core.Models;

// A verified, deduplicated piece of evidence about an AI+BIM change:
// a paper, release, changelog entry, patent, or news item.
public class Signal
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public required string Url { get; set; }
    public string? RawSummary { get; set; }
    public string? AiSummary { get; set; }
    public string? ActionGuidance { get; set; }

    public SignalType SignalType { get; set; }
    public Category Category { get; set; }
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Unverified;

    // SHA-256 of normalized title+source, used to catch re-posts/duplicates across sources.
    public required string ContentHash { get; set; }
    public int? DuplicateOfSignalId { get; set; }
    public Signal? DuplicateOfSignal { get; set; }

    // 0-100; how novel this is relative to prior signals. Null until scored.
    public double? NoveltyScore { get; set; }

    public DateTime PublishedAt { get; set; }
    public DateTime FetchedAt { get; set; } = DateTime.UtcNow;

    public int SourceId { get; set; }
    public Source? Source { get; set; }

    public string? ClickUpTaskId { get; set; }
    public string? ClickUpDocId { get; set; }

    public bool ReadyForLinkedIn { get; set; }
    public string? LinkedInDraft { get; set; }
}
