namespace JobFinder.Application.LinkedIn;

/// <summary>
/// Parâmetros de busca para o use case de busca de posts (tool `search_posts` do LinkedIn MCP).
/// Os nomes e valores aceitos espelham exatamente o input schema real da tool
/// (ver docs/linkedin-mcp/tools.json).
/// </summary>
/// <param name="Keywords">Palavras-chave de busca. Obrigatório.</param>
/// <param name="DatePosted">
/// Filtro opcional de recência. Valores aceitos pela tool: "past-24h", "past-week", "past-month"
/// (também aceita os spellings usados por search_jobs).
/// </param>
/// <param name="MaxPages">Profundidade de scroll (1-10, default 3 na tool). Use valores baixos para buscas de baixo volume.</param>
public sealed record SearchPostsQuery(
    string Keywords,
    string? DatePosted = null,
    int? MaxPages = null);
