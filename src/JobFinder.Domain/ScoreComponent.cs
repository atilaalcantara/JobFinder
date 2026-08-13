namespace JobFinder.Domain;

/// <summary>
/// Um componente individual do score de compatibilidade (ex: "Primary Stack", "Seniority"),
/// com pontuação e explicação construídas deterministicamente em C# — nunca pela IA.
/// </summary>
public sealed record ScoreComponent
{
    public required string Name { get; init; }

    /// <summary>Pontos ganhos neste componente, já após aplicar as frações/tiers configurados.</summary>
    public required decimal Earned { get; init; }

    /// <summary>Peso máximo configurado para este componente (ver ScoringOptions), independente de ter entrado ou não na renormalização.</summary>
    public required decimal Maximum { get; init; }

    public required ScoreComponentStatus Status { get; init; }

    /// <summary>Explicação factual curta, construída em C#, sem envolvimento da IA.</summary>
    public required string Explanation { get; init; }
}
