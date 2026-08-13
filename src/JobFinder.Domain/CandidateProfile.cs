namespace JobFinder.Domain;

/// <summary>
/// Perfil profissional do candidato, editado manualmente em <c>config/profile.json</c> e
/// usado futuramente pelo matching/análise de oportunidades. Modelo puro de domínio —
/// sem qualquer detalhe de JSON/filesystem (isso vive em JobFinder.Application/Infrastructure).
/// </summary>
public sealed record CandidateProfile
{
    public required CandidateTarget Target { get; init; }

    public required CandidateExperience Experience { get; init; }

    public CandidateSkills Skills { get; init; } = new();

    public CandidatePreferences Preferences { get; init; } = new();
}
