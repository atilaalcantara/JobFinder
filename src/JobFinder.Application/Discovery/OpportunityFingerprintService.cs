using System.Security.Cryptography;
using System.Text;
using JobFinder.Domain;

namespace JobFinder.Application.Discovery;

/// <summary>
/// Implementação padrão de <see cref="IOpportunityFingerprintService"/>.
///
/// REGRA DE IDENTIDADE (ver docs/linkedin-mcp/contract-analysis.md e Fase 2):
///
/// 1) Sempre que a oportunidade tiver um <see cref="JobOpportunity.SourceId"/> (LinkedIn Job ID)
///    — o que vale tanto para <see cref="JobSource.LinkedInJob"/> quanto para um
///    <see cref="JobSource.LinkedInPost"/> cujo texto referencia inequivocamente uma vaga formal
///    (o parser de posts só preenche SourceId quando encontra essa referência estruturada) —
///    a identidade é <c>linkedin-job:{jobId}</c>. Isso implementa a prioridade pedida:
///    "se um post referencia um Job ID e a mesma vaga aparece em search_jobs, é a MESMA
///    oportunidade". Não fazemos matching fuzzy por título+empresa em nenhum caso.
///
/// 2) Quando não há SourceId (post sem vaga formal vinculada), a identidade é um hash
///    SHA-256 determinístico sobre autor + texto do post + URLs externas normalizados,
///    prefixado com <c>linkedin-post:</c>. O timestamp relativo (ex: "9 h") NUNCA entra
///    no cálculo — ele muda a cada execução e quebraria a deduplicação.
///
/// LIMITAÇÃO DOCUMENTADA: dois posts diferentes sem Job ID que descrevem a mesma vaga
/// (ex: dois recrutadores divulgando a mesma posição) permanecem como oportunidades
/// distintas — não há identificador confiável para uni-los sem risco de falso positivo.
/// </summary>
public sealed class OpportunityFingerprintService : IOpportunityFingerprintService
{
    private const string LinkedInJobPrefix = "linkedin-job:";
    private const string LinkedInPostPrefix = "linkedin-post:";

    public string ComputeFingerprint(JobOpportunity opportunity)
    {
        ArgumentNullException.ThrowIfNull(opportunity);

        if (!string.IsNullOrWhiteSpace(opportunity.SourceId))
        {
            return $"{LinkedInJobPrefix}{opportunity.SourceId.Trim()}";
        }

        return $"{LinkedInPostPrefix}{ComputePostHash(opportunity)}";
    }

    private static string ComputePostHash(JobOpportunity opportunity)
    {
        var authorIdentifier = Normalize(
            opportunity.AuthorProfileUrl?.ToString() ?? opportunity.AuthorName ?? string.Empty);

        var postText = Normalize(opportunity.PostText ?? string.Empty);

        var externalUrls = opportunity.ExternalUrls
            .Select(uri => Normalize(uri.ToString()))
            .OrderBy(url => url, StringComparer.Ordinal);

        var canonical = string.Join(
            '\u001F', // separador de campo que não deve aparecer em texto normal
            authorIdentifier,
            postText,
            string.Join('\u001E', externalUrls));

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexStringLower(hashBytes);
    }

    /// <summary>Trim + colapso de espaços em branco + lowercase invariante — determinístico e estável.</summary>
    private static string Normalize(string value)
    {
        var collapsed = string.Join(' ', value.Split(
            (char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        return collapsed.ToLowerInvariant();
    }
}
