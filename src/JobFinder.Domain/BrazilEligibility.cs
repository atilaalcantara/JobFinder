namespace JobFinder.Domain;

/// <summary>
/// Evidência textual de que um candidato baseado no Brasil pode se candidatar à vaga.
/// Não é um <see cref="bool"/> de propósito: a maioria das vagas não deixa isso explícito,
/// e "remoto" sozinho NÃO implica elegibilidade para o Brasil.
/// </summary>
public enum BrazilEligibility
{
    Unknown,
    Yes,
    No,
}
