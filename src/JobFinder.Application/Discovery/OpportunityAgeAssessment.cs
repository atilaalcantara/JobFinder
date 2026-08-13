namespace JobFinder.Application.Discovery;

/// <summary>
/// Resultado da avaliação de idade de uma oportunidade.
/// </summary>
/// <param name="IsWithinMaximumAge">
/// <see langword="true"/> quando a oportunidade deve seguir no pipeline: ou está dentro do
/// limite configurado, ou a idade não pôde ser determinada com segurança (preferimos falso
/// positivo analisável depois a descartar uma vaga potencialmente boa por falta de metadata).
/// </param>
/// <param name="AgeKnown">Se foi possível determinar a idade com confiança (via <c>PublishedAt</c>).</param>
/// <param name="Age">A idade calculada, quando conhecida.</param>
public sealed record OpportunityAgeAssessment(bool IsWithinMaximumAge, bool AgeKnown, TimeSpan? Age);
