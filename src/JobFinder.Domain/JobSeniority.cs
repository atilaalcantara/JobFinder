namespace JobFinder.Domain;

/// <summary>
/// Senioridade de uma VAGA, do ponto de vista da análise semantica (não confundir com
/// <see cref="CandidateSeniority"/>, que representa a senioridade-alvo do candidato).
/// Separado propositalmente: uma vaga pode ter senioridade desconhecida
/// (<see cref="Unknown"/>), o que não faz sentido para o Candidate Profile.
/// </summary>
public enum JobSeniority
{
    Unknown,
    Intern,
    Junior,
    Mid,
    Senior,
    Staff,
    Principal,
    Lead,
}
