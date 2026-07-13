using BimPulse.Core.Models;

namespace BimPulse.Core.Services;

public interface IClickUpClient
{
    // Creates a review task for a newly-ingested signal in the editorial workflow list.
    Task<string> CreateSignalTaskAsync(Signal signal, CancellationToken ct = default);

    // Creates an alert task when an ingestion run fails, so it surfaces in Modo Operador's board.
    Task<string> CreateIngestionAlertTaskAsync(IngestionRun run, string details, CancellationToken ct = default);

    // Registers a system-generated doc (summary, action guide, LinkedIn draft) in ClickUp Docs.
    Task<string> CreateDocAsync(string title, string markdownContent, CancellationToken ct = default);
}
