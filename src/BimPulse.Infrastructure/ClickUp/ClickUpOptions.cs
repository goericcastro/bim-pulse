namespace BimPulse.Infrastructure.ClickUp;

public class ClickUpOptions
{
    public const string SectionName = "ClickUp";

    public string ApiToken { get; set; } = string.Empty;
    public string WorkspaceId { get; set; } = string.Empty;

    // List that holds one task per signal awaiting editorial review.
    public string SignalsListId { get; set; } = string.Empty;

    // List that holds alert tasks for failed/degraded ingestion runs.
    public string AlertsListId { get; set; } = string.Empty;
}
