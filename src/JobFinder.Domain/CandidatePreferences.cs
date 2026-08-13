namespace JobFinder.Domain;

/// <summary>Preferências profissionais do candidato.</summary>
public sealed record CandidatePreferences
{
    public bool RemotePreferred { get; init; }

    /// <summary>Optional upper bound for job seniority. Unknown seniority is never rejected by this preference.</summary>
    public JobSeniority? MaximumJobSeniority { get; init; }
}
