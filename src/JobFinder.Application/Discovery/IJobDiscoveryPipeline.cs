namespace JobFinder.Application.Discovery;

/// <summary>
/// Use case que orquestra uma execução completa de descoberta de oportunidades:
///
/// <code>
/// LinkedIn MCP → JobOpportunity → filtro de idade → fingerprint → repositório → novo/existente
/// </code>
///
/// Depende somente de abstrações da Application (<see cref="Application.LinkedIn.ILinkedInJobDiscoveryService"/>,
/// <see cref="IOpportunityAgePolicy"/>, <see cref="IOpportunityFingerprintService"/>,
/// <see cref="Application.Persistence.IJobOpportunityRepository"/>) — nenhum detalhe de
/// infraestrutura (MCP SDK, EF Core) é conhecido aqui.
/// </summary>
public interface IJobDiscoveryPipeline
{
    Task<DiscoveryRunResult> RunAsync(CancellationToken cancellationToken = default);
}
