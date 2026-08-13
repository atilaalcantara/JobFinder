using System.Text.Json.Serialization;

namespace JobFinder.Infrastructure.LinkedIn.Models;

/// <summary>
/// Espelha exatamente a forma bruta (não tipada pelo MCP) devolvida pelas tools
/// `search_posts`, `search_jobs` e `get_job_details` do LinkedIn MCP.
///
/// Esta forma foi descoberta empiricamente (spike de contrato, ver
/// docs/linkedin-mcp/contract-analysis.md) e NÃO deve vazar para fora de
/// JobFinder.Infrastructure/LinkedIn. Qualquer consumidor externo deve receber
/// somente <see cref="JobFinder.Domain.JobOpportunity"/>.
///
/// A desserialização é feita por <see cref="LinkedInScrapedPayloadJsonConverter"/>,
/// que ignora tolerantemente qualquer entrada de "sections"/"references" cujo valor
/// não seja do tipo esperado (string / array) — isso cobre tanto anotações de
/// documentação presentes nos fixtures de teste (ex: "_field_notes") quanto uma
/// eventual mudança inesperada do formato real do MCP comunitário.
/// </summary>
[JsonConverter(typeof(LinkedInScrapedPayloadJsonConverter))]
public sealed class LinkedInScrapedPayload
{
    public string? Url { get; set; }

    /// <summary>
    /// Texto scraped bruto por seção (ex: "search_results", "job_posting").
    /// Cada valor é uma string única contendo todo o conteúdo concatenado —
    /// não é uma lista estruturada de itens.
    /// </summary>
    public Dictionary<string, string>? Sections { get; set; }

    /// <summary>
    /// Lista de job ids retornada por search_jobs/get_saved_jobs.
    /// ACHADO DO SPIKE: pode vir vazia ([]) ou null mesmo quando existem vagas
    /// reais no texto/references. NUNCA confiar apenas neste campo — sempre
    /// combinar com a extração via <see cref="References"/>.
    /// </summary>
    public List<string>? JobIds { get; set; }

    /// <summary>
    /// Referências estruturadas (links internos do LinkedIn) encontradas na página,
    /// indexadas pelo mesmo nome de seção usado em <see cref="Sections"/>.
    /// </summary>
    public Dictionary<string, List<LinkedInReference>>? References { get; set; }
}
