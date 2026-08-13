namespace JobFinder.Application.Scoring;

/// <summary>
/// Pesos e frações usados pelo <see cref="JobOpportunityScorer"/>. Fortemente tipado com
/// defaults claros (baseline documentado na Fase 5) — não precisa vir de appsettings.json,
/// mas pode ser sobrescrito via Options Pattern se necessário no futuro.
///
/// Validado por <see cref="ScoringOptionsValidator"/>: os 8 pesos abaixo devem somar 100.
/// </summary>
public sealed class ScoringOptions
{
    public const string SectionName = "Scoring";

    // Pesos por componente (devem somar 100 — ver ScoringOptionsValidator).
    public decimal RoleWeight { get; init; } = 15m;

    public decimal PrimaryStackWeight { get; init; } = 20m;

    public decimal SeniorityWeight { get; init; } = 15m;

    public decimal ExperienceWeight { get; init; } = 10m;

    public decimal RequiredSkillsWeight { get; init; } = 20m;

    public decimal PreferredSkillsWeight { get; init; } = 5m;

    public decimal BrazilEligibilityWeight { get; init; } = 10m;

    public decimal WorkModeWeight { get; init; } = 5m;

    /// <summary>Penalidade global (pontos) aplicada quando a stack principal da vaga é conhecida e não corresponde a nenhuma skill do perfil.</summary>
    public decimal IncompatibleStackPenalty { get; init; } = 15m;

    // Frações de correspondência de required skills, por nível de confiança do perfil.
    public decimal RequiredSkillStrongFraction { get; init; } = 1.00m;

    public decimal RequiredSkillExperiencedFraction { get; init; } = 0.85m;

    public decimal RequiredSkillFamiliarFraction { get; init; } = 0.60m;

    // Frações de correspondência de preferred skills, por nível de confiança do perfil.
    public decimal PreferredSkillStrongFraction { get; init; } = 1.00m;

    public decimal PreferredSkillExperiencedFraction { get; init; } = 1.00m;

    public decimal PreferredSkillFamiliarFraction { get; init; } = 0.75m;

    // Frações de correspondência de stack principal, reaproveitando os mesmos níveis de confiança.
    public decimal StackStrongFraction { get; init; } = 1.00m;

    public decimal StackExperiencedFraction { get; init; } = 0.85m;

    public decimal StackFamiliarFraction { get; init; } = 0.60m;

    // Frações de distância de senioridade (0 = match exato).
    public decimal SeniorityExactMatchFraction { get; init; } = 1.00m;

    public decimal SeniorityOneLevelFraction { get; init; } = 0.60m;

    public decimal SeniorityTwoLevelsFraction { get; init; } = 0.30m;

    // Frações de experiência, conforme o quanto falta para atingir o mínimo exigido.
    public decimal ExperienceMeetsRequirementFraction { get; init; } = 1.00m;

    public decimal ExperienceShortfallUpToOneYearFraction { get; init; } = 0.70m;

    public decimal ExperienceShortfallUpToTwoYearsFraction { get; init; } = 0.40m;

    // Frações de modalidade de trabalho, usadas apenas quando o perfil prefere remoto.
    public decimal WorkModeRemoteFraction { get; init; } = 1.00m;

    public decimal WorkModeHybridFraction { get; init; } = 0.60m;

    public decimal WorkModeOnsiteFraction { get; init; } = 0.20m;
}
