using JobFinder.Domain;

namespace JobFinder.Application.Analysis;

/// <summary>
/// Analisa semanticamente uma oportunidade em relação ao perfil do candidato, produzindo
/// dados estruturados FACTUAIS (ver <see cref="JobOpportunityAnalysis"/>) — nunca um score
/// final (isso é responsabilidade de uma fase futura, determinística, em C#).
///
/// A implementação concreta (JobFinder.Infrastructure/Analysis, via Ollama) nunca deve
/// vazar detalhes do provedor de IA para quem consome esta interface.
/// </summary>
public interface IJobOpportunityAnalyzer
{
    /// <exception cref="JobOpportunityAnalysisException">
    /// Provedor de IA indisponível, timeout, modelo ausente, ou resposta fora do schema esperado.
    /// </exception>
    Task<JobOpportunityAnalysis> AnalyzeAsync(
        JobOpportunity opportunity,
        CandidateProfile candidateProfile,
        CancellationToken cancellationToken = default);
}
