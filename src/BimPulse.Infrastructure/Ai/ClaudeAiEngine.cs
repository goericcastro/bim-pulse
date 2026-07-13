using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BimPulse.Core.Models;
using BimPulse.Core.Services;
using Microsoft.Extensions.Options;

namespace BimPulse.Infrastructure.Ai;

public class ClaudeAiEngine(HttpClient httpClient, IOptions<ClaudeOptions> options) : IAiEngine
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ClaudeOptions _options = options.Value;

    public async Task<SignalEnrichment> EnrichAsync(Signal signal, IReadOnlyList<Signal> recentRelated, CancellationToken ct = default)
    {
        var contextBlock = recentRelated.Count == 0
            ? "(no hay señales previas recientes en esta categoría — evalúa novedad en términos absolutos)"
            : string.Join("\n", recentRelated.Select(s =>
                $"- [{s.PublishedAt:yyyy-MM-dd}] {s.Title}: {s.AiSummary ?? s.RawSummary}"));

        var prompt = $$"""
            Eres un analista que sigue la intersección entre BIM (Building Information
            Modeling) e Inteligencia Artificial para ingenieros y arquitectos.

            Analiza esta señal y responde ÚNICAMENTE con JSON válido, sin texto adicional,
            con este esquema exacto:
            {
              "aiSummary": "resumen de 2-3 frases en español, orientado a qué cambia en la práctica",
              "actionGuidance": "1-2 frases concretas sobre si vale la pena probarlo ahora, y cómo",
              "category": "Software" | "Normativas" | "InteligenciaArtificial" | "Metodologia" | "Patentes" | "Otros",
              "noveltyScore": número de 0 a 100
            }

            Para noveltyScore: compara la señal contra la lista de señales ya conocidas más abajo
            (mismo dominio, últimos ~30 días). Si esta señal es en esencia un rehash, una cobertura
            duplicada o un incremento menor de algo ya listado, dale un puntaje bajo (0-30). Si aporta
            información genuinamente nueva no cubierta por la lista, dale un puntaje alto (70-100).

            Señales ya conocidas recientemente en esta categoría:
            {{contextBlock}}

            Señal a evaluar:
            Título: {{signal.Title}}
            Fuente: {{signal.Source?.Name}}
            Resumen original: {{signal.RawSummary}}
            """;

        var responseText = await CallClaudeAsync(prompt, ct);
        var parsed = JsonSerializer.Deserialize<ClaudeEnrichmentResponse>(ExtractJson(responseText), JsonOptions)
            ?? throw new InvalidOperationException("Claude no devolvió un JSON válido para EnrichAsync.");

        return new SignalEnrichment(
            parsed.AiSummary,
            parsed.ActionGuidance,
            Enum.TryParse<Category>(parsed.Category, out var category) ? category : signal.Category,
            parsed.NoveltyScore);
    }

    public async Task<string> GenerateLinkedInDraftAsync(IReadOnlyList<Signal> signals, CancellationToken ct = default)
    {
        var signalList = string.Join("\n\n", signals.Select(s =>
            $"- {s.Title} ({s.Source?.Name}): {s.AiSummary ?? s.RawSummary}\n  {s.Url}"));

        var prompt = $"""
            Escribe un post de LinkedIn en español sobre las siguientes señales de BIM + IA.
            Tono profesional pero directo, para ingenieros/arquitectos. Máximo 200 palabras.
            Incluye 2-3 hashtags relevantes al final. Responde solo con el texto del post,
            sin comillas ni explicación adicional.

            Señales:
            {signalList}
            """;

        return await CallClaudeAsync(prompt, ct);
    }

    private async Task<string> CallClaudeAsync(string prompt, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new InvalidOperationException(
                "Claude:ApiKey no está configurado. Agrégalo con 'dotnet user-secrets set Claude:ApiKey <key>' en BimPulse.Web.");
        }

        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
        request.Headers.Add("x-api-key", _options.ApiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");

        var body = new ClaudeRequest(
            _options.Model,
            _options.MaxTokens,
            [new ClaudeMessage("user", prompt)]);

        request.Content = new StringContent(
            JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json");
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var response = await httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var responseBody = await response.Content.ReadAsStringAsync(ct);
        var parsed = JsonSerializer.Deserialize<ClaudeApiResponse>(responseBody, JsonOptions)
            ?? throw new InvalidOperationException("Respuesta vacía de la API de Claude.");

        return parsed.Content.FirstOrDefault()?.Text
            ?? throw new InvalidOperationException("La respuesta de Claude no contenía texto.");
    }

    // Claude sometimes wraps JSON in prose or code fences despite instructions; grab the outermost braces.
    private static string ExtractJson(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        return start >= 0 && end > start ? text[start..(end + 1)] : text;
    }

    private record ClaudeRequest(string Model, int MaxTokens, List<ClaudeMessage> Messages);
    private record ClaudeMessage(string Role, string Content);
    private record ClaudeApiResponse([property: JsonPropertyName("content")] List<ClaudeContentBlock> Content);
    private record ClaudeContentBlock(string Text);

    private record ClaudeEnrichmentResponse(
        string AiSummary,
        string ActionGuidance,
        string Category,
        double NoveltyScore);
}
