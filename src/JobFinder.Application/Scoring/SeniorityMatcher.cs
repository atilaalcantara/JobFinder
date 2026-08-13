using JobFinder.Domain;

namespace JobFinder.Application.Scoring;

/// <summary>
/// Distância determinística entre a senioridade de uma vaga (<see cref="JobSeniority"/>) e o(s)
/// nível(is)-alvo do candidato (<see cref="CandidateSeniority"/>), usando um rank explícito
/// (não o valor ordinal do enum — <see cref="JobSeniority"/> tem <c>Unknown</c> como primeiro
/// valor, o que deslocaria os ordinais). Lead/Staff/Principal não são tratados como idênticos,
/// apenas ordenados de forma razoável para produzir uma distância numérica.
/// </summary>
public static class SeniorityMatcher
{
    private static readonly IReadOnlyDictionary<JobSeniority, int> JobRanks = new Dictionary<JobSeniority, int>
    {
        [JobSeniority.Intern] = 0,
        [JobSeniority.Junior] = 1,
        [JobSeniority.Mid] = 2,
        [JobSeniority.Senior] = 3,
        [JobSeniority.Staff] = 4,
        [JobSeniority.Principal] = 5,
        [JobSeniority.Lead] = 6,
    };

    private static readonly IReadOnlyDictionary<CandidateSeniority, int> CandidateRanks = new Dictionary<CandidateSeniority, int>
    {
        [CandidateSeniority.Intern] = 0,
        [CandidateSeniority.Junior] = 1,
        [CandidateSeniority.Mid] = 2,
        [CandidateSeniority.Senior] = 3,
        [CandidateSeniority.Staff] = 4,
        [CandidateSeniority.Principal] = 5,
        [CandidateSeniority.Lead] = 6,
    };

    /// <summary>
    /// Menor distância absoluta entre o rank de <paramref name="job"/> e o rank de qualquer
    /// item em <paramref name="targets"/>. Retorna <see cref="int.MaxValue"/> se
    /// <paramref name="job"/> for <see cref="JobSeniority.Unknown"/> ou não houver alvos —
    /// o chamador deve tratar esses casos como "desconhecido" antes de chegar aqui.
    /// </summary>
    public static int Distance(JobSeniority job, IReadOnlyList<CandidateSeniority> targets)
    {
        ArgumentNullException.ThrowIfNull(targets);

        if (job == JobSeniority.Unknown || targets.Count == 0)
        {
            return int.MaxValue;
        }

        var jobRank = JobRanks[job];
        return targets.Min(t => Math.Abs(jobRank - CandidateRanks[t]));
    }
}
