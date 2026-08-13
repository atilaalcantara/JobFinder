using JobFinder.Domain;

namespace JobFinder.Application.WebEnrichment;

/// <summary>
/// Busca e extrai conteúdo textual factual de uma URL externa, de forma determinística
/// (HTTP + parsing HTML) — sem IA e sem scoring. A implementação concreta (HttpClient,
/// proteção SSRF, parsing HTML) vive em JobFinder.Infrastructure/WebEnrichment.
/// </summary>
public interface IWebEnrichmentService
{
    /// <exception cref="OperationCanceledException">Cancelamento externo genuíno (nunca convertido em falha estruturada).</exception>
    Task<WebEnrichmentResult> EnrichAsync(Uri url, CancellationToken cancellationToken = default);
}
