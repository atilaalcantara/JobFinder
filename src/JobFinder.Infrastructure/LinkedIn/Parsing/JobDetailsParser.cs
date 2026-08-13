using JobFinder.Domain;
using JobFinder.Infrastructure.LinkedIn.Models;
using Microsoft.Extensions.Logging;

namespace JobFinder.Infrastructure.LinkedIn.Parsing;

/// <summary>
/// Transforma o payload bruto da tool `get_job_details` em um <see cref="JobOpportunity"/> único.
///
/// Baseado no padrão real confirmado no spike (docs/linkedin-mcp/job-details-example.json):
/// as 3 primeiras linhas do texto scraped são, nesta ordem, Empresa / Título / Localização
/// (+ metadados separados por " · "). O restante do texto é a descrição completa.
/// </summary>
public sealed class JobDetailsParser(ILogger<JobDetailsParser> logger)
{
    private const string ExpectedSectionKey = "job_posting";

    public JobOpportunity? Parse(string jobId, LinkedInScrapedPayload payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobId);
        ArgumentNullException.ThrowIfNull(payload);

        var sectionText = payload.Sections?.GetValueOrDefault(ExpectedSectionKey)
            ?? payload.Sections?.Values.FirstOrDefault();

        if (string.IsNullOrWhiteSpace(sectionText))
        {
            logger.LogWarning("[LINKEDIN] Job details payload has no recognized text section. jobId={JobId}", jobId);
            return null;
        }

        var lines = sectionText
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();

        if (lines.Count < 2)
        {
            logger.LogWarning("[LINKEDIN] Job details text has too few lines to extract the header. jobId={JobId}", jobId);
            return null;
        }

        var company = lines[0];
        var title = lines[1];

        string? location = null;
        string? publishedAgoRaw = null;

        if (lines.Count > 2)
        {
            var headerLine = lines[2];
            var segments = headerLine
                .Split('·', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

            location = segments.Length > 0 ? segments[0] : null;
            publishedAgoRaw = LinkedInTextHelper.TryExtractRelativeTimestampRaw(headerLine);
        }

        // O restante do texto (após empresa/título/localização) é preservado como descrição
        // completa — inclui seções como "Responsabilidades", "Requisitos" e benefícios quando
        // o anunciante as usa, mas SEM separação estruturada entre elas (limitação confirmada
        // no spike: a tool não expõe requirements/qualifications/responsibilities como campos distintos).
        var description = lines.Count > 3
            ? string.Join('\n', lines.Skip(3))
            : null;

        var jobUrl = Uri.TryCreate(payload.Url, UriKind.Absolute, out var parsedUrl) ? parsedUrl : null;

        logger.LogInformation("[LINKEDIN] Job details parsed. jobId={JobId}", jobId);

        return new JobOpportunity
        {
            Source = JobSource.LinkedInJob,
            SourceId = jobId,
            Title = title,
            Company = company,
            Location = location,
            Description = description,
            JobUrl = jobUrl,
            PublishedAgoRaw = publishedAgoRaw,
            PublishedAt = LinkedInTextHelper.TryApproximatePublishedAt(publishedAgoRaw, DateTimeOffset.UtcNow),
        };
    }
}
