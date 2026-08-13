namespace JobFinder.Domain;

/// <summary>
/// Resultado estruturado e factual da análise semântica de uma oportunidade, gerado pela
/// IA (ver JobFinder.Application/Analysis + JobFinder.Infrastructure/Analysis). NÃO contém
/// score/ranking/percentual — isso é responsabilidade de uma fase futura de scoring
/// determinístico em C#. Nenhum campo deve ser inventado: quando não houver evidência
/// textual suficiente, o valor correto é <see langword="null"/>/<c>Unknown</c>/coleção vazia.
/// </summary>
public sealed record JobOpportunityAnalysis
{
    /// <summary>
    /// Se o texto realmente descreve uma vaga/oportunidade de emprego (e não, por exemplo,
    /// um post sobre "5 coisas que aprendi contratando devs").
    /// </summary>
    public required bool IsJobOpportunity { get; init; }

    /// <summary>Cargo normalizado semanticamente (ex: "Backend Developer"). Null se não houver evidência suficiente.</summary>
    public string? Role { get; init; }

    public JobSeniority Seniority { get; init; } = JobSeniority.Unknown;

    /// <summary>Stack/tecnologia principal (ex: ".NET", "Java"). Null se não houver evidência clara.</summary>
    public string? PrimaryStack { get; init; }

    /// <summary>Requisitos que parecem obrigatórios (não inclui responsabilidades/benefícios/soft skills genéricas).</summary>
    public IReadOnlyList<string> RequiredSkills { get; init; } = [];

    /// <summary>Itens descritos como desejáveis/diferencial/nice-to-have.</summary>
    public IReadOnlyList<string> PreferredSkills { get; init; } = [];

    /// <summary>Anos mínimos de experiência EXPLICITAMENTE mencionados. Nunca inferido pela senioridade.</summary>
    public decimal? MinimumYearsExperience { get; init; }

    public WorkMode WorkMode { get; init; } = WorkMode.Unknown;

    public BrazilEligibility BrazilEligibility { get; init; } = BrazilEligibility.Unknown;

    /// <summary>Resumo curto e factual (1–3 frases). Sem marketing, recomendação, score ou emojis.</summary>
    public string? Summary { get; init; }

    /// <summary>Incompatibilidades observáveis em relação ao Candidate Profile. NÃO é scoring.</summary>
    public IReadOnlyList<string> PotentialMismatches { get; init; } = [];
}
