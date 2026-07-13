namespace BimPulse.Core.Models;

public enum IngestionLogLevel
{
    Info,
    Warning,
    Error
}

public class IngestionLogEntry
{
    public int Id { get; set; }
    public int IngestionRunId { get; set; }
    public IngestionRun? IngestionRun { get; set; }

    public int? SourceId { get; set; }
    public Source? Source { get; set; }

    public IngestionLogLevel Level { get; set; }
    public required string Message { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
