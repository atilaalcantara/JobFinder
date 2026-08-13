using JobFinder.Application.LinkedIn;

namespace JobFinder.Infrastructure.LinkedIn.Client;

/// <summary>
/// Abstração de baixo nível para chamar tools de LEITURA do LinkedIn MCP.
///
/// Propositalmente NÃO expõe nenhum tipo do SDK oficial (ModelContextProtocol) — apenas
/// <see cref="LinkedInMcpToolResult"/>, que carrega o texto bruto retornado pela tool.
/// A interpretação desse texto é responsabilidade exclusiva dos parsers em
/// JobFinder.Infrastructure/LinkedIn/Parsing.
///
/// Suporta somente `search_posts`, `search_jobs` e `get_job_details`. Tools sociais/escrita
/// (`send_message`, `connect_with_person`) NÃO são e não devem ser implementadas aqui.
/// </summary>
public interface ILinkedInMcpClient
{
    Task<LinkedInMcpToolResult> SearchPostsAsync(SearchPostsQuery query, CancellationToken cancellationToken = default);

    Task<LinkedInMcpToolResult> SearchJobsAsync(SearchJobsQuery query, CancellationToken cancellationToken = default);

    Task<LinkedInMcpToolResult> GetJobDetailsAsync(string jobId, CancellationToken cancellationToken = default);

    Task<LinkedInMcpToolResult> GetPersonProfileAsync(string linkedinUsername, string? sections, CancellationToken cancellationToken = default);
}
