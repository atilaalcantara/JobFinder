using JobFinder.Application.LinkedIn;
using JobFinder.Infrastructure.LinkedIn.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace JobFinder.Infrastructure.LinkedIn.Client;

/// <summary>
/// Implementação concreta de <see cref="ILinkedInMcpClient"/> usando o SDK oficial
/// C# do Model Context Protocol (pacote ModelContextProtocol), via transporte
/// Streamable HTTP. A conexão é estabelecida sob demanda (lazy) na primeira chamada
/// e reutilizada nas chamadas seguintes.
/// </summary>
public sealed class LinkedInMcpClient(
    IOptions<LinkedInMcpOptions> options,
    ILogger<LinkedInMcpClient> logger) : ILinkedInMcpClient, IAsyncDisposable
{
    private const int LogTextPreviewLength = 300;

    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private McpClient? _client;

    public Task<LinkedInMcpToolResult> SearchPostsAsync(
        SearchPostsQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        Dictionary<string, object?> arguments = new() { ["keywords"] = query.Keywords };
        if (query.DatePosted is not null)
        {
            arguments["date_posted"] = query.DatePosted;
        }

        if (query.MaxPages is not null)
        {
            arguments["max_pages"] = query.MaxPages.Value;
        }

        return CallToolAsync("search_posts", arguments, cancellationToken);
    }

    public Task<LinkedInMcpToolResult> SearchJobsAsync(
        SearchJobsQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        Dictionary<string, object?> arguments = new() { ["keywords"] = query.Keywords };
        if (query.Location is not null)
        {
            arguments["location"] = query.Location;
        }

        if (query.MaxPages is not null)
        {
            arguments["max_pages"] = query.MaxPages.Value;
        }

        if (query.DatePosted is not null)
        {
            arguments["date_posted"] = query.DatePosted;
        }

        if (query.JobType is not null)
        {
            arguments["job_type"] = query.JobType;
        }

        if (query.ExperienceLevel is not null)
        {
            arguments["experience_level"] = query.ExperienceLevel;
        }

        if (query.WorkType is not null)
        {
            arguments["work_type"] = query.WorkType;
        }

        if (query.EasyApply is not null)
        {
            arguments["easy_apply"] = query.EasyApply.Value;
        }

        if (query.SortBy is not null)
        {
            arguments["sort_by"] = query.SortBy;
        }

        return CallToolAsync("search_jobs", arguments, cancellationToken);
    }

    public Task<LinkedInMcpToolResult> GetJobDetailsAsync(
        string jobId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobId);

        // ACHADO DO SPIKE: job_id deve ser enviado como STRING mesmo sendo numérico,
        // senão a validação Pydantic do servidor MCP rejeita a chamada.
        Dictionary<string, object?> arguments = new() { ["job_id"] = jobId };

        return CallToolAsync("get_job_details", arguments, cancellationToken);
    }

    public Task<LinkedInMcpToolResult> GetPersonProfileAsync(
        string linkedinUsername, string? sections, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(linkedinUsername);

        Dictionary<string, object?> arguments = new() { ["linkedin_username"] = linkedinUsername };
        if (!string.IsNullOrWhiteSpace(sections)) arguments["sections"] = sections;
        return CallToolAsync("get_person_profile", arguments, cancellationToken);
    }

    private async Task<LinkedInMcpToolResult> CallToolAsync(
        string toolName,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken cancellationToken)
    {
        var configuration = options.Value;
        Exception? lastException = null;

        for (var attempt = 1; attempt <= configuration.MaxAttempts; attempt++)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(configuration.ToolTimeoutSeconds));

            try
            {
                var client = await GetOrCreateClientAsync(timeoutCts.Token).ConfigureAwait(false);
                logger.LogDebug("[LINKEDIN] Calling MCP tool. tool={ToolName} attempt={Attempt}/{MaxAttempts}", toolName, attempt, configuration.MaxAttempts);

                var result = await client
                    .CallToolAsync(toolName, arguments, cancellationToken: timeoutCts.Token)
                    .ConfigureAwait(false);

                var text = ExtractText(result);
                var isError = result.IsError == true;

                if (isError && IsAuthenticationRequired(text))
                {
                    logger.LogWarning("[LINKEDIN] Authentication is required; the persisted session is invalid or missing.");
                    throw new LinkedInAuthenticationRequiredException(
                        "The persisted LinkedIn session is invalid or missing. Run the Docker login viewer and try again.");
                }

                if (isError && IsTransientToolError(text) && attempt < configuration.MaxAttempts)
                {
                    logger.LogWarning(
                        "[LINKEDIN] MCP tool reported a transient error; retrying. tool={ToolName} attempt={Attempt}/{MaxAttempts} delaySeconds={DelaySeconds} response={Preview}",
                        toolName, attempt, configuration.MaxAttempts, RetryDelaySeconds(configuration, attempt), Preview(text));
                    await DelayBeforeRetryAsync(configuration, attempt, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (isError)
                    logger.LogWarning("[LINKEDIN] MCP tool returned an error. tool={ToolName} response={Preview}", toolName, Preview(text));
                else
                    logger.LogDebug("[LINKEDIN] MCP tool completed. tool={ToolName} attempt={Attempt}", toolName, attempt);

                return new LinkedInMcpToolResult(isError, text);
            }
            catch (LinkedInAuthenticationRequiredException)
            {
                throw;
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                lastException = new TimeoutException(
                    $"MCP tool '{toolName}' exceeded the {configuration.ToolTimeoutSeconds}s timeout.", ex);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lastException = ex;
            }

            if (attempt < configuration.MaxAttempts)
            {
                logger.LogWarning(
                    "[LINKEDIN] MCP tool call failed; reconnecting and retrying. tool={ToolName} attempt={Attempt}/{MaxAttempts} delaySeconds={DelaySeconds} error={Error}",
                    toolName, attempt, configuration.MaxAttempts, RetryDelaySeconds(configuration, attempt), lastException!.Message);
                await ResetClientAsync().ConfigureAwait(false);
                await DelayBeforeRetryAsync(configuration, attempt, cancellationToken).ConfigureAwait(false);
            }
        }

        logger.LogError(lastException, "[LINKEDIN] MCP tool call exhausted retries. tool={ToolName} attempts={Attempts}", toolName, configuration.MaxAttempts);
        throw new LinkedInMcpException(
            $"LinkedIn MCP tool '{toolName}' failed after {configuration.MaxAttempts} attempts.", lastException!);
    }

    private static bool IsTransientToolError(string? text) =>
        text?.Contains("browser is busy", StringComparison.OrdinalIgnoreCase) == true
        || text?.Contains("setup", StringComparison.OrdinalIgnoreCase) == true
        || text?.Contains("in progress", StringComparison.OrdinalIgnoreCase) == true
        || text?.Contains("timeout", StringComparison.OrdinalIgnoreCase) == true;

    private static bool IsAuthenticationRequired(string? text) =>
        text?.Contains("No valid LinkedIn session", StringComparison.OrdinalIgnoreCase) == true
        || text?.Contains("login required", StringComparison.OrdinalIgnoreCase) == true;

    private static int RetryDelaySeconds(LinkedInMcpOptions configuration, int attempt) =>
        configuration.RetryDelaySeconds * attempt;

    private static Task DelayBeforeRetryAsync(
        LinkedInMcpOptions configuration,
        int attempt,
        CancellationToken cancellationToken) =>
        Task.Delay(TimeSpan.FromSeconds(RetryDelaySeconds(configuration, attempt)), cancellationToken);

    private static string? ExtractText(CallToolResult result)
    {
        var textBlocks = result.Content.OfType<TextContentBlock>().ToList();
        return textBlocks.Count == 0 ? null : string.Concat(textBlocks.Select(block => block.Text));
    }

    /// <summary>Trecho curto para logging — nunca loga o corpo completo (pode conter texto de posts/vagas).</summary>
    private static string Preview(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return text.Length > LogTextPreviewLength ? text[..LogTextPreviewLength] + "…" : text;
    }

    private async Task<McpClient> GetOrCreateClientAsync(CancellationToken cancellationToken)
    {
        if (_client is not null)
        {
            return _client;
        }

        await _connectionLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_client is not null)
            {
                return _client;
            }

            var endpoint = options.Value.Endpoint;

            // Não logar nada além do endpoint configurado — nenhuma sessão/cookie/credencial passa por aqui.
            logger.LogInformation("[LINKEDIN] Connecting to MCP server. endpoint={Endpoint}", endpoint);

            var transport = new HttpClientTransport(new HttpClientTransportOptions
            {
                Endpoint = new Uri(endpoint),
                TransportMode = HttpTransportMode.StreamableHttp,
            });

            _client = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken).ConfigureAwait(false);
            logger.LogInformation("[LINKEDIN] MCP connection established.");
            return _client;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "[LINKEDIN] MCP connection failed. endpoint={Endpoint}", options.Value.Endpoint);
            throw new LinkedInMcpException(
                "Falha ao conectar ao LinkedIn MCP. Verifique se o container Docker está em execução " +
                "e se o endpoint configurado está correto.", ex);
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    private async Task ResetClientAsync()
    {
        await _connectionLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_client is null) return;
            await _client.DisposeAsync().ConfigureAwait(false);
            _client = null;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_client is not null)
        {
            await _client.DisposeAsync().ConfigureAwait(false);
        }

        _connectionLock.Dispose();
    }
}
