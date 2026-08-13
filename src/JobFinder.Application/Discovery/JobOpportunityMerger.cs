using JobFinder.Domain;

namespace JobFinder.Application.Discovery;

/// <summary>
/// Combina uma <see cref="JobOpportunity"/> já persistida com uma nova ocorrência da mesma
/// oportunidade (mesmo fingerprint), preferindo o dado mais recente quando presente, mas
/// SEM NUNCA substituir um valor existente por <see langword="null"/> ou por uma coleção vazia
/// — reaparecer com menos informação não deve degradar o que já sabíamos.
/// </summary>
public static class JobOpportunityMerger
{
    public static JobOpportunity Merge(JobOpportunity existing, JobOpportunity incoming)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(incoming);

        return existing with
        {
            // Source/SourceId da ocorrência mais nova prevalecem quando presentes: uma vaga pode
            // ter sido vista antes só como post e agora reaparecer com Job ID confirmado.
            Source = incoming.Source,
            SourceId = incoming.SourceId ?? existing.SourceId,
            Title = incoming.Title ?? existing.Title,
            Company = incoming.Company ?? existing.Company,
            Location = incoming.Location ?? existing.Location,
            Description = incoming.Description ?? existing.Description,
            PostText = incoming.PostText ?? existing.PostText,
            PostUrl = incoming.PostUrl ?? existing.PostUrl,
            JobUrl = incoming.JobUrl ?? existing.JobUrl,
            ApplyUrl = incoming.ApplyUrl ?? existing.ApplyUrl,
            AuthorName = incoming.AuthorName ?? existing.AuthorName,
            AuthorHeadline = incoming.AuthorHeadline ?? existing.AuthorHeadline,
            AuthorProfileUrl = incoming.AuthorProfileUrl ?? existing.AuthorProfileUrl,
            PublishedAt = incoming.PublishedAt ?? existing.PublishedAt,
            PublishedAgoRaw = incoming.PublishedAgoRaw ?? existing.PublishedAgoRaw,
            ExternalUrls = incoming.ExternalUrls.Count > 0 ? incoming.ExternalUrls : existing.ExternalUrls,
            ContactEmails = incoming.ContactEmails.Count > 0 ? incoming.ContactEmails : existing.ContactEmails,
        };
    }
}
