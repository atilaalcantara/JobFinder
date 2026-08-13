using JobFinder.Application.Analysis;
using JobFinder.Domain;

namespace JobFinder.UnitTests.Analysis;

public sealed class JobAnalysisPromptBuilderTests
{
    private readonly JobAnalysisPromptBuilder _builder = new();

    private static CandidateProfile CreateProfile() => new()
    {
        Target = new CandidateTarget
        {
            Roles = ["Backend Developer", ".NET Developer"],
            Seniorities = [CandidateSeniority.Mid],
        },
        Experience = new CandidateExperience { Years = 2 },
        Skills = new CandidateSkills
        {
            Strong = ["C#", ".NET"],
            Experienced = ["PostgreSQL"],
            Familiar = ["Angular"],
        },
        Preferences = new CandidatePreferences { RemotePreferred = true },
    };

    private static JobOpportunity CreateOpportunity(
        string? title = "Backend Developer .NET",
        string? description = "We need a .NET developer with 2+ years of experience.",
        string? postText = null) => new()
        {
            Source = JobSource.LinkedInJob,
            SourceId = "job-123",
            Title = title,
            Company = "Acme",
            Location = "Remote",
            Description = description,
            PostText = postText,
            AuthorHeadline = "Recruiter at Acme",
            ExternalUrls = [new Uri("https://acme.com/careers")],
        };

    [Fact]
    public void Build_IncludesOpportunityData()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());

        Assert.Contains("Backend Developer .NET", prompt.UserPrompt);
        Assert.Contains("Acme", prompt.UserPrompt);
        Assert.Contains("Remote", prompt.UserPrompt);
        Assert.Contains("2+ years of experience", prompt.UserPrompt);
        Assert.Contains("Recruiter at Acme", prompt.UserPrompt);
        Assert.Contains("https://acme.com/careers", prompt.UserPrompt);
    }

    [Fact]
    public void Build_IncludesCandidateProfileSummary()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());

        Assert.Contains("Backend Developer", prompt.UserPrompt);
        Assert.Contains("Mid", prompt.UserPrompt);
        Assert.Contains("2 years", prompt.UserPrompt);
        Assert.Contains("C#", prompt.UserPrompt);
        Assert.Contains("PostgreSQL", prompt.UserPrompt);
        Assert.Contains("Angular", prompt.UserPrompt);
        Assert.Contains("Remote preferred: true", prompt.UserPrompt);
    }

    [Fact]
    public void Build_SystemPrompt_ContainsAntiHallucinationRule()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());

        Assert.Contains("NEVER invent or guess", prompt.SystemPrompt, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_SystemPrompt_ContainsNoScoreRule()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());

        Assert.Contains("Do NOT compute or return any score", prompt.SystemPrompt, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_NeverIncludesInternalPersistenceFields()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());
        var fullPrompt = prompt.SystemPrompt + prompt.UserPrompt;

        Assert.DoesNotContain("Fingerprint", fullPrompt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("FirstSeenAt", fullPrompt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LastSeenAt", fullPrompt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NotifiedAt", fullPrompt, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_UsesPostText_WhenDescriptionAbsent()
    {
        var opportunity = CreateOpportunity(description: null, postText: "Hiring a .NET dev, remote, DM me!");

        var prompt = _builder.Build(opportunity, CreateProfile());

        Assert.Contains("Hiring a .NET dev, remote, DM me!", prompt.UserPrompt);
    }

    [Fact]
    public void Build_ThrowsOnNullOpportunity()
    {
        Assert.Throws<ArgumentNullException>(() => _builder.Build(null!, CreateProfile()));
    }

    [Fact]
    public void Build_ThrowsOnNullCandidateProfile()
    {
        Assert.Throws<ArgumentNullException>(() => _builder.Build(CreateOpportunity(), null!));
    }

    [Fact]
    public void TruncateSafely_ReturnsNull_ForNullOrWhitespace()
    {
        Assert.Null(JobAnalysisPromptBuilder.TruncateSafely(null, 10));
        Assert.Null(JobAnalysisPromptBuilder.TruncateSafely("   ", 10));
    }

    [Fact]
    public void TruncateSafely_LeavesShortTextUntouched()
    {
        var result = JobAnalysisPromptBuilder.TruncateSafely("short text", 100);

        Assert.Equal("short text", result);
    }

    [Fact]
    public void TruncateSafely_TruncatesLongText_Deterministically()
    {
        var longText = new string('a', 5000);

        var result = JobAnalysisPromptBuilder.TruncateSafely(longText, 2000);

        Assert.NotNull(result);
        Assert.True(result.Length <= 2000 + " […truncated]".Length);
        Assert.EndsWith("truncated]", result);
    }

    [Fact]
    public void TruncateSafely_NeverSplitsASurrogatePair()
    {
        // 😀 (U+1F600) é um par substituto (2 chars UTF-16). Posicionamos o corte
        // exatamente no meio dele para garantir que o método desvia corretamente.
        var emoji = "😀"; // 2 chars: high surrogate + low surrogate
        var text = new string('a', 9) + emoji + new string('b', 10);

        var result = JobAnalysisPromptBuilder.TruncateSafely(text, 10);

        Assert.NotNull(result);
        // Não deve conter um high surrogate isolado (que geraria um caractere de substituição/inválido).
        Assert.False(char.IsHighSurrogate(result[^1]) && result.Length > 0 && result[^1] == text[9]);
        Assert.StartsWith(new string('a', 9), result);
    }

    [Fact]
    public void Build_OmitsDescriptionSection_WhenNeitherDescriptionNorPostTextPresent()
    {
        var opportunity = CreateOpportunity(description: null, postText: null);

        var prompt = _builder.Build(opportunity, CreateProfile());

        Assert.Contains("(none provided)", prompt.UserPrompt);
    }

    [Fact]
    public void Build_SystemPrompt_ContainsAntiLeakageRule()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());

        Assert.Contains("ANTI-LEAKAGE RULE", prompt.SystemPrompt);
        Assert.Contains("Never use a Candidate Profile value to infer or fill a factual field", prompt.SystemPrompt);
    }

    [Fact]
    public void Build_SystemPrompt_ContainsSeniorityEvidenceExample()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());

        Assert.Contains("Do NOT infer seniority from years of experience", prompt.SystemPrompt, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_SystemPrompt_ContainsPrimaryStackContract()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());

        Assert.Contains("\"primaryStack\" CONTRACT", prompt.SystemPrompt);
        Assert.Contains("NEVER return a comma-separated string", prompt.SystemPrompt);
        Assert.Contains("do NOT define \"primaryStack\"", prompt.SystemPrompt);
    }

    [Fact]
    public void Build_SystemPrompt_ForbidsMentioningCandidateInSummary()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());

        Assert.Contains("no mention of the candidate", prompt.SystemPrompt, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_UserPrompt_PutsJobDataBeforeCandidateProfile()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());

        var jobSectionIndex = prompt.UserPrompt.IndexOf("SECTION 1", StringComparison.Ordinal);
        var profileSectionIndex = prompt.UserPrompt.IndexOf("SECTION 2", StringComparison.Ordinal);

        Assert.True(jobSectionIndex >= 0);
        Assert.True(profileSectionIndex >= 0);
        Assert.True(jobSectionIndex < profileSectionIndex);
    }

    [Fact]
    public void Build_UserPrompt_LabelsCandidateProfileAsReferenceOnlyForMismatches()
    {
        var prompt = _builder.Build(CreateOpportunity(), CreateProfile());

        Assert.Contains("CANDIDATE PROFILE (reference ONLY for potentialMismatches)", prompt.UserPrompt);
    }
}
