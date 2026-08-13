using JobFinder.Application.Scoring;
using JobFinder.Domain;
using Microsoft.Extensions.Options;

namespace JobFinder.UnitTests.Scoring;

public sealed class JobOpportunityScorerTests
{
    private static CandidateProfile CreateProfile() => new()
    {
        Target = new CandidateTarget { Roles = ["Backend Developer", ".NET Developer"], Seniorities = [CandidateSeniority.Mid] },
        Experience = new CandidateExperience { Years = 2 },
        Skills = new CandidateSkills
        {
            Strong = ["C#", ".NET", "ASP.NET Core", "REST APIs"],
            Experienced = ["PostgreSQL", "MongoDB", "Redis", "Docker", "Kubernetes", "Kafka"],
            Familiar = ["Angular"],
        },
        Preferences = new CandidatePreferences { RemotePreferred = true },
    };

    private static JobOpportunityAnalysis CreateAnalysis(
        bool isJobOpportunity = true,
        string? role = "Backend Developer",
        JobSeniority seniority = JobSeniority.Mid,
        string? primaryStack = ".NET",
        IReadOnlyList<string>? requiredSkills = null,
        IReadOnlyList<string>? preferredSkills = null,
        decimal? minimumYearsExperience = 2,
        WorkMode workMode = WorkMode.Remote,
        BrazilEligibility brazilEligibility = BrazilEligibility.Yes,
        IReadOnlyList<string>? potentialMismatches = null) => new()
        {
            IsJobOpportunity = isJobOpportunity,
            Role = role,
            Seniority = seniority,
            PrimaryStack = primaryStack,
            RequiredSkills = requiredSkills ?? ["C#", "ASP.NET Core"],
            PreferredSkills = preferredSkills ?? [],
            MinimumYearsExperience = minimumYearsExperience,
            WorkMode = workMode,
            BrazilEligibility = brazilEligibility,
            Summary = "Uma vaga sintética para teste.",
            PotentialMismatches = potentialMismatches ?? [],
        };

    private static JobOpportunityScorer CreateScorer(ScoringOptions? options = null) =>
        new(Microsoft.Extensions.Options.Options.Create(options ?? new ScoringOptions()));

    // ---------- Determinismo ----------

    [Fact]
    public void Score_IsFullyDeterministic_Across100Executions()
    {
        var scorer = CreateScorer();
        var analysis = CreateAnalysis();
        var profile = CreateProfile();

        var first = scorer.Score(analysis, profile);

        for (var i = 0; i < 100; i++)
        {
            var result = scorer.Score(analysis, profile);
            Assert.Equal(first.Score, result.Score);
            Assert.Equal(first.IsEligible, result.IsEligible);
            Assert.Equal(first.EarnedKnown, result.EarnedKnown);
            Assert.Equal(first.MaximumKnown, result.MaximumKnown);
        }
    }

    // ---------- Vaga quase perfeita ----------

    [Fact]
    public void Score_NearPerfectMatch_ProducesHighScoreAndEligible()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile();
        var analysis = CreateAnalysis(
            role: "Backend .NET Developer",
            seniority: JobSeniority.Mid,
            primaryStack: ".NET",
            requiredSkills: ["C#", ".NET", "ASP.NET Core", "REST APIs", "PostgreSQL", "Docker"],
            minimumYearsExperience: 2,
            workMode: WorkMode.Remote,
            brazilEligibility: BrazilEligibility.Yes);

        var result = scorer.Score(analysis, profile);

        Assert.True(result.Score >= 85, $"Esperado score alto, obtido {result.Score}.");
        Assert.True(result.IsEligible);
        Assert.Empty(result.MissingRequiredSkills);
    }

    // ---------- Faltam 1-2 tecnologias ----------

    [Fact]
    public void Score_MissingOneOrTwoRequiredSkills_StillKeepsGoodScore()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile();
        var analysis = CreateAnalysis(
            requiredSkills: ["C#", ".NET", "ASP.NET Core", "PostgreSQL", "Terraform", "RabbitMQ"]);

        var result = scorer.Score(analysis, profile);

        Assert.True(result.Score >= 65, $"Esperado score ainda bom, obtido {result.Score}.");
        Assert.Contains("Terraform", result.MissingRequiredSkills);
        Assert.Contains("RabbitMQ", result.MissingRequiredSkills);
    }

    // ---------- Stack incompatível ----------

    [Fact]
    public void Score_IncompatibleStack_DropsSignificantlyAndWarns()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile();

        var compatibleAnalysis = CreateAnalysis();
        var incompatibleAnalysis = CreateAnalysis(primaryStack: "Java", requiredSkills: ["Java", "Spring Boot"]);

        var compatibleResult = scorer.Score(compatibleAnalysis, profile);
        var incompatibleResult = scorer.Score(incompatibleAnalysis, profile);

        var stackComponent = Assert.Single(incompatibleResult.Components, c => c.Name == "Primary Stack");
        Assert.Equal(ScoreComponentStatus.Incompatible, stackComponent.Status);
        Assert.Equal(0m, stackComponent.Earned);
        Assert.Contains(incompatibleResult.Warnings, w => w.Contains("penalidade", StringComparison.OrdinalIgnoreCase));
        Assert.True(incompatibleResult.Score < compatibleResult.Score - 20, "Score deveria cair significativamente com stack incompatível.");
    }

    [Fact]
    public void Score_StackUnknown_DoesNotApplyPenalty()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile();
        var analysis = CreateAnalysis(primaryStack: null);

        var result = scorer.Score(analysis, profile);

        Assert.DoesNotContain(result.Warnings, w => w.Contains("penalidade", StringComparison.OrdinalIgnoreCase));
        var stackComponent = Assert.Single(result.Components, c => c.Name == "Primary Stack");
        Assert.Equal(ScoreComponentStatus.Unknown, stackComponent.Status);
    }

    // ---------- Seniority acima ----------

    [Fact]
    public void Score_SeniorityOneLevelAbove_GetsPartialCreditNotZero()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile(); // target = Mid
        var analysis = CreateAnalysis(seniority: JobSeniority.Senior);

        var result = scorer.Score(analysis, profile);

        var seniorityComponent = Assert.Single(result.Components, c => c.Name == "Seniority");
        Assert.Equal(ScoreComponentStatus.Partial, seniorityComponent.Status);
        Assert.True(seniorityComponent.Earned > 0m, "Um nível acima não deveria zerar o componente.");
        Assert.True(seniorityComponent.Earned < seniorityComponent.Maximum, "Um nível acima não deveria ser pontuação máxima.");
    }

    // ---------- Experience ----------

    [Theory]
    [InlineData(null, ScoreComponentStatus.Unknown, 0)]
    [InlineData(2, ScoreComponentStatus.Matched, 10)]
    [InlineData(3, ScoreComponentStatus.Partial, 7)]
    [InlineData(4, ScoreComponentStatus.Partial, 4)]
    [InlineData(5, ScoreComponentStatus.Missing, 0)]
    public void Score_Experience_FollowsShortfallBaseline(int? requiredYears, ScoreComponentStatus expectedStatus, decimal expectedEarned)
    {
        var scorer = CreateScorer();
        var profile = CreateProfile(); // 2 anos
        var analysis = CreateAnalysis(minimumYearsExperience: requiredYears);

        var result = scorer.Score(analysis, profile);

        var experienceComponent = Assert.Single(result.Components, c => c.Name == "Experience");
        Assert.Equal(expectedStatus, experienceComponent.Status);
        Assert.Equal(expectedEarned, experienceComponent.Earned);
    }

    // ---------- BrazilEligibility ----------

    [Fact]
    public void Score_BrazilEligible_GetsFullComponentAndStaysEligible()
    {
        var scorer = CreateScorer();
        var result = scorer.Score(CreateAnalysis(brazilEligibility: BrazilEligibility.Yes), CreateProfile());

        var component = Assert.Single(result.Components, c => c.Name == "Brazil Eligibility");
        Assert.Equal(ScoreComponentStatus.Matched, component.Status);
        Assert.Equal(component.Maximum, component.Earned);
        Assert.True(result.IsEligible);
    }

    [Fact]
    public void Score_BrazilUnknown_IsNeutralAndStaysEligible()
    {
        var scorer = CreateScorer();
        var result = scorer.Score(CreateAnalysis(brazilEligibility: BrazilEligibility.Unknown), CreateProfile());

        var component = Assert.Single(result.Components, c => c.Name == "Brazil Eligibility");
        Assert.Equal(ScoreComponentStatus.Unknown, component.Status);
        Assert.True(result.IsEligible);
    }

    [Fact]
    public void Score_BrazilNotEligible_MakesJobIneligible()
    {
        var scorer = CreateScorer();
        var result = scorer.Score(CreateAnalysis(brazilEligibility: BrazilEligibility.No), CreateProfile());

        var component = Assert.Single(result.Components, c => c.Name == "Brazil Eligibility");
        Assert.Equal(ScoreComponentStatus.Incompatible, component.Status);
        Assert.False(result.IsEligible);
    }

    // ---------- RemotePreferred / WorkMode ----------

    [Fact]
    public void Score_WorkModeRemote_WhenRemotePreferred_GetsFullCredit()
    {
        var scorer = CreateScorer();
        var result = scorer.Score(CreateAnalysis(workMode: WorkMode.Remote), CreateProfile());

        var component = Assert.Single(result.Components, c => c.Name == "Work Mode");
        Assert.Equal(component.Maximum, component.Earned);
        Assert.Equal(ScoreComponentStatus.Matched, component.Status);
    }

    [Fact]
    public void Score_WorkModeHybrid_WhenRemotePreferred_GetsPartialCredit()
    {
        var scorer = CreateScorer();
        var result = scorer.Score(CreateAnalysis(workMode: WorkMode.Hybrid), CreateProfile());

        var component = Assert.Single(result.Components, c => c.Name == "Work Mode");
        Assert.Equal(ScoreComponentStatus.Partial, component.Status);
        Assert.True(component.Earned > 0m && component.Earned < component.Maximum);
    }

    [Fact]
    public void Score_WorkModeOnsite_WhenRemotePreferred_GetsLowerButNonZeroCredit()
    {
        var scorer = CreateScorer();
        var result = scorer.Score(CreateAnalysis(workMode: WorkMode.Onsite), CreateProfile());

        var component = Assert.Single(result.Components, c => c.Name == "Work Mode");
        Assert.Equal(ScoreComponentStatus.Partial, component.Status);
        Assert.True(component.Earned > 0m);
        Assert.True(result.IsEligible, "Onsite não deveria tornar a vaga inelegível.");
    }

    [Fact]
    public void Score_WorkModeUnknown_IsNeutral()
    {
        var scorer = CreateScorer();
        var result = scorer.Score(CreateAnalysis(workMode: WorkMode.Unknown), CreateProfile());

        var component = Assert.Single(result.Components, c => c.Name == "Work Mode");
        Assert.Equal(ScoreComponentStatus.Unknown, component.Status);
    }

    [Fact]
    public void Score_WorkModeOnsite_WhenProfileHasNoRemotePreference_GetsFullCredit()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile() with { Preferences = new CandidatePreferences { RemotePreferred = false } };
        var result = scorer.Score(CreateAnalysis(workMode: WorkMode.Onsite), profile);

        var component = Assert.Single(result.Components, c => c.Name == "Work Mode");
        Assert.Equal(ScoreComponentStatus.Matched, component.Status);
        Assert.Equal(component.Maximum, component.Earned);
    }

    // ---------- Unknown não pune (renormalização) ----------

    [Fact]
    public void Score_UnknownSeniority_IsExcludedFromDenominator_NotZeroed()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile();

        var withSeniority = scorer.Score(CreateAnalysis(seniority: JobSeniority.Mid), profile);
        var withoutSeniority = scorer.Score(CreateAnalysis(seniority: JobSeniority.Unknown), profile);

        var seniorityComponent = Assert.Single(withoutSeniority.Components, c => c.Name == "Seniority");
        Assert.Equal(ScoreComponentStatus.Unknown, seniorityComponent.Status);
        Assert.Equal(0m, seniorityComponent.Earned);

        // O peso de Seniority (15) deve sair do denominador, não ser contado como 0/15.
        Assert.Equal(withSeniority.MaximumKnown - 15m, withoutSeniority.MaximumKnown);
    }

    // ---------- Non-job ----------

    [Fact]
    public void Score_NonJobOpportunity_HasZeroScoreAndIsIneligible()
    {
        var scorer = CreateScorer();
        var analysis = CreateAnalysis(isJobOpportunity: false, brazilEligibility: BrazilEligibility.Yes, seniority: JobSeniority.Mid);

        var result = scorer.Score(analysis, CreateProfile());

        Assert.Equal(0, result.Score);
        Assert.False(result.IsEligible);
    }

    // ---------- Aliases (integração via scorer) ----------

    [Fact]
    public void Score_RequiredSkill_MatchesProfileViaAlias()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile() with
        {
            Skills = new CandidateSkills { Strong = ["Postgres", "K8s", "dotnet"] },
        };
        var analysis = CreateAnalysis(requiredSkills: ["PostgreSQL", "Kubernetes", ".NET Core"]);

        var result = scorer.Score(analysis, profile);

        Assert.Empty(result.MissingRequiredSkills);
        Assert.Equal(3, result.MatchedRequiredSkills.Count);
    }

    [Fact]
    public void Score_RequiredSkill_CPlusPlusNeverMatchesCSharp()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile() with { Skills = new CandidateSkills { Strong = ["C#"] } };
        var analysis = CreateAnalysis(requiredSkills: ["C++"]);

        var result = scorer.Score(analysis, profile);

        Assert.Contains("C++", result.MissingRequiredSkills);
        Assert.Empty(result.MatchedRequiredSkills);
    }

    // ---------- Preferred vazio ----------

    [Fact]
    public void Score_EmptyPreferredSkills_DoesNotPenalize()
    {
        var scorer = CreateScorer();
        var result = scorer.Score(CreateAnalysis(preferredSkills: []), CreateProfile());

        var component = Assert.Single(result.Components, c => c.Name == "Preferred Skills");
        Assert.Equal(ScoreComponentStatus.NotApplicable, component.Status);
        Assert.Equal(0m, component.Earned);
        Assert.Equal(5m, component.Maximum); // peso configurado continua exposto, mas fica fora do denominador (ver EarnedKnown/MaximumKnown).
    }

    [Fact]
    public void Score_EmptyRequiredSkills_IsNotApplicable()
    {
        var scorer = CreateScorer();
        var result = scorer.Score(CreateAnalysis(requiredSkills: []), CreateProfile());

        var component = Assert.Single(result.Components, c => c.Name == "Required Skills");
        Assert.Equal(ScoreComponentStatus.NotApplicable, component.Status);
    }

    // ---------- Breakdown soma corretamente ----------

    [Fact]
    public void Score_Breakdown_EarnedAndMaximumKnown_MatchSumOfApplicableComponents()
    {
        var scorer = CreateScorer();
        var result = scorer.Score(CreateAnalysis(), CreateProfile());

        var expectedEarnedKnown = result.Components
            .Where(c => c.Status is not (ScoreComponentStatus.Unknown or ScoreComponentStatus.NotApplicable))
            .Sum(c => c.Earned);
        var expectedMaximumKnown = result.Components
            .Where(c => c.Status is not (ScoreComponentStatus.Unknown or ScoreComponentStatus.NotApplicable))
            .Sum(c => c.Maximum);

        Assert.Equal(expectedEarnedKnown, result.EarnedKnown);
        Assert.Equal(expectedMaximumKnown, result.MaximumKnown);
    }

    [Fact]
    public void Score_FinalScore_MatchesRenormalizationFormula_WithoutPenalty()
    {
        var scorer = CreateScorer();
        var analysis = CreateAnalysis(primaryStack: null); // remove o componente de stack (maior fonte de penalidade) para isolar a fórmula
        var result = scorer.Score(analysis, CreateProfile());

        var expectedNormalized = result.MaximumKnown == 0m ? 0m : result.EarnedKnown / result.MaximumKnown * 100m;
        var expectedScore = (int)Math.Round(Math.Clamp(expectedNormalized, 0m, 100m), MidpointRounding.AwayFromZero);

        Assert.Equal(expectedScore, result.Score);
    }

    [Fact]
    public void Score_FinalScore_MatchesRenormalizationFormula_WithPenalty()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile();
        var analysis = CreateAnalysis(primaryStack: "Java", requiredSkills: ["Java"]);

        var result = scorer.Score(analysis, profile);

        var expectedNormalized = result.MaximumKnown == 0m ? 0m : result.EarnedKnown / result.MaximumKnown * 100m;
        expectedNormalized -= new ScoringOptions().IncompatibleStackPenalty;
        var expectedScore = (int)Math.Round(Math.Clamp(expectedNormalized, 0m, 100m), MidpointRounding.AwayFromZero);

        Assert.Equal(expectedScore, result.Score);
    }

    // ---------- PotentialMismatches não altera score ----------

    [Fact]
    public void Score_PotentialMismatches_NeverAffectsScore()
    {
        var scorer = CreateScorer();
        var profile = CreateProfile();

        var a = CreateAnalysis(potentialMismatches: ["Texto A completamente diferente."]);
        var b = CreateAnalysis(potentialMismatches: ["Outro texto B, tamanho e conteúdo diferentes, várias frases."]);

        var resultA = scorer.Score(a, profile);
        var resultB = scorer.Score(b, profile);

        Assert.Equal(resultA.Score, resultB.Score);
        Assert.Equal(resultA.EarnedKnown, resultB.EarnedKnown);
        Assert.Equal(resultA.MaximumKnown, resultB.MaximumKnown);
    }

    // ---------- Clamp ----------

    [Fact]
    public void Score_NeverGoesBelowZero_EvenWithPenalty()
    {
        var scorer = CreateScorer();
        var profile = new CandidateProfile
        {
            Target = new CandidateTarget { Roles = ["Data Scientist"], Seniorities = [CandidateSeniority.Intern] },
            Experience = new CandidateExperience { Years = 0 },
            Skills = new CandidateSkills(),
            Preferences = new CandidatePreferences { RemotePreferred = true },
        };
        var analysis = CreateAnalysis(
            role: "Senior Java Architect",
            seniority: JobSeniority.Lead,
            primaryStack: "Java",
            requiredSkills: ["Java", "Spring Boot", "Kafka"],
            minimumYearsExperience: 10,
            workMode: WorkMode.Onsite,
            brazilEligibility: BrazilEligibility.No);

        var result = scorer.Score(analysis, profile);

        Assert.True(result.Score >= 0);
        Assert.False(result.IsEligible);
    }

    [Fact]
    public void Score_NullArguments_Throw()
    {
        var scorer = CreateScorer();

        Assert.Throws<ArgumentNullException>(() => scorer.Score(null!, CreateProfile()));
        Assert.Throws<ArgumentNullException>(() => scorer.Score(CreateAnalysis(), null!));
    }
}
