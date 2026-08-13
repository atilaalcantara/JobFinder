namespace JobFinder.Application.Discovery;

/// <summary>
/// Resumo de uma execução do discovery pipeline, adequado para logging/observabilidade.
/// </summary>
/// <param name="PostsFound">Total de posts brutos retornados por `search_posts` (antes de qualquer filtro).</param>
/// <param name="JobsFound">Total de vagas brutas retornadas por `search_jobs` (antes de qualquer filtro).</param>
/// <param name="RejectedByAge">Itens descartados por estarem além da idade máxima configurada.</param>
/// <param name="NewOpportunities">Itens novos, inseridos nesta execução.</param>
/// <param name="ExistingOpportunities">Itens já conhecidos, cujo LastSeenAt (e dados) foram atualizados.</param>
/// <param name="FailedItems">Itens que falharam ao processar individualmente (não derrubam a execução).</param>
/// <param name="FailedQueries">Consultas (posts ou jobs) que falharam ao executar contra o MCP.</param>
public sealed record DiscoveryRunResult(
    int PostsFound,
    int JobsFound,
    int RejectedByAge,
    int NewOpportunities,
    int ExistingOpportunities,
    int FailedItems,
    IReadOnlyCollection<string> FailedQueries);
