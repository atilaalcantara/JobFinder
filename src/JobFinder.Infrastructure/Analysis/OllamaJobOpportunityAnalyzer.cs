using System.Diagnostics;
using System.Text;
using System.Text.Json;
using JobFinder.Application.Analysis;
using JobFinder.Domain;
using JobFinder.Infrastructure.Analysis.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OllamaSharp;
using OllamaSharp.Models.Chat;
using OllamaSharp.Models.Exceptions;

namespace JobFinder.Infrastructure.Analysis;

/// <summary>
/// Implementação de <see cref="IJobOpportunityAnalyzer"/> usando o SDK oficial OllamaSharp,
/// via a API nativa de baixo nível (<see cref="OllamaApiClient.ChatAsync(ChatRequest, CancellationToken)"/>)
/// em vez de <c>IChatClient</c>/Microsoft.Extensions.AI — o spike confirmou que
/// <c>think=false</c>, <c>temperature</c> e <c>num_ctx</c> só são expostos de forma direta e
/// garantida nessa camada nativa (<see cref="ChatRequest.Think"/>/<see cref="OllamaSharp.Models.RequestOptions"/>).
///
/// Depende de <see cref="IOllamaApiClient"/> (interface pública do OllamaSharp) em vez do
/// tipo concreto <see cref="OllamaApiClient"/>, para que a construção do <see cref="ChatRequest"/>
/// e o tratamento de erros sejam testáveis com um fake, sem precisar de um servidor Ollama real
/// (ver AddOllamaJobAnalysis para como o cliente concreto é registrado a partir de <see cref="OllamaOptions.Endpoint"/>).
///
/// Cada chamada é independente: um <see cref="ChatRequest"/> novo por análise, sem histórico
/// de conversa (não usa a classe <c>Chat</c>, que acumula mensagens entre turnos).
/// </summary>
public sealed class OllamaJobOpportunityAnalyzer(
    IOllamaApiClient client,
    IOptions<OllamaOptions> options,
    IJobAnalysisPromptBuilder promptBuilder,
    ILogger<OllamaJobOpportunityAnalyzer> logger) : IJobOpportunityAnalyzer
{
    private static readonly JsonSerializerOptions SerializerOptions = OllamaJsonSchemaSanitizer.SerializerOptions;

    /// <summary>
    /// JSON Schema gerado a partir do contrato de resposta — Structured Output real, não regex
    /// sobre markdown. Passa por <see cref="OllamaJsonSchemaSanitizer"/> para remover uniões de
    /// tipo que o motor de grammar do Ollama não aceita (ver comentário na própria classe).
    /// </summary>
    private static readonly System.Text.Json.Nodes.JsonNode ResponseSchema =
        OllamaJsonSchemaSanitizer.BuildSchema<JobOpportunityAnalysisResponse>();

    public async Task<JobOpportunityAnalysis> AnalyzeAsync(
        JobOpportunity opportunity,
        CandidateProfile candidateProfile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(opportunity);
        ArgumentNullException.ThrowIfNull(candidateProfile);

        var ollamaOptions = options.Value;
        for (var attempt = 1; attempt <= ollamaOptions.MaxAttempts; attempt++)
        {
            try
            {
                return await AnalyzeOnceAsync(opportunity, candidateProfile, ollamaOptions, attempt, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (JobOpportunityAnalysisException ex) when (attempt < ollamaOptions.MaxAttempts)
            {
                logger.LogWarning(
                    "[ANALYSIS] Model call failed; retrying. sourceId={SourceId} attempt={Attempt}/{MaxAttempts} delaySeconds={DelaySeconds} error={Error}",
                    opportunity.SourceId, attempt, ollamaOptions.MaxAttempts, ollamaOptions.RetryDelaySeconds, ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(ollamaOptions.RetryDelaySeconds), cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        throw new InvalidOperationException("The configured Ollama retry policy did not execute an attempt.");
    }

    private async Task<JobOpportunityAnalysis> AnalyzeOnceAsync(
        JobOpportunity opportunity,
        CandidateProfile candidateProfile,
        OllamaOptions ollamaOptions,
        int attempt,
        CancellationToken cancellationToken)
    {
        var prompt = promptBuilder.Build(opportunity, candidateProfile);

        var request = new ChatRequest
        {
            Model = ollamaOptions.Model,
            Stream = false,
            Think = ollamaOptions.Think,
            Messages =
            [
                new Message(ChatRole.System, prompt.SystemPrompt),
                new Message(ChatRole.User, prompt.UserPrompt),
            ],
            Options = new OllamaSharp.Models.RequestOptions
            {
                Temperature = ollamaOptions.Temperature,
                NumCtx = ollamaOptions.ContextSize,
            },
            Format = ResponseSchema,
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(ollamaOptions.TimeoutSeconds));

        var content = new StringBuilder();
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await foreach (var chunk in client.ChatAsync(request, timeoutCts.Token).ConfigureAwait(false))
            {
                if (chunk?.Message.Content is { Length: > 0 } text)
                {
                    content.Append(text);
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new JobOpportunityAnalysisException(
                $"A análise via Ollama excedeu o timeout configurado ({ollamaOptions.TimeoutSeconds}s).");
        }
        catch (OllamaException ex)
        {
            throw new JobOpportunityAnalysisException(
                $"O Ollama retornou um erro ao analisar com o modelo '{ollamaOptions.Model}': {ex.Message}", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new JobOpportunityAnalysisException(
                $"Não foi possível conectar ao Ollama em '{ollamaOptions.Endpoint}'.", ex);
        }

        stopwatch.Stop();

        JobOpportunityAnalysisResponse? response;
        try
        {
            response = JsonSerializer.Deserialize<JobOpportunityAnalysisResponse>(content.ToString(), SerializerOptions);
        }
        catch (JsonException ex)
        {
            throw new JobOpportunityAnalysisException(
                "A resposta do modelo não corresponde ao schema esperado (Structured Output inválido).", ex);
        }

        if (response is null)
        {
            throw new JobOpportunityAnalysisException("A resposta do modelo foi vazia.");
        }

        var analysis = JobOpportunityAnalysisMapper.Map(response);

        logger.LogInformation(
            "[ANALYSIS] Completed. elapsedMs={ElapsedMs} model={Model} attempt={Attempt} think={Think} isJobOpportunity={IsJobOpportunity} sourceId={SourceId}",
            stopwatch.ElapsedMilliseconds, ollamaOptions.Model, attempt, ollamaOptions.Think, analysis.IsJobOpportunity, opportunity.SourceId);

        return analysis;
    }
}
