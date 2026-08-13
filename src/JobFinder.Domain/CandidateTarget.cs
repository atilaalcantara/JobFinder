namespace JobFinder.Domain;

/// <summary>Cargos-alvo e níveis de senioridade aceitáveis para o candidato.</summary>
public sealed record CandidateTarget
{
    /// <summary>Cargos-alvo, na forma legível original (sem alias/normalização semântica).</summary>
    public required IReadOnlyList<string> Roles { get; init; }

    public required IReadOnlyList<CandidateSeniority> Seniorities { get; init; }
}
