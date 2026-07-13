namespace BimPulse.Core.Models;

public class Source
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string FeedUrl { get; set; }
    public Category DefaultCategory { get; set; }
    public SignalType DefaultSignalType { get; set; } = SignalType.News;
    public bool IsActive { get; set; } = true;
    public DateTime? LastFetchedAt { get; set; }

    public List<Signal> Signals { get; set; } = [];
}
