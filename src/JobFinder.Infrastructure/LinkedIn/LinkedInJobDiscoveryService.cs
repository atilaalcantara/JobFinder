using System.Text.Json;
using JobFinder.Application.LinkedIn;
using JobFinder.Domain;
using JobFinder.Infrastructure.LinkedIn.Client;
using JobFinder.Infrastructure.LinkedIn.Models;
using JobFinder.Infrastructure.LinkedIn.Parsing;
using Microsoft.Extensions.Logging;

namespace JobFinder.Infrastructure.LinkedIn;

/// <summary>
/// Implementação de <see cref="ILinkedInJobDiscoveryService"/> que compõe
/// <see cref="ILinkedInMcpClient"/> (comunicação bruta com o MCP) com os parsers de
/// JobFinder.Infrastructure/LinkedIn/Parsing, isolando completamente o formato frágil
/// do payload scraped do restante da aplicação.
///
/// Fronteira: MCP Raw Result → (este adapter) → Parser → <see cref="JobOpportunity"/>.
/// </summary>
public sealed class LinkedInJobDiscoveryService(
    ILinkedInMcpClient client,
    SearchPostsParser searchPostsParser,
    SearchJobsParser searchJobsParser,
    JobDetailsParser jobDetailsParser,
    ILogger<LinkedInJobDiscoveryService> logger) : ILinkedInJobDiscoveryService
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<IReadOnlyCollection<JobOpportunity>> SearchPostsAsync(
        SearchPostsQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var result = await client.SearchPostsAsync(query, cancellationToken).ConfigureAwait(false);
        var payload = TryDeserialize(result, "search_posts");

        return payload is null ? [] : searchPostsParser.Parse(payload);
    }

    public async Task<IReadOnlyCollection<JobOpportunity>> SearchJobsAsync(
        SearchJobsQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var result = await client.SearchJobsAsync(query, cancellationToken).ConfigureAwait(false);
        var payload = TryDeserialize(result, "search_jobs");

        return payload is null ? [] : searchJobsParser.Parse(payload);
    }

    public async Task<JobOpportunity?> GetJobDetailsAsync(
        string jobId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobId);

        var result = await client.GetJobDetailsAsync(jobId, cancellationToken).ConfigureAwait(false);
        var payload = TryDeserialize(result, "get_job_details");

        return payload is null ? null : jobDetailsParser.Parse(jobId, payload);
    }

    /// <summary>
    /// Desserializa o texto bruto retornado pela tool em <see cref="LinkedInScrapedPayload"/>,
    /// tolerando erro/payload vazio/malformado sem derrubar a execução — apenas loga e
    /// devolve <see langword="null"/> para o chamador tratar como "sem resultados".
    /// </summary>
    private LinkedInScrapedPayload? TryDeserialize(LinkedInMcpToolResult result, string toolName)
    {
        if (result.IsError)
        {
            logger.LogWarning("[LINKEDIN] Tool returned an error; no opportunities will be extracted. tool={ToolName}", toolName);
            return null;
        }

        if (string.IsNullOrWhiteSpace(result.RawText))
        {
            logger.LogInformation("[LINKEDIN] Empty response; no results or payload. tool={ToolName}", toolName);
            return null;
        }

        try
        {
            var payload = JsonSerializer.Deserialize<LinkedInScrapedPayload>(result.RawText, SerializerOptions);
            if (payload is null)
            {
                logger.LogWarning("[LINKEDIN] Payload deserialized as null. tool={ToolName}", toolName);
            }

            return payload;
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "[LINKEDIN] Unexpected payload format; deserialization failed. tool={ToolName}", toolName);
            return null;
        }
    }
}
