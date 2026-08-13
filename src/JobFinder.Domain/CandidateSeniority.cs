namespace JobFinder.Domain;

/// <summary>
/// Nível de senioridade alvo de uma oportunidade, do ponto de vista do candidato.
/// O JSON de <c>config/profile.json</c> aceita estes valores como string
/// case-insensitive (ex: "mid", "Mid", "MID").
/// </summary>
public enum CandidateSeniority
{
    Intern,
    Junior,
    Mid,
    Senior,
    Staff,
    Principal,
    Lead,
}
