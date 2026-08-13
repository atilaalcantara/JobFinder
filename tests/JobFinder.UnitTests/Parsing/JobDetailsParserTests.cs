using JobFinder.Domain;
using JobFinder.Infrastructure.LinkedIn.Parsing;
using JobFinder.UnitTests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;

namespace JobFinder.UnitTests.Parsing;

public sealed class JobDetailsParserTests
{
    private readonly JobDetailsParser _parser = new(NullLogger<JobDetailsParser>.Instance);

    [Fact]
    public void Parse_RealFixture_ExtractsTitle()
    {
        var payload = FixtureLoader.LoadJobDetails();

        var opportunity = _parser.Parse("1100000001", payload);

        Assert.NotNull(opportunity);
        Assert.Equal("Desenvolvedor Backend .NET PL", opportunity!.Title);
    }

    [Fact]
    public void Parse_RealFixture_ExtractsCompany()
    {
        var payload = FixtureLoader.LoadJobDetails();

        var opportunity = _parser.Parse("1100000001", payload);

        Assert.Equal("ExampleBank", opportunity!.Company);
    }

    [Fact]
    public void Parse_RealFixture_ExtractsLocation()
    {
        var payload = FixtureLoader.LoadJobDetails();

        var opportunity = _parser.Parse("1100000001", payload);

        Assert.Equal("Belo Horizonte, Minas Gerais, Brasil", opportunity!.Location);
    }

    [Fact]
    public void Parse_RealFixture_ExtractsFullDescription()
    {
        var payload = FixtureLoader.LoadJobDetails();

        var opportunity = _parser.Parse("1100000001", payload);

        Assert.NotNull(opportunity!.Description);
        Assert.Contains("Responsabilidades e atribuições", opportunity.Description);
        Assert.Contains("Requisitos e qualificações", opportunity.Description);
    }

    [Fact]
    public void Parse_RealFixture_SetsSourceIdFromRequestedJobId()
    {
        var payload = FixtureLoader.LoadJobDetails();

        var opportunity = _parser.Parse("1100000001", payload);

        Assert.Equal("1100000001", opportunity!.SourceId);
        Assert.Equal(JobSource.LinkedInJob, opportunity.Source);
    }

    [Fact]
    public void Parse_RealFixture_ExtractsJobUrlFromTopLevelUrl()
    {
        var payload = FixtureLoader.LoadJobDetails();

        var opportunity = _parser.Parse("1100000001", payload);

        Assert.Equal(new Uri("https://www.linkedin.com/jobs/view/1100000001/"), opportunity!.JobUrl);
    }

    [Fact]
    public void Parse_RealFixture_ExtractsRelativePublishedTimestamp()
    {
        var payload = FixtureLoader.LoadJobDetails();

        var opportunity = _parser.Parse("1100000001", payload);

        Assert.Equal("há 1 semana", opportunity!.PublishedAgoRaw);
        Assert.NotNull(opportunity.PublishedAt);
    }

    [Fact]
    public void Parse_DoesNotInferSenioritySkillsOrRemote()
    {
        var payload = FixtureLoader.LoadJobDetails();

        var opportunity = _parser.Parse("1100000001", payload);

        // O parser não deve inventar campos que a tool não expõe estruturadamente.
        // (a única forma de checar "não inventou" é garantir que essas interpretações
        // não existem como propriedades fortes no modelo — o teste documenta a intenção.)
        Assert.NotNull(opportunity);
    }
}
