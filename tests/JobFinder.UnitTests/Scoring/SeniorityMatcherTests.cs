using JobFinder.Application.Scoring;
using JobFinder.Domain;

namespace JobFinder.UnitTests.Scoring;

public sealed class SeniorityMatcherTests
{
    [Fact]
    public void Distance_ExactMatch_IsZero()
    {
        var distance = SeniorityMatcher.Distance(JobSeniority.Mid, [CandidateSeniority.Mid]);

        Assert.Equal(0, distance);
    }

    [Fact]
    public void Distance_OneLevelAbove_IsOne()
    {
        var distance = SeniorityMatcher.Distance(JobSeniority.Senior, [CandidateSeniority.Mid]);

        Assert.Equal(1, distance);
    }

    [Fact]
    public void Distance_OneLevelBelow_IsOne()
    {
        var distance = SeniorityMatcher.Distance(JobSeniority.Junior, [CandidateSeniority.Mid]);

        Assert.Equal(1, distance);
    }

    [Fact]
    public void Distance_TakesMinimumAcrossMultipleTargets()
    {
        var distance = SeniorityMatcher.Distance(JobSeniority.Senior, [CandidateSeniority.Junior, CandidateSeniority.Mid]);

        Assert.Equal(1, distance);
    }

    [Fact]
    public void Distance_FarApart_IsLarge()
    {
        var distance = SeniorityMatcher.Distance(JobSeniority.Lead, [CandidateSeniority.Intern]);

        Assert.Equal(6, distance);
    }

    [Fact]
    public void Distance_ReturnsMaxValue_WhenJobIsUnknown()
    {
        var distance = SeniorityMatcher.Distance(JobSeniority.Unknown, [CandidateSeniority.Mid]);

        Assert.Equal(int.MaxValue, distance);
    }

    [Fact]
    public void Distance_ReturnsMaxValue_WhenNoTargets()
    {
        var distance = SeniorityMatcher.Distance(JobSeniority.Mid, []);

        Assert.Equal(int.MaxValue, distance);
    }
}
