using JobFinder.Application.Analysis;
using JobFinder.Domain;
using JobFinder.Infrastructure.Analysis;
using JobFinder.Infrastructure.Analysis.Models;

namespace JobFinder.UnitTests.Analysis;

public sealed class JobOpportunityAnalysisMapperTests
{
    private static JobOpportunityAnalysisResponse CreateValidResponse() => new()
    {
        IsJobOpportunity = true,
        Role = "Backend Developer",
        Seniority = JobSeniority.Mid,
        PrimaryStack = ".NET",
        RequiredSkills = ["C#", "ASP.NET Core"],
        PreferredSkills = ["Kubernetes"],
        MinimumYearsExperience = 2,
        WorkMode = WorkMode.Remote,
        BrazilEligibility = BrazilEligibility.Yes,
        Summary = "A .NET backend role matching most of the candidate's stack.",
        PotentialMismatches = [],
    };

    [Fact]
    public void Map_MapsAllFieldsCorrectly()
    {
        var response = CreateValidResponse();

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.True(result.IsJobOpportunity);
        Assert.Equal("Backend Developer", result.Role);
        Assert.Equal(JobSeniority.Mid, result.Seniority);
        Assert.Equal(".NET", result.PrimaryStack);
        Assert.Equal(["C#", "ASP.NET Core"], result.RequiredSkills);
        Assert.Equal(["Kubernetes"], result.PreferredSkills);
        Assert.Equal(2, result.MinimumYearsExperience);
        Assert.Equal(WorkMode.Remote, result.WorkMode);
        Assert.Equal(BrazilEligibility.Yes, result.BrazilEligibility);
        Assert.Equal("A .NET backend role matching most of the candidate's stack.", result.Summary);
        Assert.Empty(result.PotentialMismatches);
    }

    [Fact]
    public void Map_NormalizesNullListsToEmpty()
    {
        var response = CreateValidResponse();
        response.RequiredSkills = null;
        response.PreferredSkills = null;
        response.PotentialMismatches = null;

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Empty(result.RequiredSkills);
        Assert.Empty(result.PreferredSkills);
        Assert.Empty(result.PotentialMismatches);
    }

    [Fact]
    public void Map_NormalizesWhitespaceOnlyStringsToNull()
    {
        var response = CreateValidResponse();
        response.Role = "   ";
        response.PrimaryStack = "";
        response.Summary = "   ";

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Null(result.Role);
        Assert.Null(result.PrimaryStack);
        Assert.Null(result.Summary);
    }

    [Fact]
    public void Map_DiscardsBlankItemsInsideLists()
    {
        var response = CreateValidResponse();
        response.RequiredSkills = ["C#", "  ", "", "ASP.NET Core"];

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Equal(["C#", "ASP.NET Core"], result.RequiredSkills);
    }

    [Fact]
    public void Map_ThrowsWhenMinimumYearsExperienceIsNegative()
    {
        var response = CreateValidResponse();
        response.MinimumYearsExperience = -1;

        var exception = Assert.Throws<JobOpportunityAnalysisException>(() => JobOpportunityAnalysisMapper.Map(response));
        Assert.Contains("negativo", exception.Message);
    }

    [Fact]
    public void Map_AllowsNullMinimumYearsExperience()
    {
        var response = CreateValidResponse();
        response.MinimumYearsExperience = null;

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Null(result.MinimumYearsExperience);
    }

    [Fact]
    public void Map_AllowsUnknownEnumValues()
    {
        var response = CreateValidResponse();
        response.Seniority = JobSeniority.Unknown;
        response.WorkMode = WorkMode.Unknown;
        response.BrazilEligibility = BrazilEligibility.Unknown;

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Equal(JobSeniority.Unknown, result.Seniority);
        Assert.Equal(WorkMode.Unknown, result.WorkMode);
        Assert.Equal(BrazilEligibility.Unknown, result.BrazilEligibility);
    }

    [Fact]
    public void Map_ThrowsWhenSeniorityIsOutOfRange()
    {
        var response = CreateValidResponse();
        response.Seniority = (JobSeniority)999;

        Assert.Throws<JobOpportunityAnalysisException>(() => JobOpportunityAnalysisMapper.Map(response));
    }

    [Fact]
    public void Map_ThrowsOnNullResponse()
    {
        Assert.Throws<ArgumentNullException>(() => JobOpportunityAnalysisMapper.Map(null!));
    }

    [Fact]
    public void Map_MinimumYearsExperience_NullMeansUnknown_NotZero()
    {
        var response = CreateValidResponse();
        response.MinimumYearsExperience = null;

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Null(result.MinimumYearsExperience);
    }

    [Fact]
    public void Map_MinimumYearsExperience_KnownValue_IsPreserved()
    {
        var response = CreateValidResponse();
        response.MinimumYearsExperience = 3;

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Equal(3, result.MinimumYearsExperience);
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("unknown")]
    [InlineData("UNKNOWN")]
    [InlineData("N/A")]
    [InlineData("none")]
    public void Map_Role_TreatsSentinelTextAsNull(string sentinel)
    {
        var response = CreateValidResponse();
        response.Role = sentinel;

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Null(result.Role);
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("n/a")]
    public void Map_PrimaryStack_TreatsSentinelTextAsNull(string sentinel)
    {
        var response = CreateValidResponse();
        response.PrimaryStack = sentinel;

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Null(result.PrimaryStack);
    }

    [Fact]
    public void Map_Role_RealValueContainingUnknownSubstring_IsNotTreatedAsSentinel()
    {
        var response = CreateValidResponse();
        response.Role = "Unknown Systems Backend Developer";

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Equal("Unknown Systems Backend Developer", result.Role);
    }

    [Fact]
    public void Map_WhenNotJobOpportunity_ClearsAllSecondaryFields_EvenIfWireResponsePopulatedThem()
    {
        var response = CreateValidResponse();
        response.IsJobOpportunity = false;
        response.Role = "Backend Developer";
        response.Seniority = JobSeniority.Senior;
        response.PrimaryStack = ".NET";
        response.RequiredSkills = ["C#"];
        response.PreferredSkills = ["Kafka", "Docker"];
        response.MinimumYearsExperience = 5;
        response.WorkMode = WorkMode.Remote;
        response.BrazilEligibility = BrazilEligibility.Yes;
        response.PotentialMismatches = ["something"];

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.False(result.IsJobOpportunity);
        Assert.Null(result.Role);
        Assert.Equal(JobSeniority.Unknown, result.Seniority);
        Assert.Null(result.PrimaryStack);
        Assert.Empty(result.RequiredSkills);
        Assert.Empty(result.PreferredSkills);
        Assert.Null(result.MinimumYearsExperience);
        Assert.Equal(WorkMode.Unknown, result.WorkMode);
        Assert.Equal(BrazilEligibility.Unknown, result.BrazilEligibility);
        Assert.Empty(result.PotentialMismatches);
    }

    [Fact]
    public void Map_WhenNotJobOpportunity_KeepsSummary()
    {
        var response = CreateValidResponse();
        response.IsJobOpportunity = false;
        response.Summary = "This is a post about hiring philosophy, not an actual job opening.";

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.Equal("This is a post about hiring philosophy, not an actual job opening.", result.Summary);
    }

    [Fact]
    public void Map_WhenIsJobOpportunity_KeepsAllFields()
    {
        var response = CreateValidResponse();
        response.IsJobOpportunity = true;

        var result = JobOpportunityAnalysisMapper.Map(response);

        Assert.True(result.IsJobOpportunity);
        Assert.NotNull(result.Role);
        Assert.NotEmpty(result.RequiredSkills);
    }
}
