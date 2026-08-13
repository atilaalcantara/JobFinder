using System.Globalization;
using JobFinder.Domain;
using Microsoft.Extensions.Options;

namespace JobFinder.Application.Scoring;

/// <summary>
/// Implementação padrão de <see cref="IJobOpportunityScorer"/>.
///
/// Fórmula: cada componente ganha pontos (0..peso máximo) com base em evidência estruturada
/// (nunca <see cref="JobOpportunityAnalysis.PotentialMismatches"/>, que é texto livre da IA).
/// Componentes sem evidência (<see cref="ScoreComponentStatus.Unknown"/>) ou sem requisito
/// aplicável (<see cref="ScoreComponentStatus.NotApplicable"/>) saem do denominador — o score
/// é renormalizado apenas sobre os componentes conhecidos/aplicáveis, para que "não sei" nunca
/// vire prêmio nem punição. Depois da renormalização, uma penalidade fixa é subtraída se a
/// stack principal for conhecida e claramente incompatível com o perfil. O resultado final é
/// arredondado (<see cref="MidpointRounding.AwayFromZero"/>) e limitado a 0..100.
/// </summary>
public sealed class JobOpportunityScorer(IOptions<ScoringOptions> options) : IJobOpportunityScorer
{
    private enum SkillTier { Strong, Experienced, Familiar, None }

    public JobOpportunityScore Score(JobOpportunityAnalysis analysis, CandidateProfile profile)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(profile);

        if (!analysis.IsJobOpportunity)
        {
            return new JobOpportunityScore
            {
                Score = 0,
                IsEligible = false,
                Components = [],
                EarnedKnown = 0m,
                MaximumKnown = 0m,
                Warnings = ["O conteúdo não foi classificado como uma oportunidade de vaga."],
            };
        }

        var o = options.Value;
        var warnings = new List<string>();

        var roleComponent = ScoreRole(analysis, profile, o);
        var (stackComponent, stackIncompatible) = ScoreStack(analysis, profile, o);
        var seniorityComponent = ScoreSeniority(analysis, profile, o);
        var experienceComponent = ScoreExperience(analysis, profile, o);
        var (requiredComponent, matchedRequired, missingRequired) = ScoreRequiredSkills(analysis, profile, o);
        var (preferredComponent, matchedPreferred, missingPreferred) = ScorePreferredSkills(analysis, profile, o);
        var (brazilComponent, brazilIneligible) = ScoreBrazilEligibility(analysis, o);
        var workModeComponent = ScoreWorkMode(analysis, profile, o);

        List<ScoreComponent> components =
        [
            roleComponent, stackComponent, seniorityComponent, experienceComponent,
            requiredComponent, preferredComponent, brazilComponent, workModeComponent,
        ];

        if (stackIncompatible)
        {
            warnings.Add(
                $"Stack principal da vaga ('{analysis.PrimaryStack}') não corresponde a nenhuma skill do perfil " +
                $"— penalidade de {o.IncompatibleStackPenalty.ToString(CultureInfo.InvariantCulture)} pontos aplicada.");
        }

        var knownComponents = components.Where(IsKnown).ToList();
        var earnedKnown = knownComponents.Sum(c => c.Earned);
        var maximumKnown = knownComponents.Sum(c => c.Maximum);

        if (maximumKnown == 0m)
        {
            warnings.Add("Nenhum componente pôde ser avaliado com evidência suficiente na vaga.");
        }

        var normalized = maximumKnown == 0m ? 0m : earnedKnown / maximumKnown * 100m;

        if (stackIncompatible)
        {
            normalized -= o.IncompatibleStackPenalty;
        }

        normalized = Math.Clamp(normalized, 0m, 100m);
        var finalScore = (int)Math.Round(normalized, MidpointRounding.AwayFromZero);

        return new JobOpportunityScore
        {
            Score = finalScore,
            IsEligible = !brazilIneligible,
            Components = components,
            EarnedKnown = earnedKnown,
            MaximumKnown = maximumKnown,
            MatchedRequiredSkills = matchedRequired,
            MissingRequiredSkills = missingRequired,
            MatchedPreferredSkills = matchedPreferred,
            MissingPreferredSkills = missingPreferred,
            Warnings = warnings,
        };
    }

    private static bool IsKnown(ScoreComponent component) =>
        component.Status is not (ScoreComponentStatus.Unknown or ScoreComponentStatus.NotApplicable);

    private static ScoreComponent ScoreRole(JobOpportunityAnalysis analysis, CandidateProfile profile, ScoringOptions o)
    {
        const string name = "Role";

        if (string.IsNullOrWhiteSpace(analysis.Role))
        {
            return new ScoreComponent
            {
                Name = name,
                Earned = 0m,
                Maximum = o.RoleWeight,
                Status = ScoreComponentStatus.Unknown,
                Explanation = "A vaga não informa um cargo claro.",
            };
        }

        var similarity = RoleMatcher.BestSimilarity(analysis.Role, profile.Target.Roles);
        var earned = Round(o.RoleWeight * similarity);
        var status = similarity >= 0.999m
            ? ScoreComponentStatus.Matched
            : similarity > 0m ? ScoreComponentStatus.Partial : ScoreComponentStatus.Missing;

        var explanation = status switch
        {
            ScoreComponentStatus.Matched => $"Cargo da vaga ('{analysis.Role}') corresponde a um cargo-alvo do perfil.",
            ScoreComponentStatus.Partial => $"Cargo da vaga ('{analysis.Role}') tem correspondência parcial com os cargos-alvo do perfil.",
            _ => $"Cargo da vaga ('{analysis.Role}') não corresponde a nenhum cargo-alvo do perfil.",
        };

        return new ScoreComponent { Name = name, Earned = earned, Maximum = o.RoleWeight, Status = status, Explanation = explanation };
    }

    private static (ScoreComponent Component, bool Incompatible) ScoreStack(
        JobOpportunityAnalysis analysis, CandidateProfile profile, ScoringOptions o)
    {
        const string name = "Primary Stack";

        if (string.IsNullOrWhiteSpace(analysis.PrimaryStack))
        {
            return (new ScoreComponent
            {
                Name = name,
                Earned = 0m,
                Maximum = o.PrimaryStackWeight,
                Status = ScoreComponentStatus.Unknown,
                Explanation = "A vaga não informa uma stack principal clara.",
            }, false);
        }

        var family = StackFamilyNormalizer.ToFamily(analysis.PrimaryStack);
        var tier = FindStackTier(family, profile.Skills);
        var fraction = TierFraction(tier, o.StackStrongFraction, o.StackExperiencedFraction, o.StackFamiliarFraction);
        var earned = Round(o.PrimaryStackWeight * fraction);
        var incompatible = tier == SkillTier.None;
        var status = incompatible
            ? ScoreComponentStatus.Incompatible
            : tier == SkillTier.Strong ? ScoreComponentStatus.Matched : ScoreComponentStatus.Partial;

        var explanation = incompatible
            ? $"Stack principal da vaga ('{analysis.PrimaryStack}') não corresponde a nenhuma skill do perfil."
            : $"Stack principal da vaga ('{analysis.PrimaryStack}') corresponde a skills do perfil (nível: {tier}).";

        return (new ScoreComponent { Name = name, Earned = earned, Maximum = o.PrimaryStackWeight, Status = status, Explanation = explanation }, incompatible);
    }

    private static ScoreComponent ScoreSeniority(JobOpportunityAnalysis analysis, CandidateProfile profile, ScoringOptions o)
    {
        const string name = "Seniority";

        if (analysis.Seniority == JobSeniority.Unknown)
        {
            return new ScoreComponent
            {
                Name = name,
                Earned = 0m,
                Maximum = o.SeniorityWeight,
                Status = ScoreComponentStatus.Unknown,
                Explanation = "A vaga não informa um nível de senioridade.",
            };
        }

        var distance = SeniorityMatcher.Distance(analysis.Seniority, profile.Target.Seniorities);
        var fraction = distance switch
        {
            0 => o.SeniorityExactMatchFraction,
            1 => o.SeniorityOneLevelFraction,
            2 => o.SeniorityTwoLevelsFraction,
            _ => 0m,
        };

        var earned = Round(o.SeniorityWeight * fraction);
        var status = distance == 0 ? ScoreComponentStatus.Matched : fraction > 0m ? ScoreComponentStatus.Partial : ScoreComponentStatus.Missing;
        var targets = string.Join(", ", profile.Target.Seniorities);
        var explanation = $"Senioridade da vaga ({analysis.Seniority}) comparada ao(s) nível(is)-alvo do perfil ({targets}) — distância {distance}.";

        return new ScoreComponent { Name = name, Earned = earned, Maximum = o.SeniorityWeight, Status = status, Explanation = explanation };
    }

    private static ScoreComponent ScoreExperience(JobOpportunityAnalysis analysis, CandidateProfile profile, ScoringOptions o)
    {
        const string name = "Experience";

        if (analysis.MinimumYearsExperience is not { } required)
        {
            return new ScoreComponent
            {
                Name = name,
                Earned = 0m,
                Maximum = o.ExperienceWeight,
                Status = ScoreComponentStatus.Unknown,
                Explanation = "A vaga não informa um mínimo de anos de experiência.",
            };
        }

        var candidateYears = profile.Experience.Years;
        decimal fraction;
        ScoreComponentStatus status;
        string explanation;

        if (candidateYears >= required)
        {
            fraction = o.ExperienceMeetsRequirementFraction;
            status = ScoreComponentStatus.Matched;
            explanation = $"Perfil tem {Format(candidateYears)} anos, atendendo ao mínimo de {Format(required)} exigido pela vaga.";
        }
        else
        {
            var shortfall = required - candidateYears;
            if (shortfall <= 1m)
            {
                fraction = o.ExperienceShortfallUpToOneYearFraction;
                status = ScoreComponentStatus.Partial;
            }
            else if (shortfall <= 2m)
            {
                fraction = o.ExperienceShortfallUpToTwoYearsFraction;
                status = ScoreComponentStatus.Partial;
            }
            else
            {
                fraction = 0m;
                status = ScoreComponentStatus.Missing;
            }

            explanation = $"Perfil tem {Format(candidateYears)} anos; vaga exige {Format(required)} (faltam {Format(shortfall)}).";
        }

        var earned = Round(o.ExperienceWeight * fraction);
        return new ScoreComponent { Name = name, Earned = earned, Maximum = o.ExperienceWeight, Status = status, Explanation = explanation };
    }

    private static (ScoreComponent Component, IReadOnlyList<string> Matched, IReadOnlyList<string> Missing) ScoreRequiredSkills(
        JobOpportunityAnalysis analysis, CandidateProfile profile, ScoringOptions o)
    {
        const string name = "Required Skills";

        if (analysis.RequiredSkills.Count == 0)
        {
            return (new ScoreComponent
            {
                Name = name,
                Earned = 0m,
                Maximum = o.RequiredSkillsWeight,
                Status = ScoreComponentStatus.NotApplicable,
                Explanation = "A vaga não lista requisitos técnicos obrigatórios.",
            }, [], []);
        }

        List<string> matched = [];
        List<string> missing = [];
        var totalFraction = 0m;

        foreach (var skill in analysis.RequiredSkills)
        {
            var tier = FindSkillTier(skill, profile.Skills);
            totalFraction += TierFraction(tier, o.RequiredSkillStrongFraction, o.RequiredSkillExperiencedFraction, o.RequiredSkillFamiliarFraction);

            (tier == SkillTier.None ? missing : matched).Add(skill);
        }

        var average = totalFraction / analysis.RequiredSkills.Count;
        var earned = Round(o.RequiredSkillsWeight * average);
        var status = missing.Count == 0
            ? ScoreComponentStatus.Matched
            : matched.Count > 0 ? ScoreComponentStatus.Partial : ScoreComponentStatus.Missing;
        var explanation = $"{matched.Count}/{analysis.RequiredSkills.Count} requisitos obrigatórios encontrados no perfil.";

        return (new ScoreComponent { Name = name, Earned = earned, Maximum = o.RequiredSkillsWeight, Status = status, Explanation = explanation }, matched, missing);
    }

    private static (ScoreComponent Component, IReadOnlyList<string> Matched, IReadOnlyList<string> Missing) ScorePreferredSkills(
        JobOpportunityAnalysis analysis, CandidateProfile profile, ScoringOptions o)
    {
        const string name = "Preferred Skills";

        if (analysis.PreferredSkills.Count == 0)
        {
            return (new ScoreComponent
            {
                Name = name,
                Earned = 0m,
                Maximum = o.PreferredSkillsWeight,
                Status = ScoreComponentStatus.NotApplicable,
                Explanation = "A vaga não lista skills desejáveis/diferenciais.",
            }, [], []);
        }

        List<string> matched = [];
        List<string> missing = [];
        var totalFraction = 0m;

        foreach (var skill in analysis.PreferredSkills)
        {
            var tier = FindSkillTier(skill, profile.Skills);
            totalFraction += TierFraction(tier, o.PreferredSkillStrongFraction, o.PreferredSkillExperiencedFraction, o.PreferredSkillFamiliarFraction);

            (tier == SkillTier.None ? missing : matched).Add(skill);
        }

        var average = totalFraction / analysis.PreferredSkills.Count;
        var earned = Round(o.PreferredSkillsWeight * average);
        var status = missing.Count == 0
            ? ScoreComponentStatus.Matched
            : matched.Count > 0 ? ScoreComponentStatus.Partial : ScoreComponentStatus.Missing;
        var explanation = $"{matched.Count}/{analysis.PreferredSkills.Count} skills desejáveis encontradas no perfil.";

        return (new ScoreComponent { Name = name, Earned = earned, Maximum = o.PreferredSkillsWeight, Status = status, Explanation = explanation }, matched, missing);
    }

    private static (ScoreComponent Component, bool Ineligible) ScoreBrazilEligibility(JobOpportunityAnalysis analysis, ScoringOptions o)
    {
        const string name = "Brazil Eligibility";

        return analysis.BrazilEligibility switch
        {
            BrazilEligibility.Unknown => (new ScoreComponent
            {
                Name = name,
                Earned = 0m,
                Maximum = o.BrazilEligibilityWeight,
                Status = ScoreComponentStatus.Unknown,
                Explanation = "A vaga não informa explicitamente se aceita candidatos baseados no Brasil.",
            }, false),

            BrazilEligibility.Yes => (new ScoreComponent
            {
                Name = name,
                Earned = o.BrazilEligibilityWeight,
                Maximum = o.BrazilEligibilityWeight,
                Status = ScoreComponentStatus.Matched,
                Explanation = "A vaga aceita explicitamente candidatos baseados no Brasil.",
            }, false),

            BrazilEligibility.No => (new ScoreComponent
            {
                Name = name,
                Earned = 0m,
                Maximum = o.BrazilEligibilityWeight,
                Status = ScoreComponentStatus.Incompatible,
                Explanation = "A vaga exclui explicitamente candidatos baseados no Brasil.",
            }, true),

            _ => throw new ArgumentOutOfRangeException(nameof(analysis), analysis.BrazilEligibility, "Valor de BrazilEligibility não reconhecido."),
        };
    }

    private static ScoreComponent ScoreWorkMode(JobOpportunityAnalysis analysis, CandidateProfile profile, ScoringOptions o)
    {
        const string name = "Work Mode";

        if (analysis.WorkMode == WorkMode.Unknown)
        {
            return new ScoreComponent
            {
                Name = name,
                Earned = 0m,
                Maximum = o.WorkModeWeight,
                Status = ScoreComponentStatus.Unknown,
                Explanation = "A vaga não informa a modalidade de trabalho.",
            };
        }

        if (!profile.Preferences.RemotePreferred)
        {
            // Perfil não declara preferência por remoto: qualquer modalidade informada é aceitável.
            return new ScoreComponent
            {
                Name = name,
                Earned = o.WorkModeWeight,
                Maximum = o.WorkModeWeight,
                Status = ScoreComponentStatus.Matched,
                Explanation = $"Perfil não exige modalidade remota; vaga informa '{analysis.WorkMode}'.",
            };
        }

        var fraction = analysis.WorkMode switch
        {
            WorkMode.Remote => o.WorkModeRemoteFraction,
            WorkMode.Hybrid => o.WorkModeHybridFraction,
            WorkMode.Onsite => o.WorkModeOnsiteFraction,
            _ => 0m,
        };

        var earned = Round(o.WorkModeWeight * fraction);
        var status = analysis.WorkMode == WorkMode.Remote ? ScoreComponentStatus.Matched : ScoreComponentStatus.Partial;
        var explanation = $"Perfil prefere modalidade remota; vaga é '{analysis.WorkMode}'.";

        return new ScoreComponent { Name = name, Earned = earned, Maximum = o.WorkModeWeight, Status = status, Explanation = explanation };
    }

    private static SkillTier FindSkillTier(string skill, CandidateSkills skills)
    {
        if (skills.Strong.Any(s => SkillNormalizer.AreEquivalent(s, skill)))
        {
            return SkillTier.Strong;
        }

        if (skills.Experienced.Any(s => SkillNormalizer.AreEquivalent(s, skill)))
        {
            return SkillTier.Experienced;
        }

        return skills.Familiar.Any(s => SkillNormalizer.AreEquivalent(s, skill)) ? SkillTier.Familiar : SkillTier.None;
    }

    private static SkillTier FindStackTier(string family, CandidateSkills skills)
    {
        if (skills.Strong.Any(s => StackFamilyNormalizer.AreSameFamily(s, family)))
        {
            return SkillTier.Strong;
        }

        if (skills.Experienced.Any(s => StackFamilyNormalizer.AreSameFamily(s, family)))
        {
            return SkillTier.Experienced;
        }

        return skills.Familiar.Any(s => StackFamilyNormalizer.AreSameFamily(s, family)) ? SkillTier.Familiar : SkillTier.None;
    }

    private static decimal TierFraction(SkillTier tier, decimal strong, decimal experienced, decimal familiar) => tier switch
    {
        SkillTier.Strong => strong,
        SkillTier.Experienced => experienced,
        SkillTier.Familiar => familiar,
        _ => 0m,
    };

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string Format(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}
