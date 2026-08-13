using JobFinder.Domain;
using JobFinder.Infrastructure.LinkedIn.Mapping;
using JobFinder.Infrastructure.LinkedIn.Models;
using Microsoft.Extensions.Logging;

namespace JobFinder.Infrastructure.LinkedIn.Parsing;

/// <summary>
/// Transforma o payload bruto da tool `search_jobs` em <see cref="JobOpportunity"/>.
///
/// ACHADO DO SPIKE: o campo top-level `job_ids` pode vir vazio mesmo quando há vagas
/// reais no resultado. Por isso este parser NUNCA depende de `job_ids` — extrai
/// sempre a partir de `references[].kind == "job"`, usando o padrão de URL
/// `/jobs/view/{id}/` como fonte da verdade para o job id.
/// </summary>
public sealed class SearchJobsParser(ILogger<SearchJobsParser> logger)
{
    public IReadOnlyCollection<JobOpportunity> Parse(LinkedInScrapedPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var references = payload.References?.Values.SelectMany(list => list).ToList() ?? [];

        if (references.Count == 0)
        {
            logger.LogInformation("[LINKEDIN] Jobs payload has no references; no jobs extracted.");
            return [];
        }

        List<JobOpportunity> opportunities = [];
        HashSet<string> seenJobIds = new(StringComparer.Ordinal);

        foreach (var reference in references)
        {
            if (!string.Equals(reference.Kind, LinkedInReferenceKinds.Job, StringComparison.Ordinal))
            {
                continue;
            }

            var jobId = LinkedInTextHelper.TryExtractJobId(reference.Url);
            if (jobId is null)
            {
                logger.LogWarning(
                    "[LINKEDIN] Job reference skipped because job ID could not be extracted. url={Url}",
                    reference.Url);
                continue;
            }

            if (!seenJobIds.Add(jobId))
            {
                // Referência duplicada para o mesmo job id (ex: self-link repetido) — ignorada.
                continue;
            }

            opportunities.Add(new JobOpportunity
            {
                Source = JobSource.LinkedInJob,
                SourceId = jobId,
                JobUrl = LinkedInReferenceMatcher.ToAbsoluteLinkedInUrl(reference.Url),
                Title = LooksLikeUsableTitle(reference.Text) ? reference.Text : null,
            });
        }

        logger.LogDebug("[LINKEDIN] Jobs parsed. jobs={Count}", opportunities.Count);

        return opportunities;
    }

    /// <summary>
    /// O texto de uma referência de vaga às vezes é o título real (ex: "Desenvolvedor
    /// Backend .NET PL") e às vezes é um rótulo genérico de UI (ex: "Ver vaga") ou uma
    /// concatenação de campos (ex: "Backend Developer Empresa Local Ver vaga"). Só
    /// tratamos como título quando não corresponde a esses padrões conhecidos —
    /// caso contrário, preferimos `null` a um dado provavelmente errado.
    /// </summary>
    private static bool LooksLikeUsableTitle(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        return !text.Equals("Ver vaga", StringComparison.OrdinalIgnoreCase)
            && !text.EndsWith("Ver vaga", StringComparison.OrdinalIgnoreCase);
    }
}
