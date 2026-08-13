namespace JobFinder.Application.Profile;

/// <summary>Resultado da validação semântica de um <see cref="CandidateProfileDocument"/>.</summary>
public sealed record CandidateProfileValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public static CandidateProfileValidationResult Success() => new(true, []);

    public static CandidateProfileValidationResult Failure(IReadOnlyList<string> errors) => new(false, errors);
}
