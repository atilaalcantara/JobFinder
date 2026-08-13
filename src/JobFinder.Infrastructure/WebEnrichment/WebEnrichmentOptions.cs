namespace JobFinder.Infrastructure.WebEnrichment;

/// <summary>
/// Configuração tipada (Options Pattern) do Web Enrichment. Mapeia a seção "WebEnrichment"
/// do appsettings.json. Nenhum valor é hardcoded na implementação.
/// </summary>
public sealed class WebEnrichmentOptions
{
    public const string SectionName = "WebEnrichment";

    /// <summary>Timeout total (conexão + leitura) por URL, incluindo todos os redirecionamentos seguidos.</summary>
    public int TimeoutSeconds { get; init; } = 15;

    /// <summary>Número máximo de redirecionamentos HTTP seguidos antes de desistir.</summary>
    public int MaxRedirects { get; init; } = 10;

    /// <summary>Tamanho máximo do corpo da resposta, em bytes, que será baixado.</summary>
    public long MaxContentBytes { get; init; } = 2_000_000;

    /// <summary>Tamanho máximo (em caracteres) do texto extraído, após normalização.</summary>
    public int MaxTextCharacters { get; init; } = 50_000;

    /// <summary>User-Agent enviado em cada requisição.</summary>
    public string UserAgent { get; init; } = "JobFinder/1.0";
}
