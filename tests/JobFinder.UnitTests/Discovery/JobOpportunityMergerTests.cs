using JobFinder.Application.Discovery;
using JobFinder.Domain;

namespace JobFinder.UnitTests.Discovery;

public sealed class JobOpportunityMergerTests
{
    [Fact]
    public void Merge_IncomingFieldNull_KeepsExistingValue()
    {
        var existing = new JobOpportunity { Source = JobSource.LinkedInJob, Company = "Acme Corp" };
        var incoming = new JobOpportunity { Source = JobSource.LinkedInJob, Company = null };

        var merged = JobOpportunityMerger.Merge(existing, incoming);

        Assert.Equal("Acme Corp", merged.Company);
    }

    [Fact]
    public void Merge_IncomingFieldPresent_PrefersIncomingValue()
    {
        var existing = new JobOpportunity { Source = JobSource.LinkedInJob, Title = "Old title" };
        var incoming = new JobOpportunity { Source = JobSource.LinkedInJob, Title = "New title" };

        var merged = JobOpportunityMerger.Merge(existing, incoming);

        Assert.Equal("New title", merged.Title);
    }

    [Fact]
    public void Merge_IncomingExternalUrlsEmpty_KeepsExistingUrls()
    {
        var existing = new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            ExternalUrls = [new Uri("https://lnkd.in/AbCdEfGh")],
        };
        var incoming = new JobOpportunity { Source = JobSource.LinkedInPost, ExternalUrls = [] };

        var merged = JobOpportunityMerger.Merge(existing, incoming);

        Assert.Single(merged.ExternalUrls);
    }

    [Fact]
    public void Merge_NeverDegradesExistingDataWithNull()
    {
        var existing = new JobOpportunity
        {
            Source = JobSource.LinkedInJob,
            Title = "Backend Developer",
            Company = "Acme",
            Location = "Remote",
            Description = "Full description",
        };
        var incoming = new JobOpportunity { Source = JobSource.LinkedInJob };

        var merged = JobOpportunityMerger.Merge(existing, incoming);

        Assert.Equal(existing.Title, merged.Title);
        Assert.Equal(existing.Company, merged.Company);
        Assert.Equal(existing.Location, merged.Location);
        Assert.Equal(existing.Description, merged.Description);
    }
}
