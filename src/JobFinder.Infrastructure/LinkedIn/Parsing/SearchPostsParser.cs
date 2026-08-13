using JobFinder.Domain;
using JobFinder.Infrastructure.LinkedIn.Mapping;
using JobFinder.Infrastructure.LinkedIn.Models;
using Microsoft.Extensions.Logging;

namespace JobFinder.Infrastructure.LinkedIn.Parsing;

/// <summary>
/// Transforma o payload bruto da tool `search_posts` em uma coleção de <see cref="JobOpportunity"/>,
/// uma por publicação (post) encontrada.
///
/// LIMITAÇÕES CONHECIDAS (confirmadas no spike, ver docs/linkedin-mcp/contract-analysis.md):
/// - O texto é um único bloco scraped; posts são delimitados apenas pelo marcador textual
///   "Publicação no feed" (locale pt-BR da sessão autenticada — outro idioma exigiria outro marcador).
/// - Não existe ID nem permalink de post: <see cref="JobOpportunity.PostUrl"/> é sempre null.
/// - A correlação entre um post e uma referência estruturada (autor/empresa/vaga) é best-effort,
///   por correspondência textual e ordem de aparição — não é garantida pelo contrato do MCP.
/// - Título/empresa/localização de uma vaga embutida no card de um post NÃO são extraídos do
///   texto livre (risco alto de dado incorreto); apenas o link da vaga (quando reconhecível)
///   e a empresa (quando confirmada via referência estruturada) são preenchidos.
/// </summary>
public sealed class SearchPostsParser(ILogger<SearchPostsParser> logger)
{
    private const string PostMarker = "Publicação no feed";
    private const string FooterMarker = "Carregar mais";
    private const int TimestampSearchWindow = 8;
    private const int MaxTimestampLineLength = 20;

    public IReadOnlyCollection<JobOpportunity> Parse(LinkedInScrapedPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var sectionText = payload.Sections?.Values.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(sectionText))
        {
            logger.LogInformation("[LINKEDIN] Posts payload has no text section; no posts extracted.");
            return [];
        }

        // O rodapé de paginação/UI ("Carregar mais" + links institucionais) não faz parte de
        // nenhum post; corta fora antes de segmentar para evitar ruído no último bloco.
        var footerIndex = sectionText.IndexOf(FooterMarker, StringComparison.Ordinal);
        var contentText = footerIndex >= 0 ? sectionText[..footerIndex] : sectionText;

        var blocks = contentText
            .Split(PostMarker, StringSplitOptions.None)
            .Select(block => block.Trim())
            .Where(block => block.Length > 0)
            .ToList();

        if (blocks.Count == 0)
        {
            logger.LogInformation("[LINKEDIN] No post markers found in scraped text.");
            return [];
        }

        var remainingReferences = payload.References?.Values.SelectMany(list => list).ToList() ?? [];

        List<JobOpportunity> opportunities = [];

        foreach (var block in blocks)
        {
            var opportunity = TryParseBlock(block, remainingReferences);
            if (opportunity is not null)
            {
                opportunities.Add(opportunity);
            }
            else
            {
                logger.LogWarning("[LINKEDIN] Post block skipped because the author could not be identified.");
            }
        }

        logger.LogDebug("[LINKEDIN] Posts parsed. posts={Count} blocks={BlockCount}", opportunities.Count, blocks.Count);

        return opportunities;
    }

    private JobOpportunity? TryParseBlock(string block, List<LinkedInReference> remainingReferences)
    {
        var lines = block
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();

        if (lines.Count == 0)
        {
            return null;
        }

        var authorName = lines[0];

        var (publishedAgoRaw, timestampLineIndex) = FindPublishedAgoRaw(lines);
        var headline = FindAuthorHeadline(lines, timestampLineIndex);

        var authorProfileUrl = ConsumeExactPersonMatch(remainingReferences, authorName);
        var companyReference = LinkedInReferenceMatcher.ConsumeFirstMatch(
            remainingReferences, block, LinkedInReferenceKinds.Company);
        var jobReference = LinkedInReferenceMatcher.ConsumeFirstMatch(
            remainingReferences, block, LinkedInReferenceKinds.Job);

        var jobId = jobReference is not null ? LinkedInTextHelper.TryExtractJobId(jobReference.Url) : null;

        return new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            SourceId = jobId,
            PostText = block,
            PostUrl = null, // Não disponível: o LinkedIn MCP não expõe permalink/ID de post (confirmado no spike).
            JobUrl = jobReference is not null ? LinkedInReferenceMatcher.ToAbsoluteLinkedInUrl(jobReference.Url) : null,
            Company = companyReference?.Text,
            AuthorName = authorName,
            AuthorHeadline = headline,
            AuthorProfileUrl = authorProfileUrl,
            PublishedAgoRaw = publishedAgoRaw,
            PublishedAt = LinkedInTextHelper.TryApproximatePublishedAt(publishedAgoRaw, DateTimeOffset.UtcNow),
            ExternalUrls = LinkedInTextHelper.ExtractExternalUrls(block),
            ContactEmails = LinkedInTextHelper.ExtractEmails(block),
        };
    }

    /// <summary>
    /// Procura, nas primeiras linhas após o nome do autor, a linha que representa o
    /// timestamp relativo do post (ex: "9 h", "1 d"). Restringe a busca a uma janela
    /// pequena de linhas curtas para não confundir com números/unidades que apareçam
    /// dentro do corpo do post (ex: "2+ years of experience").
    /// </summary>
    private static (string? Raw, int LineIndex) FindPublishedAgoRaw(IReadOnlyList<string> lines)
    {
        var searchLimit = Math.Min(lines.Count, TimestampSearchWindow);

        for (var i = 1; i < searchLimit; i++)
        {
            var line = lines[i];
            if (line.Length > MaxTimestampLineLength)
            {
                continue;
            }

            var raw = LinkedInTextHelper.TryExtractRelativeTimestampRaw(line);
            if (raw is not null)
            {
                return (raw, i);
            }
        }

        return (null, -1);
    }

    /// <summary>
    /// O headline/cargo do autor é a primeira linha "útil" (não ruído estrutural) entre
    /// o nome do autor e a linha do timestamp relativo. Quando não há linha assim
    /// (ex: páginas de empresa sem headline), retorna <see langword="null"/>.
    /// </summary>
    private static string? FindAuthorHeadline(IReadOnlyList<string> lines, int timestampLineIndex)
    {
        var end = timestampLineIndex >= 0 ? timestampLineIndex : Math.Min(lines.Count, TimestampSearchWindow);

        for (var i = 1; i < end; i++)
        {
            if (!LinkedInTextHelper.IsAuthorHeaderNoiseLine(lines[i]))
            {
                return lines[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Consome (remove) da lista de referências restantes a primeira referência de pessoa
    /// cujo texto seja EXATAMENTE igual ao nome do autor detectado. Usa igualdade exata
    /// (e não "contains") para evitar falsos positivos entre autores com nomes parecidos.
    /// </summary>
    private static Uri? ConsumeExactPersonMatch(List<LinkedInReference> remaining, string authorName)
    {
        for (var i = 0; i < remaining.Count; i++)
        {
            var candidate = remaining[i];
            if (string.Equals(candidate.Kind, LinkedInReferenceKinds.Person, StringComparison.Ordinal)
                && string.Equals(candidate.Text, authorName, StringComparison.Ordinal))
            {
                remaining.RemoveAt(i);
                return LinkedInReferenceMatcher.ToAbsoluteLinkedInUrl(candidate.Url);
            }
        }

        return null;
    }
}
