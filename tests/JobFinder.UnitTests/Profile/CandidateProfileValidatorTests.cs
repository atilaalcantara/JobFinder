using JobFinder.Application.Profile;

namespace JobFinder.UnitTests.Profile;

public sealed class CandidateProfileValidatorTests
{
    private readonly CandidateProfileValidator _validator = new();

    private static CandidateProfileDocument ValidDocument() => new()
    {
        Target = new CandidateTargetDocument
        {
            Roles = ["Backend Developer", ".NET Developer"],
            Seniorities = ["mid"],
        },
        Experience = new CandidateExperienceDocument { Years = 2 },
        Skills = new CandidateSkillsDocument
        {
            Strong = ["C#", ".NET"],
            Experienced = ["PostgreSQL"],
            Familiar = ["Angular"],
        },
        Preferences = new CandidatePreferencesDocument { RemotePreferred = true },
    };

    [Fact]
    public void Validate_ValidDocument_IsValid()
    {
        var result = _validator.Validate(ValidDocument());

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_FractionalExperience_IsValid()
    {
        var document = ValidDocument();
        document.Experience!.Years = 2.5m;

        var result = _validator.Validate(document);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_EmptyRoles_IsInvalid()
    {
        var document = ValidDocument();
        document.Target!.Roles = [];

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("target.roles", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_BlankRole_IsInvalid()
    {
        var document = ValidDocument();
        document.Target!.Roles = ["Backend Developer", " "];

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_DuplicateRoleCaseInsensitive_IsInvalid()
    {
        var document = ValidDocument();
        document.Target!.Roles = [".NET Developer", ".net developer"];

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("target.roles", StringComparison.Ordinal) && e.Contains("duplicate", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_EmptySeniorities_IsInvalid()
    {
        var document = ValidDocument();
        document.Target!.Seniorities = [];

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("target.seniorities", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_InvalidSeniority_IsInvalidWithClearMessage()
    {
        var document = ValidDocument();
        document.Target!.Seniorities = ["wizard"];

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("wizard", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_NegativeExperience_IsInvalid()
    {
        var document = ValidDocument();
        document.Experience!.Years = -1;

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("experience.years", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_MissingExperience_IsInvalid()
    {
        var document = ValidDocument();
        document.Experience = null;

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_BlankSkill_IsInvalid()
    {
        var document = ValidDocument();
        document.Skills!.Strong = ["C#", " "];

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_DuplicateSkillWithinSameBucket_IsInvalid()
    {
        var document = ValidDocument();
        document.Skills!.Strong = [".NET", " .net "];

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("skills.strong", StringComparison.Ordinal) && e.Contains("duplicate", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_SameSkillInDifferentBuckets_IsInvalid()
    {
        var document = ValidDocument();
        document.Skills!.Strong = [".NET"];
        document.Skills.Experienced = [" .net "];

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("'.NET'", StringComparison.Ordinal) && e.Contains("strong", StringComparison.Ordinal) && e.Contains("experienced", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_WhitespaceDifferencesOnly_AreConsideredDuplicates()
    {
        var document = ValidDocument();
        document.Skills!.Strong = ["ASP.NET Core"];
        document.Skills.Experienced = ["ASP.NET   Core"];

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_NullTarget_IsInvalid()
    {
        var document = ValidDocument();
        document.Target = null;

        var result = _validator.Validate(document);

        Assert.False(result.IsValid);
    }
}
