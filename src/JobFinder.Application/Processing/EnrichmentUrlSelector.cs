using JobFinder.Domain;

namespace JobFinder.Application.Processing;

public interface IEnrichmentUrlSelector { Uri? Select(JobOpportunity opportunity); }

public sealed class EnrichmentUrlSelector : IEnrichmentUrlSelector
{
    public Uri? Select(JobOpportunity opportunity)
    {
        ArgumentNullException.ThrowIfNull(opportunity);
        if (opportunity.Source == JobSource.LinkedInJob && !string.IsNullOrWhiteSpace(opportunity.Description)) return null;
        return IsExternal(opportunity.ApplyUrl) ? opportunity.ApplyUrl : opportunity.ExternalUrls.FirstOrDefault(IsExternal);
    }

    private static bool IsExternal(Uri? uri) => uri is not null && !uri.Host.EndsWith("linkedin.com", StringComparison.OrdinalIgnoreCase);
}
