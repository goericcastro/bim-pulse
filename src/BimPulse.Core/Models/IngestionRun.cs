namespace BimPulse.Core.Models;

// One execution of the feed-sync background job. Drives the "corridas y estados
// de automatización" view in Modo Operador.
public class IngestionRun
{
    public int Id { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public IngestionRunStatus Status { get; set; } = IngestionRunStatus.Running;

    public int SourcesProcessed { get; set; }
    public int SignalsFound { get; set; }
    public int SignalsNew { get; set; }
    public int SignalsDuplicate { get; set; }

    public List<IngestionLogEntry> LogEntries { get; set; } = [];
}
