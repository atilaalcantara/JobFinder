using JobFinder.Application.Processing;
using JobFinder.Domain;

namespace JobFinder.UnitTests.Processing;

public sealed class ProcessingPoliciesTests
{
    [Theory]
    [InlineData(70, true, 69, false)]
    [InlineData(70, true, 70, true)]
    [InlineData(70, false, 100, false)]
    public void NotificationPolicy_UsesEligibilityAndThreshold(int minimum, bool eligible, int score, bool expected) =>
        Assert.Equal(expected, new JobNotificationPolicy(new ProcessingOptions { MinimumScore = minimum }).ShouldNotify(Score(score, eligible)));

    [Theory]
    [InlineData(-1, 10, false)] [InlineData(101, 10, false)] [InlineData(70, 0, false)] [InlineData(70, 10, true)]
    public void OptionsValidator_ValidatesBounds(int minimum, int maximum, bool valid) =>
        Assert.Equal(valid, new ProcessingOptionsValidator().Validate(null, new ProcessingOptions { MinimumScore = minimum, MaxNotificationsPerRun = maximum }).Succeeded);

    [Fact]
    public void EnrichmentSelector_PrefersExternalApplyUrl_AndNeverLinkedInOrProfile()
    {
        var selector = new EnrichmentUrlSelector();
        var external = new Uri("https://ats.example/apply");
        Assert.Equal(external, selector.Select(new JobOpportunity { Source = JobSource.LinkedInPost, ApplyUrl = external, ExternalUrls = [new Uri("https://other.example")] }));
        Assert.Equal(new Uri("https://other.example/"), selector.Select(new JobOpportunity { Source = JobSource.LinkedInPost, ApplyUrl = new Uri("https://www.linkedin.com/jobs/1"), ExternalUrls = [new Uri("https://other.example")] }));
        Assert.Null(selector.Select(new JobOpportunity { Source = JobSource.LinkedInPost, AuthorProfileUrl = new Uri("https://example.com/in/me") }));
        Assert.Null(selector.Select(new JobOpportunity { Source = JobSource.LinkedInJob, Description = "Full description", ApplyUrl = external }));
    }

    private static JobOpportunityScore Score(int score, bool eligible) => new() { Score = score, IsEligible = eligible, Components = [], EarnedKnown = 0, MaximumKnown = 0 };
}
