using Microsoft.Extensions.Options;

namespace JobFinder.Application.Scoring;

/// <summary>
/// Valida <see cref="ScoringOptions"/> de forma fail-fast: pesos negativos, soma de pesos
/// diferente de 100, frações fora de [0,1] ou penalidade fora de [0,100] impedem a aplicação
/// de subir com uma configuração de scoring inconsistente.
/// </summary>
public sealed class ScoringOptionsValidator : IValidateOptions<ScoringOptions>
{
    public ValidateOptionsResult Validate(string? name, ScoringOptions options)
    {
        List<string> errors = [];

        ValidateWeights(options, errors);
        ValidatePenalty(options, errors);
        ValidateFractions(options, errors);

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    private static void ValidateWeights(ScoringOptions options, List<string> errors)
    {
        (string Name, decimal Value)[] weights =
        [
            (nameof(options.RoleWeight), options.RoleWeight),
            (nameof(options.PrimaryStackWeight), options.PrimaryStackWeight),
            (nameof(options.SeniorityWeight), options.SeniorityWeight),
            (nameof(options.ExperienceWeight), options.ExperienceWeight),
            (nameof(options.RequiredSkillsWeight), options.RequiredSkillsWeight),
            (nameof(options.PreferredSkillsWeight), options.PreferredSkillsWeight),
            (nameof(options.BrazilEligibilityWeight), options.BrazilEligibilityWeight),
            (nameof(options.WorkModeWeight), options.WorkModeWeight),
        ];

        foreach (var (name, value) in weights)
        {
            if (value < 0)
            {
                errors.Add($"{name} deve ser maior ou igual a zero (valor atual: {value}).");
            }
        }

        var sum = weights.Sum(w => w.Value);
        if (sum != 100m)
        {
            errors.Add($"A soma dos pesos dos componentes deve ser 100, mas é {sum}.");
        }
    }

    private static void ValidatePenalty(ScoringOptions options, List<string> errors)
    {
        if (options.IncompatibleStackPenalty is < 0m or > 100m)
        {
            errors.Add($"{nameof(options.IncompatibleStackPenalty)} deve estar entre 0 e 100 (valor atual: {options.IncompatibleStackPenalty}).");
        }
    }

    private static void ValidateFractions(ScoringOptions options, List<string> errors)
    {
        (string Name, decimal Value)[] fractions =
        [
            (nameof(options.RequiredSkillStrongFraction), options.RequiredSkillStrongFraction),
            (nameof(options.RequiredSkillExperiencedFraction), options.RequiredSkillExperiencedFraction),
            (nameof(options.RequiredSkillFamiliarFraction), options.RequiredSkillFamiliarFraction),
            (nameof(options.PreferredSkillStrongFraction), options.PreferredSkillStrongFraction),
            (nameof(options.PreferredSkillExperiencedFraction), options.PreferredSkillExperiencedFraction),
            (nameof(options.PreferredSkillFamiliarFraction), options.PreferredSkillFamiliarFraction),
            (nameof(options.StackStrongFraction), options.StackStrongFraction),
            (nameof(options.StackExperiencedFraction), options.StackExperiencedFraction),
            (nameof(options.StackFamiliarFraction), options.StackFamiliarFraction),
            (nameof(options.SeniorityExactMatchFraction), options.SeniorityExactMatchFraction),
            (nameof(options.SeniorityOneLevelFraction), options.SeniorityOneLevelFraction),
            (nameof(options.SeniorityTwoLevelsFraction), options.SeniorityTwoLevelsFraction),
            (nameof(options.ExperienceMeetsRequirementFraction), options.ExperienceMeetsRequirementFraction),
            (nameof(options.ExperienceShortfallUpToOneYearFraction), options.ExperienceShortfallUpToOneYearFraction),
            (nameof(options.ExperienceShortfallUpToTwoYearsFraction), options.ExperienceShortfallUpToTwoYearsFraction),
            (nameof(options.WorkModeRemoteFraction), options.WorkModeRemoteFraction),
            (nameof(options.WorkModeHybridFraction), options.WorkModeHybridFraction),
            (nameof(options.WorkModeOnsiteFraction), options.WorkModeOnsiteFraction),
        ];

        foreach (var (name, value) in fractions)
        {
            if (value is < 0m or > 1m)
            {
                errors.Add($"{name} deve estar entre 0 e 1 (valor atual: {value}).");
            }
        }
    }
}
