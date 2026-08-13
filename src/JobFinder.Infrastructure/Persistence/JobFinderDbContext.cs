using JobFinder.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Infrastructure.Persistence;

/// <summary>
/// DbContext do JobFinder (SQLite). Único agregado nesta fase: oportunidades descobertas.
/// </summary>
public sealed class JobFinderDbContext(DbContextOptions<JobFinderDbContext> options) : DbContext(options)
{
    public DbSet<JobOpportunityEntity> Opportunities => Set<JobOpportunityEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<JobOpportunityEntity>(entity =>
        {
            entity.ToTable("JobOpportunities");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Fingerprint)
                .IsRequired()
                .HasMaxLength(512);

            // Índice único: garante a nível de banco que a deduplicação não pode ser
            // violada mesmo por uma condição de corrida entre execuções concorrentes.
            entity.HasIndex(e => e.Fingerprint)
                .IsUnique()
                .HasDatabaseName("IX_JobOpportunities_Fingerprint");

            entity.Property(e => e.Source)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(e => e.Status)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(e => e.ExternalUrlsJson).HasDefaultValue("[]");
            entity.Property(e => e.ContactEmailsJson).HasDefaultValue("[]");
        });
    }
}
