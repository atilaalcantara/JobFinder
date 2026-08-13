namespace JobFinder.Domain;

/// <summary>
/// Resultado factual de tentar buscar e extrair conteúdo textual de uma URL externa (ex: um
/// link encurtado/ATS encontrado em um post do LinkedIn). Produzido inteiramente por
/// requisições HTTP determinísticas — sem IA e sem scoring (ver
/// JobFinder.Application/WebEnrichment/IWebEnrichmentService).
/// </summary>
public sealed record WebEnrichmentResult
{
    /// <summary>URL originalmente solicitada.</summary>
    public required Uri OriginalUrl { get; init; }

    /// <summary>
    /// URL final após seguir redirecionamentos HTTP (igual a <see cref="OriginalUrl"/> quando
    /// <see cref="WasRedirected"/> é <see langword="false"/>).
    /// </summary>
    public required Uri FinalUrl { get; init; }

    /// <summary>Se algum redirecionamento HTTP (3xx) foi seguido até chegar em <see cref="FinalUrl"/>.</summary>
    public required bool WasRedirected { get; init; }

    /// <summary>
    /// Se foi possível obter e extrair conteúdo utilizável. <see langword="false"/> para
    /// falhas estruturadas (bloqueio SSRF, timeout, status HTTP de erro, conteúdo grande
    /// demais, loop de redirecionamento) — ver <see cref="FailureReason"/>.
    /// </summary>
    public required bool FetchSucceeded { get; init; }

    /// <summary>Explicação factual curta de por que <see cref="FetchSucceeded"/> é falso. Null em caso de sucesso.</summary>
    public string? FailureReason { get; init; }

    /// <summary>Código de status HTTP da resposta final, quando uma resposta foi de fato recebida.</summary>
    public int? HttpStatusCode { get; init; }

    /// <summary>Media type declarado pelo servidor (ex: "text/html"), sem parâmetros (charset etc.).</summary>
    public string? ContentType { get; init; }

    /// <summary>Se <see cref="ContentType"/> é HTML e o conteúdo foi de fato parseado como tal.</summary>
    public bool IsHtml { get; init; }

    /// <summary>Conteúdo de <c>&lt;title&gt;</c>, normalizado. Null quando ausente ou não aplicável.</summary>
    public string? Title { get; init; }

    /// <summary>Texto extraído (HTML sem script/style/tags, ou corpo de text/plain), truncado deterministicamente.</summary>
    public string? TextContent { get; init; }
}
