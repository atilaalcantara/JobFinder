using JobFinder.Domain;

namespace JobFinder.Application.Analysis;

/// <summary>
/// Monta o prompt (system + user) enviado ao modelo para analisar UMA oportunidade por vez.
/// Puro/testável: sem dependência de Infrastructure, HTTP ou do SDK do Ollama.
/// </summary>
public interface IJobAnalysisPromptBuilder
{
    JobAnalysisPrompt Build(JobOpportunity opportunity, CandidateProfile candidateProfile);
}
