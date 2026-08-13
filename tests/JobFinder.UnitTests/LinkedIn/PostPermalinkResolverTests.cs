using JobFinder.Application.LinkedIn;
using JobFinder.Domain;
using JobFinder.Infrastructure.LinkedIn;
using JobFinder.Infrastructure.LinkedIn.Client;
using Microsoft.Extensions.Logging.Abstractions;

namespace JobFinder.UnitTests.LinkedIn;

public sealed class PostPermalinkResolverTests
{
    [Fact]
    public async Task TryResolveAsync_ExactlyOneMatchingFeedPost_ReturnsAbsolutePermalink()
    {
        var client = new FakeMcpClient("""
        { "references": { "main_profile": [
          { "kind": "feed_post", "url": "/feed/update/urn:li:activity:123/", "text": "Vacante nueva We're hiring Backend developer" },
          { "kind": "feed_post", "url": "/feed/update/urn:li:activity:456/", "text": "We are hiring Frontend developer" }
        ] } }
        """);
        var resolver = new PostPermalinkResolver(client, NullLogger<PostPermalinkResolver>.Instance);

        var result = await resolver.TryResolveAsync(Post("Vacante nueva 🚀 We're hiring: Backend developer | Remote LATAM"));

        Assert.Equal(new Uri("https://www.linkedin.com/feed/update/urn:li:activity:123/"), result);
        Assert.Equal("maria", client.Username);
        Assert.Equal("posts", client.Sections);
    }

    [Fact]
    public async Task TryResolveAsync_AmbiguousOrMissingMatch_ReturnsNull()
    {
        var client = new FakeMcpClient("""
        { "references": { "main_profile": [
          { "kind": "feed_post", "url": "/feed/update/urn:li:activity:123/", "text": "Vacante nueva We're hiring Backend developer" },
          { "kind": "feed_post", "url": "/feed/update/urn:li:activity:456/", "text": "Vacante nueva We're hiring Backend developer" }
        ] } }
        """);
        var resolver = new PostPermalinkResolver(client, NullLogger<PostPermalinkResolver>.Instance);

        var result = await resolver.TryResolveAsync(Post("Vacante nueva 🚀 We're hiring: Backend developer | Remote LATAM"));

        Assert.Null(result);
    }

    private static JobOpportunity Post(string text) => new()
    {
        Source = JobSource.LinkedInPost,
        AuthorProfileUrl = new Uri("https://www.linkedin.com/in/maria/"),
        PostText = text,
    };

    private sealed class FakeMcpClient(string rawText) : ILinkedInMcpClient
    {
        public string? Username { get; private set; }
        public string? Sections { get; private set; }
        public Task<LinkedInMcpToolResult> GetPersonProfileAsync(string username, string? sections, CancellationToken cancellationToken = default)
        {
            Username = username;
            Sections = sections;
            return Task.FromResult(new LinkedInMcpToolResult(false, rawText));
        }
        public Task<LinkedInMcpToolResult> SearchPostsAsync(SearchPostsQuery query, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<LinkedInMcpToolResult> SearchJobsAsync(SearchJobsQuery query, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<LinkedInMcpToolResult> GetJobDetailsAsync(string jobId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
