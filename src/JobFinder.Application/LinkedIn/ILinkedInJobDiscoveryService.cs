using JobFinder.Domain;

namespace JobFinder.Application.LinkedIn;

/// <summary>
/// Use case de descoberta de oportunidades de vaga via LinkedIn MCP.
///
/// Esta é a única abstração que o restante da aplicação (ex: JobFinder.Worker) deve
/// conhecer. A implementação concreta (em JobFinder.Infrastructure/LinkedIn) é responsável
/// por chamar o MCP, isolar o payload bruto e devolver somente <see cref="JobOpportunity"/>.
///
/// Suporta somente operações de LEITURA. Tools sociais/escrita (send_message,
/// connect_with_person) não são expostas por esta abstração.
/// </summary>
public interface ILinkedInJobDiscoveryService
{
    /// <summary>Busca publicações (posts) que podem conter oportunidades de vaga (tool `search_posts`).</summary>
    Task<IReadOnlyCollection<JobOpportunity>> SearchPostsAsync(
        SearchPostsQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Busca vagas formais do LinkedIn Jobs (tool `search_jobs`).</summary>
    Task<IReadOnlyCollection<JobOpportunity>> SearchJobsAsync(
        SearchJobsQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Obtém detalhes completos de uma vaga específica (tool `get_job_details`).</summary>
    Task<JobOpportunity?> GetJobDetailsAsync(
        string jobId,
        CancellationToken cancellationToken = default);
}
