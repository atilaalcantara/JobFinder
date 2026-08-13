using JobFinder.Application.LinkedIn;
using JobFinder.Domain;

namespace JobFinder.UnitTests.TestUtilities;

/// <summary>
/// Duplo de teste de <see cref="ILinkedInJobDiscoveryService"/>: devolve listas fixas
/// (configuráveis) de <see cref="JobOpportunity"/> para toda chamada de
/// <see cref="SearchPostsAsync"/>/<see cref="SearchJobsAsync"/>, opcionalmente lançando uma
/// exceção para simular falha de query, sem depender do LinkedIn MCP real.
/// </summary>
internal sealed class FakeLinkedInJobDiscoveryService : ILinkedInJobDiscoveryService
{
    public IReadOnlyCollection<JobOpportunity> PostsToReturn { get; set; } = [];

    public IReadOnlyCollection<JobOpportunity> JobsToReturn { get; set; } = [];

    public bool ThrowOnSearchPosts { get; set; }

    public bool ThrowOnSearchJobs { get; set; }

    public List<SearchPostsQuery> SearchPostsCalls { get; } = [];

    public List<SearchJobsQuery> SearchJobsCalls { get; } = [];

    public Task<IReadOnlyCollection<JobOpportunity>> SearchPostsAsync(
        SearchPostsQuery query, CancellationToken cancellationToken = default)
    {
        SearchPostsCalls.Add(query);

        if (ThrowOnSearchPosts)
        {
            throw new InvalidOperationException("Falha simulada em search_posts.");
        }

        return Task.FromResult(PostsToReturn);
    }

    public Task<IReadOnlyCollection<JobOpportunity>> SearchJobsAsync(
        SearchJobsQuery query, CancellationToken cancellationToken = default)
    {
        SearchJobsCalls.Add(query);

        if (ThrowOnSearchJobs)
        {
            throw new InvalidOperationException("Falha simulada em search_jobs.");
        }

        return Task.FromResult(JobsToReturn);
    }

    public Task<JobOpportunity?> GetJobDetailsAsync(string jobId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Não usado nos testes de discovery pipeline desta fase.");
}
