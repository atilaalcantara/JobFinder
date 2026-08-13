namespace JobFinder.Domain;

/// <summary>
/// Resultado do scoring determinístico de uma <see cref="JobOpportunityAnalysis"/> em
/// relação a um <see cref="CandidateProfile"/>. Calculado inteiramente em C#, sem envolvimento
/// da IA — ver JobFinder.Application/Scoring/JobOpportunityScorer.
/// </summary>
public sealed record JobOpportunityScore
{
    /// <summary>Score final normalizado (0-100), já com penalidades aplicadas e arredondado.</summary>
    public required int Score { get; init; }

    /// <summary>
    /// Elegibilidade "dura" — independente do score numérico. <see langword="false"/> quando a
    /// oportunidade não é uma vaga real ou quando há uma exclusão explícita e confirmada
    /// (ex: país de residência incompatível).
    /// </summary>
    public required bool IsEligible { get; init; }

    /// <summary>Breakdown completo, um item por componente avaliado, com o peso configurado original.</summary>
    public required IReadOnlyList<ScoreComponent> Components { get; init; }

    /// <summary>Soma de <see cref="ScoreComponent.Earned"/> apenas dos componentes conhecidos/aplicáveis, antes da renormalização.</summary>
    public required decimal EarnedKnown { get; init; }

    /// <summary>Soma de <see cref="ScoreComponent.Maximum"/> apenas dos componentes conhecidos/aplicáveis, antes da renormalização.</summary>
    public required decimal MaximumKnown { get; init; }

    public IReadOnlyList<string> MatchedRequiredSkills { get; init; } = [];

    public IReadOnlyList<string> MissingRequiredSkills { get; init; } = [];

    public IReadOnlyList<string> MatchedPreferredSkills { get; init; } = [];

    public IReadOnlyList<string> MissingPreferredSkills { get; init; } = [];

    /// <summary>Avisos factuais (ex: penalidade de stack incompatível aplicada). Nunca contém score/percentual.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
