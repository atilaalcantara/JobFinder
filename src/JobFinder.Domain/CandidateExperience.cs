namespace JobFinder.Domain;

/// <summary>
/// Experiência profissional do candidato. <see cref="Years"/> usa <see cref="decimal"/>
/// para suportar valores fracionários (ex: 2.5) sem os problemas de arredondamento de
/// ponto flutuante binário.
/// </summary>
public sealed record CandidateExperience
{
    public required decimal Years { get; init; }
}
