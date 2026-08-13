using JobFinder.Domain;
using JobFinder.Infrastructure.LinkedIn.Models;
using JobFinder.Infrastructure.LinkedIn.Parsing;
using JobFinder.UnitTests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;

namespace JobFinder.UnitTests.Parsing;

public sealed class SearchPostsParserTests
{
    private readonly SearchPostsParser _parser = new(NullLogger<SearchPostsParser>.Instance);

    [Fact]
    public void Parse_RealFixture_SeparatesMultiplePosts()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload);

        Assert.Equal(3, opportunities.Count);
        Assert.All(opportunities, o => Assert.Equal(JobSource.LinkedInPost, o.Source));
    }

    [Fact]
    public void Parse_RealFixture_ExtractsAuthorNameForEachPost()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload).ToList();

        Assert.Contains(opportunities, o => o.AuthorName == "Jane Recruiter");
        Assert.Contains(opportunities, o => o.AuthorName == "AcmeTalent");
        Assert.Contains(opportunities, o => o.AuthorName == "Alex Talent");
    }

    [Fact]
    public void Parse_RealFixture_ExtractsAuthorHeadlineWhenPresent()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload).ToList();

        var jane = opportunities.Single(o => o.AuthorName == "Jane Recruiter");
        Assert.Equal("Business Manager at Example Corp", jane.AuthorHeadline);

        var alex = opportunities.Single(o => o.AuthorName == "Alex Talent");
        Assert.Equal("IT Recruiter - Talent Acquisition and HR Executive", alex.AuthorHeadline);
    }

    [Fact]
    public void Parse_RealFixture_HeadlineIsNullWhenPostHasNoHeadlineLine()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload).ToList();

        var acmeTalent = opportunities.Single(o => o.AuthorName == "AcmeTalent");
        Assert.Null(acmeTalent.AuthorHeadline);
    }

    [Fact]
    public void Parse_RealFixture_ExtractsAuthorProfileUrlWhenAPersonReferenceMatchesExactly()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload).ToList();

        var jane = opportunities.Single(o => o.AuthorName == "Jane Recruiter");
        Assert.Equal(new Uri("https://www.linkedin.com/in/jane-recruiter-example/"), jane.AuthorProfileUrl);

        var alex = opportunities.Single(o => o.AuthorName == "Alex Talent");
        Assert.Equal(new Uri("https://www.linkedin.com/in/alex-talent-example/"), alex.AuthorProfileUrl);
    }

    [Fact]
    public void Parse_RealFixture_AuthorProfileUrlIsNullWhenAuthorIsACompanyPage()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload).ToList();

        var acmeTalent = opportunities.Single(o => o.AuthorName == "AcmeTalent");
        Assert.Null(acmeTalent.AuthorProfileUrl);
    }

    [Fact]
    public void Parse_RealFixture_ExtractsExternalUrlFoundInPostText()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload).ToList();

        var alex = opportunities.Single(o => o.AuthorName == "Alex Talent");
        Assert.Contains(new Uri("https://lnkd.in/AbCdEfGh"), alex.ExternalUrls);
    }

    [Fact]
    public void Parse_RealFixture_NeverSetsPostUrl()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload);

        // Achado do spike: o LinkedIn MCP não expõe permalink/ID de post — jamais inventar um.
        Assert.All(opportunities, o => Assert.Null(o.PostUrl));
    }

    [Fact]
    public void Parse_RealFixture_PreservesOriginalPostText()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload).ToList();

        var jane = opportunities.Single(o => o.AuthorName == "Jane Recruiter");
        Assert.Contains("Lead Backend Developer", jane.PostText);
        Assert.Contains("Kafka, Kubernetes", jane.PostText);
    }

    [Fact]
    public void Parse_RealFixture_ExtractsRelativeTimestampPerPost()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload).ToList();

        Assert.Equal("9 h", opportunities.Single(o => o.AuthorName == "Jane Recruiter").PublishedAgoRaw);
        Assert.Equal("8 h", opportunities.Single(o => o.AuthorName == "AcmeTalent").PublishedAgoRaw);
        Assert.Equal("1 d", opportunities.Single(o => o.AuthorName == "Alex Talent").PublishedAgoRaw);
    }

    [Fact]
    public void Parse_RealFixture_ExtractsJobUrlForPostsThatEmbedAJobCard()
    {
        var payload = FixtureLoader.LoadSearchPosts();

        var opportunities = _parser.Parse(payload).ToList();

        var jane = opportunities.Single(o => o.AuthorName == "Jane Recruiter");
        Assert.Equal(new Uri("https://www.linkedin.com/jobs/view/1000000001/"), jane.JobUrl);
        Assert.Equal("1000000001", jane.SourceId);

        var alex = opportunities.Single(o => o.AuthorName == "Alex Talent");
        Assert.Equal(new Uri("https://www.linkedin.com/jobs/view/1000000003/"), alex.JobUrl);
    }

    [Fact]
    public void Parse_EmptyPayload_ReturnsEmptyCollection()
    {
        var payload = new LinkedInScrapedPayload();

        var opportunities = _parser.Parse(payload);

        Assert.Empty(opportunities);
    }
}
