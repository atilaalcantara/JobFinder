using JobFinder.Domain;

namespace JobFinder.Application.Persistence;

/// <summary>
/// Abstração de persistência de oportunidades. A Application depende somente desta
/// interface — a implementação concreta (EF Core + SQLite) vive em
/// JobFinder.Infrastructure/Persistence e nunca vaza tipos do EF Core para cá.
/// </summary>
public interface IJobOpportunityRepository
{
    /// <summary>Busca uma oportunidade já persistida pela sua chave lógica de deduplicação.</summary>
    Task<PersistedJobOpportunity?> FindByFingerprintAsync(string fingerprint, CancellationToken cancellationToken = default);

    /// <summary>Busca uma oportunidade já persistida pelo seu Id (ex: para resolver um callback do Telegram).</summary>
    Task<PersistedJobOpportunity?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Lista oportunidades ainda não notificadas e que não foram encerradas pelo usuário.</summary>
    Task<IReadOnlyList<PersistedJobOpportunity>> ListPendingForProcessingAsync(CancellationToken cancellationToken = default);

    /// <summary>Adiciona uma nova oportunidade. Não verifica duplicidade — isso é responsabilidade do chamador.</summary>
    Task AddAsync(PersistedJobOpportunity opportunity, CancellationToken cancellationToken = default);

    /// <summary>Atualiza uma oportunidade já existente (ex: LastSeenAt, dados mais completos).</summary>
    Task UpdateAsync(PersistedJobOpportunity opportunity, CancellationToken cancellationToken = default);

    /// <summary>Altera somente o status de ciclo de vida de uma oportunidade existente.</summary>
    Task UpdateStatusAsync(Guid id, OpportunityStatus status, DateTimeOffset updatedAt, CancellationToken cancellationToken = default);

    /// <summary>Registra que a oportunidade foi entregue ao usuário, evitando novo envio.</summary>
    Task MarkNotifiedAsync(Guid id, DateTimeOffset notifiedAt, CancellationToken cancellationToken = default);

    /// <summary>Confirma (persiste) as alterações pendentes.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
