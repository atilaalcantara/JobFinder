using JobFinder.Application.Persistence;
using JobFinder.Domain;
using JobFinder.Infrastructure.Persistence.Mapping;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Infrastructure.Persistence;

/// <summary>
/// Implementação de <see cref="IJobOpportunityRepository"/> usando EF Core + SQLite.
/// Nenhum tipo do EF Core (DbContext, entidade) vaza para fora deste namespace — a
/// Application só conhece <see cref="PersistedJobOpportunity"/>.
/// </summary>
public sealed class EfJobOpportunityRepository(JobFinderDbContext dbContext) : IJobOpportunityRepository
{
    public async Task<PersistedJobOpportunity?> FindByFingerprintAsync(
        string fingerprint, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);

        var entity = await dbContext.Opportunities
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Fingerprint == fingerprint, cancellationToken)
            .ConfigureAwait(false);

        return entity is null ? null : JobOpportunityEntityMapper.ToPersisted(entity);
    }

    public async Task<PersistedJobOpportunity?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Opportunities
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
            .ConfigureAwait(false);

        return entity is null ? null : JobOpportunityEntityMapper.ToPersisted(entity);
    }

    public async Task<IReadOnlyList<PersistedJobOpportunity>> ListPendingForProcessingAsync(CancellationToken cancellationToken = default)
        => (await dbContext.Opportunities
            .AsNoTracking()
            .Where(e => e.NotifiedAt == null && e.Status != OpportunityStatus.Ignored && e.Status != OpportunityStatus.Applied)
            // SQLite não traduz ORDER BY para DateTimeOffset. A ordenação de negócio
            // (score/publicação/first seen) acontece no pipeline após a análise; aqui basta
            // uma ordem estável e traduzível para a seleção de pendências.
            .OrderBy(e => e.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false))
            .Select(JobOpportunityEntityMapper.ToPersisted)
            .ToArray();

    public async Task AddAsync(PersistedJobOpportunity opportunity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(opportunity);

        var entity = JobOpportunityEntityMapper.ToNewEntity(opportunity);
        await dbContext.Opportunities.AddAsync(entity, cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(PersistedJobOpportunity opportunity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(opportunity);

        var trackedEntity = await dbContext.Opportunities
            .FirstOrDefaultAsync(e => e.Fingerprint == opportunity.Fingerprint, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                $"Nenhuma oportunidade persistida encontrada para o fingerprint '{opportunity.Fingerprint}'.");

        JobOpportunityEntityMapper.ApplyUpdates(trackedEntity, opportunity);
    }

    public async Task UpdateStatusAsync(
        Guid id,
        OpportunityStatus status,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default)
    {
        var entity = await FindTrackedByIdAsync(id, cancellationToken).ConfigureAwait(false);
        entity.Status = status;
        entity.UpdatedAt = updatedAt;
    }

    public async Task MarkNotifiedAsync(
        Guid id,
        DateTimeOffset notifiedAt,
        CancellationToken cancellationToken = default)
    {
        var entity = await FindTrackedByIdAsync(id, cancellationToken).ConfigureAwait(false);
        entity.NotifiedAt ??= notifiedAt;
        entity.Status = OpportunityStatus.Notified;
        entity.UpdatedAt = notifiedAt;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);

    private async Task<Entities.JobOpportunityEntity> FindTrackedByIdAsync(Guid id, CancellationToken cancellationToken)
        => await dbContext.Opportunities
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Nenhuma oportunidade persistida encontrada para o Id '{id}'.");
}
