namespace JobFinder.Application.Discovery;

/// <summary>
/// Configuração tipada (Options Pattern) da regra de negócio do discovery pipeline.
/// Mapeia a seção "Discovery" do appsettings.json.
/// </summary>
public sealed class DiscoveryOptions
{
    public const string SectionName = "Discovery";

    /// <summary>
    /// Idade máxima (em dias) para uma oportunidade ser considerada relevante.
    /// Nunca hardcoded na lógica — sempre lido daqui.
    /// </summary>
    public int MaximumAgeDays { get; init; } = 14;

    /// <summary>Maximum LinkedIn result-page/scroll depth per query (1-10).</summary>
    public int MaxPagesPerQuery { get; init; } = 1;

    /// <summary>Optional LinkedIn Jobs filter, for example "mid_senior".</summary>
    public string? JobExperienceLevel { get; init; }

    /// <summary>Optional LinkedIn Jobs filter, for example "remote".</summary>
    public string? JobWorkType { get; init; }

    /// <summary>Optional LinkedIn Jobs filter, for example "full_time,contract".</summary>
    public string? JobType { get; init; }

    /// <summary>Optional LinkedIn Jobs ordering, for example "date".</summary>
    public string? JobSortBy { get; init; }

    /// <summary>Consultas de palavras-chave para `search_posts`.</summary>
    public IReadOnlyList<string> PostQueries { get; init; } = [];

    /// <summary>Consultas de palavras-chave para `search_jobs`.</summary>
    public IReadOnlyList<string> JobQueries { get; init; } = [];
}
