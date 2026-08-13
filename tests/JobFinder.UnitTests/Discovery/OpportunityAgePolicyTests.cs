using JobFinder.Application.Discovery;
using JobFinder.Domain;
using JobFinder.UnitTests.TestUtilities;
using Microsoft.Extensions.Options;

namespace JobFinder.UnitTests.Discovery;

public sealed class OpportunityAgePolicyTests
{
    private static readonly DateTimeOffset ReferenceNow = new(2026, 8, 12, 12, 0, 0, TimeSpan.Zero);

    private static OpportunityAgePolicy CreatePolicy(int maximumAgeDays = 14) =>
        new(Options.Create(new DiscoveryOptions { MaximumAgeDays = maximumAgeDays }), new TestTimeProvider(ReferenceNow));

    private static JobOpportunity CreateOpportunity(DateTimeOffset? publishedAt) => new()
    {
        Source = JobSource.LinkedInJob,
        PublishedAt = publishedAt,
    };

    [Fact]
    public void Assess_PublishedThirteenDaysAgo_IsAccepted()
    {
        var policy = CreatePolicy();
        var opportunity = CreateOpportunity(ReferenceNow.AddDays(-13));

        var assessment = policy.Assess(opportunity);

        Assert.True(assessment.IsWithinMaximumAge);
        Assert.True(assessment.AgeKnown);
    }

    [Fact]
    public void Assess_PublishedExactlyFourteenDaysAgo_IsAccepted()
    {
        var policy = CreatePolicy();
        var opportunity = CreateOpportunity(ReferenceNow.AddDays(-14));

        var assessment = policy.Assess(opportunity);

        Assert.True(assessment.IsWithinMaximumAge);
        Assert.True(assessment.AgeKnown);
    }

    [Fact]
    public void Assess_PublishedFifteenDaysAgo_IsRejected()
    {
        var policy = CreatePolicy();
        var opportunity = CreateOpportunity(ReferenceNow.AddDays(-15));

        var assessment = policy.Assess(opportunity);

        Assert.False(assessment.IsWithinMaximumAge);
        Assert.True(assessment.AgeKnown);
    }

    [Fact]
    public void Assess_PublishedAtIsNull_AgeIsUnknownAndNeverAutomaticallyRejected()
    {
        var policy = CreatePolicy();
        var opportunity = CreateOpportunity(publishedAt: null);

        var assessment = policy.Assess(opportunity);

        Assert.False(assessment.AgeKnown);
        Assert.True(assessment.IsWithinMaximumAge);
        Assert.Null(assessment.Age);
    }

    [Fact]
    public void Assess_RespectsConfiguredMaximumAgeDays()
    {
        var policy = CreatePolicy(maximumAgeDays: 7);
        var opportunity = CreateOpportunity(ReferenceNow.AddDays(-8));

        var assessment = policy.Assess(opportunity);

        Assert.False(assessment.IsWithinMaximumAge);
    }
}
