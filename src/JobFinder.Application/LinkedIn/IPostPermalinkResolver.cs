using JobFinder.Domain;

namespace JobFinder.Application.LinkedIn;

/// <summary>
/// Resolves a direct LinkedIn post URL only when the MCP can correlate it uniquely with
/// a discovered post. Returning <see langword="null"/> means no safe permalink is available.
/// </summary>
public interface IPostPermalinkResolver
{
    Task<Uri?> TryResolveAsync(JobOpportunity opportunity, CancellationToken cancellationToken = default);
}
