namespace JobFinder.Application.Profile;

/// <summary>
/// Erro claro e acionável ao carregar/validar o candidate profile — cobre arquivo
/// ausente/vazio, JSON malformado e falhas de validação semântica. Sempre carrega ao
/// menos um erro humano-legível em <see cref="Errors"/>, para que o candidato consiga
/// corrigir o <c>config/profile.json</c> sem precisar investigar stack traces.
/// </summary>
public sealed class CandidateProfileValidationException : Exception
{
    public IReadOnlyList<string> Errors { get; }

    public CandidateProfileValidationException(IReadOnlyList<string> errors, Exception? innerException = null)
        : base(BuildMessage(errors), innerException)
    {
        Errors = errors;
    }

    private static string BuildMessage(IReadOnlyList<string> errors) => errors.Count switch
    {
        0 => "Candidate profile is invalid.",
        1 => $"Candidate profile is invalid: {errors[0]}",
        _ => $"Candidate profile is invalid ({errors.Count} errors): {string.Join(" | ", errors)}",
    };
}
