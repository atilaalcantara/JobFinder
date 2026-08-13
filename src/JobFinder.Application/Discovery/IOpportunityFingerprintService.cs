using JobFinder.Domain;

namespace JobFinder.Application.Discovery;

/// <summary>
/// Calcula uma chave lógica estável ("fingerprint") para deduplicação de oportunidades.
/// </summary>
public interface IOpportunityFingerprintService
{
    /// <summary>
    /// Calcula o fingerprint determinístico de uma oportunidade. A mesma oportunidade
    /// (mesmo job id, ou mesmo post semanticamente) deve produzir sempre o mesmo valor,
    /// independentemente de quando/quantas vezes for encontrada.
    /// </summary>
    string ComputeFingerprint(JobOpportunity opportunity);
}
