using JobFinder.Application.Discovery;
using JobFinder.Domain;

namespace JobFinder.UnitTests.Discovery;

public sealed class OpportunityFingerprintServiceTests
{
    private readonly OpportunityFingerprintService _service = new();

    [Fact]
    public void ComputeFingerprint_JobWithSourceId_UsesJobIdentity()
    {
        var opportunity = new JobOpportunity { Source = JobSource.LinkedInJob, SourceId = "4446253350" };

        var fingerprint = _service.ComputeFingerprint(opportunity);

        Assert.Equal("linkedin-job:4446253350", fingerprint);
    }

    [Fact]
    public void ComputeFingerprint_PostWithEmbeddedJobReference_UsesJobIdentityNotPostHash()
    {
        // Achado da Fase 2: se um post referencia inequivocamente um Job ID, a prioridade
        // é a identidade da vaga — para poder unificar com o mesmo job vindo de search_jobs.
        var post = new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            SourceId = "1000000001",
            PostText = "Estamos contratando! Ver vaga.",
        };

        var jobFromSearchJobs = new JobOpportunity { Source = JobSource.LinkedInJob, SourceId = "1000000001" };

        Assert.Equal(_service.ComputeFingerprint(jobFromSearchJobs), _service.ComputeFingerprint(post));
        Assert.Equal("linkedin-job:1000000001", _service.ComputeFingerprint(post));
    }

    [Fact]
    public void ComputeFingerprint_SamePostDifferentWhitespaceAndCasing_ProducesSameFingerprint()
    {
        var post1 = new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            AuthorName = "Jane Recruiter",
            PostText = "We're Hiring a Backend Developer!  Apply now.",
            ExternalUrls = [new Uri("https://lnkd.in/AbCdEfGh"), new Uri("https://example.com/careers")],
        };

        var post2 = new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            AuthorName = "  jane   recruiter  ",
            PostText = "we're hiring a backend developer!   apply now.",
            // Mesmas URLs, ordem diferente.
            ExternalUrls = [new Uri("https://example.com/careers"), new Uri("https://lnkd.in/AbCdEfGh")],
        };

        Assert.Equal(_service.ComputeFingerprint(post1), _service.ComputeFingerprint(post2));
    }

    [Fact]
    public void ComputeFingerprint_DifferentRelevantText_ProducesDifferentFingerprint()
    {
        var post1 = new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            AuthorName = "Jane Recruiter",
            PostText = "We're hiring a Backend Developer.",
        };

        var post2 = new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            AuthorName = "Jane Recruiter",
            PostText = "We're hiring a Frontend Developer.",
        };

        Assert.NotEqual(_service.ComputeFingerprint(post1), _service.ComputeFingerprint(post2));
    }

    [Fact]
    public void ComputeFingerprint_RelativeTimestamp_DoesNotInfluenceFingerprint()
    {
        var post1 = new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            AuthorName = "Jane Recruiter",
            PostText = "We're hiring a Backend Developer.",
            PublishedAgoRaw = "9 h",
        };

        var post2 = post1 with { PublishedAgoRaw = "2 d" };

        Assert.Equal(_service.ComputeFingerprint(post1), _service.ComputeFingerprint(post2));
    }

    [Fact]
    public void ComputeFingerprint_PostFingerprint_HasStablePrefix()
    {
        var post = new JobOpportunity { Source = JobSource.LinkedInPost, PostText = "hello" };

        var fingerprint = _service.ComputeFingerprint(post);

        Assert.StartsWith("linkedin-post:", fingerprint);
    }
}
