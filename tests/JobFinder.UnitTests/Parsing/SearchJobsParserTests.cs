using JobFinder.Domain;
using JobFinder.Infrastructure.LinkedIn.Models;
using JobFinder.Infrastructure.LinkedIn.Parsing;
using JobFinder.UnitTests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;

namespace JobFinder.UnitTests.Parsing;

public sealed class SearchJobsParserTests
{
    private readonly SearchJobsParser _parser = new(NullLogger<SearchJobsParser>.Instance);

    [Fact]
    public void Parse_RealFixture_ExtractsJobEvenThoughTopLevelJobIdsIsEmpty()
    {
        var payload = FixtureLoader.LoadSearchJobs();

        // Achado do spike: job_ids vem [] nesta fixture, mas há 1 vaga em references.
        Assert.NotNull(payload.JobIds);
        Assert.Empty(payload.JobIds!);

        var opportunities = _parser.Parse(payload);

        var opportunity = Assert.Single(opportunities);
        Assert.Equal(JobSource.LinkedInJob, opportunity.Source);
    }

    [Fact]
    public void Parse_RealFixture_ExtractsJobIdFromReferenceUrl()
    {
        var payload = FixtureLoader.LoadSearchJobs();

        var opportunity = Assert.Single(_parser.Parse(payload));

        Assert.Equal("1100000001", opportunity.SourceId);
    }

    [Fact]
    public void Parse_RealFixture_BuildsAbsoluteJobUrl()
    {
        var payload = FixtureLoader.LoadSearchJobs();

        var opportunity = Assert.Single(_parser.Parse(payload));

        Assert.Equal(new Uri("https://www.linkedin.com/jobs/view/1100000001/"), opportunity.JobUrl);
    }

    [Fact]
    public void Parse_RealFixture_UsesReferenceTextAsTitleWhenItLooksLikeARealTitle()
    {
        var payload = FixtureLoader.LoadSearchJobs();

        var opportunity = Assert.Single(_parser.Parse(payload));

        Assert.Equal("Desenvolvedor Backend .NET PL", opportunity.Title);
    }

    [Fact]
    public void Parse_IgnoresReferencesThatAreNotJobKind()
    {
        var payload = new LinkedInScrapedPayload
        {
            References = new Dictionary<string, List<LinkedInReference>>
            {
                ["search_results"] =
                [
                    new LinkedInReference { Kind = "person", Url = "/in/someone/", Text = "Someone" },
                    new LinkedInReference { Kind = "company", Url = "/company/acme/", Text = "Acme" },
                ],
            },
        };

        var opportunities = _parser.Parse(payload);

        Assert.Empty(opportunities);
    }

    [Fact]
    public void Parse_DoesNotDuplicateTheSameJobReference()
    {
        var payload = new LinkedInScrapedPayload
        {
            References = new Dictionary<string, List<LinkedInReference>>
            {
                ["search_results"] =
                [
                    new LinkedInReference { Kind = "job", Url = "/jobs/view/42/", Text = "Backend Engineer" },
                    new LinkedInReference { Kind = "job", Url = "/jobs/view/42/", Text = "1 de 1 competência corresponde" },
                ],
            },
        };

        var opportunities = _parser.Parse(payload);

        var opportunity = Assert.Single(opportunities);
        Assert.Equal("42", opportunity.SourceId);
        // A primeira ocorrência (com título utilizável) é a mantida.
        Assert.Equal("Backend Engineer", opportunity.Title);
    }

    [Fact]
    public void Parse_UsesNullTitleWhenReferenceTextIsAGenericUiLabel()
    {
        var payload = new LinkedInScrapedPayload
        {
            References = new Dictionary<string, List<LinkedInReference>>
            {
                ["search_results"] =
                [
                    new LinkedInReference { Kind = "job", Url = "/jobs/view/99/", Text = "Ver vaga" },
                ],
            },
        };

        var opportunity = Assert.Single(_parser.Parse(payload));

        Assert.Null(opportunity.Title);
    }

    [Fact]
    public void Parse_IgnoresJobReferenceWithoutExtractableId()
    {
        var payload = new LinkedInScrapedPayload
        {
            References = new Dictionary<string, List<LinkedInReference>>
            {
                ["search_results"] =
                [
                    new LinkedInReference { Kind = "job", Url = "/jobs/collections/recommended/", Text = "Ver todas" },
                ],
            },
        };

        var opportunities = _parser.Parse(payload);

        Assert.Empty(opportunities);
    }

    [Fact]
    public void Parse_NoReferences_ReturnsEmptyCollection()
    {
        var payload = new LinkedInScrapedPayload();

        var opportunities = _parser.Parse(payload);

        Assert.Empty(opportunities);
    }
}
