namespace JobFinder.Application.Analysis;

/// <summary>
/// Erro claro ao analisar uma oportunidade via IA — cobre indisponibilidade do provedor
/// (Ollama), timeout, modelo ausente, resposta HTTP inválida, JSON fora do schema
/// esperado, ou cancelamento. Nunca deve ser engolida para produzir uma análise falsa.
/// </summary>
public sealed class JobOpportunityAnalysisException : Exception
{
    public JobOpportunityAnalysisException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
