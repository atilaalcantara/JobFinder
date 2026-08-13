using JobFinder.Domain;

namespace JobFinder.Infrastructure.Persistence.Entities;

/// <summary>
/// Entidade EF Core de uma oportunidade persistida. Separada de <see cref="JobOpportunity"/>
/// (modelo de domínio) de propósito — a entidade carrega metadados de persistência/dedup
/// (Fingerprint, FirstSeenAt/LastSeenAt, Status, NotifiedAt) que não fazem parte do domínio puro.
///
/// DECISÃO: <see cref="ExternalUrlsJson"/>/<see cref="ContactEmailsJson"/> guardam as coleções
/// como JSON serializado em uma coluna de texto simples (via
/// JobFinder.Infrastructure.Persistence.Mapping.JobOpportunityEntityMapper), em vez de uma
/// tabela relacionada ou de "owned JSON columns" do EF Core. Para o volume e a simplicidade
/// desta aplicação, uma tabela extra ou mapeamento JSON nativo (que tem particularidades de
/// suporte no provider SQLite) adicionaria complexidade sem benefício real — essas coleções
/// nunca são filtradas/consultadas diretamente pelo banco nesta fase.
/// </summary>
public sealed class JobOpportunityEntity
{
    public Guid Id { get; set; }

    public JobSource Source { get; set; }

    public string? SourceId { get; set; }

    /// <summary>Chave lógica estável de deduplicação. Única no banco.</summary>
    public required string Fingerprint { get; set; }

    public string? Title { get; set; }

    public string? Company { get; set; }

    public string? Location { get; set; }

    public string? Description { get; set; }

    public string? PostText { get; set; }

    public string? PostUrl { get; set; }

    public string? JobUrl { get; set; }

    public string? ApplyUrl { get; set; }

    public string? AuthorName { get; set; }

    public string? AuthorHeadline { get; set; }

    public string? AuthorProfileUrl { get; set; }

    public DateTimeOffset? PublishedAt { get; set; }

    public string? PublishedAgoRaw { get; set; }

    /// <summary>Array JSON de strings (URLs externas). Ver nota de decisão na classe.</summary>
    public string ExternalUrlsJson { get; set; } = "[]";

    /// <summary>Array JSON de strings (e-mails de contato). Ver nota de decisão na classe.</summary>
    public string ContactEmailsJson { get; set; } = "[]";

    public OpportunityStatus Status { get; set; }

    public DateTimeOffset FirstSeenAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    public DateTimeOffset? NotifiedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
