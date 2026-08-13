namespace JobFinder.Domain;

/// <summary>
/// Skills do candidato, organizadas em três níveis de confiança/experiência
/// (a ordem representa confiança: strong > experienced > familiar). Sem pesos ou
/// score nesta fase — isso é responsabilidade de uma etapa futura de matching.
/// </summary>
public sealed record CandidateSkills
{
    public IReadOnlyList<string> Strong { get; init; } = [];

    public IReadOnlyList<string> Experienced { get; init; } = [];

    public IReadOnlyList<string> Familiar { get; init; } = [];
}
