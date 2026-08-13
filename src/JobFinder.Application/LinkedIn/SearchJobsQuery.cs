namespace JobFinder.Application.LinkedIn;

/// <summary>
/// Parâmetros de busca para o use case de busca de vagas (tool `search_jobs` do LinkedIn MCP).
/// Os nomes e valores aceitos espelham exatamente o input schema real da tool
/// (ver docs/linkedin-mcp/tools.json).
/// </summary>
/// <param name="Keywords">Palavras-chave de busca. Obrigatório.</param>
/// <param name="Location">Filtro opcional de localização (ex: "Brasil", "Remote").</param>
/// <param name="MaxPages">Máximo de páginas de resultado (1-10, default 3 na tool).</param>
/// <param name="DatePosted">Filtro por data de publicação: past_hour, past_24_hours, past_week, past_month.</param>
/// <param name="JobType">Tipo de vaga, separado por vírgula (full_time, part_time, contract, temporary, volunteer, internship, other).</param>
/// <param name="ExperienceLevel">Nível de experiência, separado por vírgula (internship, entry, associate, mid_senior, director, executive).</param>
/// <param name="WorkType">Modalidade de trabalho, separado por vírgula (on_site, remote, hybrid).</param>
/// <param name="EasyApply">Filtra somente vagas com Easy Apply.</param>
/// <param name="SortBy">Ordenação dos resultados (date, relevance).</param>
public sealed record SearchJobsQuery(
    string Keywords,
    string? Location = null,
    int? MaxPages = null,
    string? DatePosted = null,
    string? JobType = null,
    string? ExperienceLevel = null,
    string? WorkType = null,
    bool? EasyApply = null,
    string? SortBy = null);
