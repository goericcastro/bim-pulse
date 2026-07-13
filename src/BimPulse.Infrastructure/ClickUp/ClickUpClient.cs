using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BimPulse.Core.Models;
using BimPulse.Core.Services;
using Microsoft.Extensions.Options;

namespace BimPulse.Infrastructure.ClickUp;

// Thin wrapper over the ClickUp REST API (tasks = v2, docs = v3).
// Requires ClickUp:ApiToken / WorkspaceId / SignalsListId / AlertsListId configured
// via user secrets before it can reach the real API.
public class ClickUpClient(HttpClient httpClient, IOptions<ClickUpOptions> options) : IClickUpClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ClickUpOptions _options = options.Value;

    public Task<string> CreateSignalTaskAsync(Signal signal, CancellationToken ct = default)
    {
        var description = $"""
            **Fuente:** {signal.Source?.Name}
            **Tipo:** {signal.SignalType}
            **Categoría:** {signal.Category}
            **Novedad:** {signal.NoveltyScore?.ToString("0") ?? "sin evaluar"}

            {signal.AiSummary ?? signal.RawSummary}

            {signal.Url}
            """;

        return CreateTaskAsync(_options.SignalsListId, signal.Title, description, ct);
    }

    public Task<string> CreateIngestionAlertTaskAsync(IngestionRun run, string details, CancellationToken ct = default)
    {
        var name = $"Corrida de ingesta con errores — {run.StartedAt:yyyy-MM-dd HH:mm} UTC";
        return CreateTaskAsync(_options.AlertsListId, name, details, ct);
    }

    private async Task<string> CreateTaskAsync(string listId, string name, string description, CancellationToken ct)
    {
        var request = BuildRequest(HttpMethod.Post, $"https://api.clickup.com/api/v2/list/{listId}/task",
            new { name, description });

        using var response = await httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadAsStringAsync(ct);
        var parsed = JsonSerializer.Deserialize<ClickUpTaskResponse>(body, JsonOptions)
            ?? throw new InvalidOperationException("ClickUp no devolvió una tarea válida.");
        return parsed.Id;
    }

    public async Task<string> CreateDocAsync(string title, string markdownContent, CancellationToken ct = default)
    {
        var createDocRequest = BuildRequest(
            HttpMethod.Post,
            $"https://api.clickup.com/api/v3/workspaces/{_options.WorkspaceId}/docs",
            new { name = title, visibility = "PRIVATE", create_page = true });

        using var createDocResponse = await httpClient.SendAsync(createDocRequest, ct);
        createDocResponse.EnsureSuccessStatusCode();

        var docBody = await createDocResponse.Content.ReadAsStringAsync(ct);
        var doc = JsonSerializer.Deserialize<ClickUpDocResponse>(docBody, JsonOptions)
            ?? throw new InvalidOperationException("ClickUp no devolvió un doc válido.");

        if (doc.Pages is [var firstPage, ..])
        {
            var updatePageRequest = BuildRequest(
                HttpMethod.Put,
                $"https://api.clickup.com/api/v3/workspaces/{_options.WorkspaceId}/docs/{doc.Id}/pages/{firstPage.Id}",
                new { content = markdownContent, content_format = "text/md" });

            using var updateResponse = await httpClient.SendAsync(updatePageRequest, ct);
            updateResponse.EnsureSuccessStatusCode();
        }

        return doc.Id;
    }

    private HttpRequestMessage BuildRequest(HttpMethod method, string url, object body)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiToken))
        {
            throw new InvalidOperationException(
                "ClickUp:ApiToken no está configurado. Agrégalo con 'dotnet user-secrets set ClickUp:ApiToken <token>' en BimPulse.Web.");
        }

        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("Authorization", _options.ApiToken);
        request.Content = new StringContent(
            JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json");
        return request;
    }

    private record ClickUpTaskResponse(string Id);
    private record ClickUpDocResponse(string Id, List<ClickUpPageResponse>? Pages);
    private record ClickUpPageResponse(string Id);
}
