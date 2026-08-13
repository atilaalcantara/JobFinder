using JobFinder.Domain;

namespace JobFinder.Application.Scoring;

/// <summary>
/// Calcula um <see cref="JobOpportunityScore"/> 100% determinístico a partir de uma
/// <see cref="JobOpportunityAnalysis"/> (produzida pela IA) e um <see cref="CandidateProfile"/>.
/// Não envolve IA, HTTP, banco de dados ou qualquer outra dependência externa — mesma entrada
/// sempre produz exatamente a mesma saída.
/// </summary>
public interface IJobOpportunityScorer
{
    JobOpportunityScore Score(JobOpportunityAnalysis analysis, CandidateProfile profile);
}
