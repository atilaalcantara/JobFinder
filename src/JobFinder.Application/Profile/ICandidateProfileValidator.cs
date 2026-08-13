namespace JobFinder.Application.Profile;

/// <summary>
/// Valida semanticamente um <see cref="CandidateProfileDocument"/> (já desserializado do
/// JSON, mas ainda não convertido para o modelo forte de domínio). Erros são acumulados
/// e retornados todos de uma vez, para que o candidato possa corrigir o
/// <c>config/profile.json</c> em uma única passada.
/// </summary>
public interface ICandidateProfileValidator
{
    CandidateProfileValidationResult Validate(CandidateProfileDocument document);
}
