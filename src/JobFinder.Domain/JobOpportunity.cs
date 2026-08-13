namespace JobFinder.Domain;

/// <summary>
/// Modelo normalizado interno de uma oportunidade de vaga, já livre de qualquer
/// detalhe do payload bruto do LinkedIn MCP (ver JobFinder.Infrastructure/LinkedIn).
///
/// Os campos abaixo refletem exatamente o que foi confirmado disponível no spike
/// de contrato (docs/linkedin-mcp/contract-analysis.md). Nenhum campo é inferido:
/// quando a fonte não fornece o dado, o campo permanece null / coleção vazia.
/// </summary>
public sealed record JobOpportunity
{
    /// <summary>De qual tool/fluxo do LinkedIn MCP esta oportunidade foi originada.</summary>
    public required JobSource Source { get; init; }

    /// <summary>
    /// Identificador estável da vaga (job id do LinkedIn), quando existir.
    /// Null para oportunidades vindas de um post sem vaga formal vinculada
    /// (o LinkedIn MCP não expõe um ID de post).
    /// </summary>
    public string? SourceId { get; init; }

    public string? Title { get; init; }

    public string? Company { get; init; }

    public string? Location { get; init; }

    /// <summary>
    /// Descrição completa da vaga (disponível via get_job_details) ou resumo/trecho
    /// derivado do card de vaga embutido em um post (search_jobs/search_posts).
    /// </summary>
    public string? Description { get; init; }

    /// <summary>Texto original do post, quando <see cref="Source"/> é <see cref="JobSource.LinkedInPost"/>.</summary>
    public string? PostText { get; init; }

    /// <summary>
    /// Permalink do post. SEMPRE null hoje: o LinkedIn MCP não expõe ID nem
    /// URL de permalink de post (confirmado no spike). Mantido para o dia em
    /// que uma versão futura do MCP passar a fornecer esse dado.
    /// </summary>
    public Uri? PostUrl { get; init; }

    /// <summary>URL da vaga no próprio LinkedIn (ex: https://www.linkedin.com/jobs/view/{id}/).</summary>
    public Uri? JobUrl { get; init; }

    /// <summary>
    /// Link de candidatura, quando presente como URL crua (geralmente encurtada,
    /// ex: lnkd.in/...) no texto de um post. NUNCA é a apply URL nativa do
    /// LinkedIn (essa não é exposta pelo MCP). Ainda não resolvida (sem seguir redirect).
    /// </summary>
    public Uri? ApplyUrl { get; init; }

    public string? AuthorName { get; init; }

    public string? AuthorHeadline { get; init; }

    public Uri? AuthorProfileUrl { get; init; }

    /// <summary>
    /// Timestamp de publicação aproximado, somente quando foi possível converter
    /// com segurança o texto relativo da fonte (ex: "9 h", "há 2 dias"). Null quando
    /// a conversão não é segura/possível — nesse caso confie em <see cref="PublishedAgoRaw"/>.
    /// </summary>
    public DateTimeOffset? PublishedAt { get; init; }

    /// <summary>Texto relativo original de publicação, como retornado pela fonte (ex: "9 h", "1 sem").</summary>
    public string? PublishedAgoRaw { get; init; }

    /// <summary>URLs externas (fora do domínio linkedin.com) encontradas no texto do post.</summary>
    public IReadOnlyCollection<Uri> ExternalUrls { get; init; } = [];

    /// <summary>E-mails de contato encontrados explicitamente no texto do post.</summary>
    public IReadOnlyCollection<string> ContactEmails { get; init; } = [];
}
