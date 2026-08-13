using JobFinder.Domain;

namespace JobFinder.Application.Persistence;

/// <summary>
/// Representa uma <see cref="JobOpportunity"/> já persistida, com os metadados de
/// deduplicação/ciclo de vida que não fazem parte do modelo de domínio puro.
///
/// Esta é a "moeda" trocada entre o discovery pipeline e <see cref="IJobOpportunityRepository"/> —
/// a Application não conhece nenhum detalhe de EF Core ou do schema real do banco.
/// </summary>
public sealed record PersistedJobOpportunity
{
    /// <summary>
    /// Identificador estável no banco. Ignorado ao adicionar uma nova oportunidade (a
    /// implementação gera um novo Id) — só é significativo em registros retornados por
    /// Find*/Update (ex: para referenciar a oportunidade em um callback do Telegram).
    /// </summary>
    public Guid Id { get; init; }

    /// <summary>Chave lógica estável de deduplicação (ver <see cref="Discovery.IOpportunityFingerprintService"/>).</summary>
    public required string Fingerprint { get; init; }

    public required JobOpportunity Opportunity { get; init; }

    public required OpportunityStatus Status { get; init; }

    /// <summary>Quando esta oportunidade foi vista pela primeira vez. Nunca é sobrescrito após criada.</summary>
    public required DateTimeOffset FirstSeenAt { get; init; }

    /// <summary>Quando esta oportunidade foi vista pela última vez (atualizado a cada reaparição).</summary>
    public required DateTimeOffset LastSeenAt { get; init; }

    /// <summary>
    /// Quando foi notificada ao usuário (ex: Telegram). Null enquanto ainda não houve entrega.
    /// </summary>
    public DateTimeOffset? NotifiedAt { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}
