using JobFinder.Application.Persistence;
using JobFinder.Domain;
using JobFinder.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.UnitTests.Persistence;

/// <summary>
/// Testes do repositório contra SQLite REAL (":memory:", conexão mantida aberta durante
/// o teste) — não o provider EF InMemory, que não valida comportamento relacional real
/// (ex: índice único).
/// </summary>
public sealed class EfJobOpportunityRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly JobFinderDbContext _dbContext;
    private readonly EfJobOpportunityRepository _repository;

    public EfJobOpportunityRepositoryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<JobFinderDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new JobFinderDbContext(options);
        _dbContext.Database.EnsureCreated();

        _repository = new EfJobOpportunityRepository(_dbContext);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    private static PersistedJobOpportunity CreatePersisted(string fingerprint, DateTimeOffset now, string? title = "Backend Developer") => new()
    {
        Fingerprint = fingerprint,
        Opportunity = new JobOpportunity { Source = JobSource.LinkedInJob, SourceId = "1", Title = title },
        Status = OpportunityStatus.Discovered,
        FirstSeenAt = now,
        LastSeenAt = now,
        CreatedAt = now,
        UpdatedAt = now,
    };

    [Fact]
    public async Task FindByFingerprintAsync_NoMatch_ReturnsNull()
    {
        var found = await _repository.FindByFingerprintAsync("does-not-exist");

        Assert.Null(found);
    }

    [Fact]
    public async Task AddAsync_ThenFind_RoundTripsData()
    {
        var now = DateTimeOffset.UtcNow;
        var persisted = CreatePersisted("linkedin-job:1", now);

        await _repository.AddAsync(persisted);
        await _repository.SaveChangesAsync();

        var found = await _repository.FindByFingerprintAsync("linkedin-job:1");

        Assert.NotNull(found);
        Assert.NotEqual(Guid.Empty, found!.Id);
        Assert.Equal("Backend Developer", found.Opportunity.Title);
        Assert.Equal(OpportunityStatus.Discovered, found.Status);
    }

    [Fact]
    public async Task FindByIdAsync_AndLifecycleUpdates_RoundTrip()
    {
        var discoveredAt = new DateTimeOffset(2026, 8, 12, 0, 0, 0, TimeSpan.Zero);
        var notifiedAt = discoveredAt.AddMinutes(2);

        await _repository.AddAsync(CreatePersisted("linkedin-job:1", discoveredAt));
        await _repository.SaveChangesAsync();

        var persisted = await _repository.FindByFingerprintAsync("linkedin-job:1");
        Assert.NotNull(persisted);

        await _repository.MarkNotifiedAsync(persisted!.Id, notifiedAt);
        await _repository.SaveChangesAsync();

        var notified = await _repository.FindByIdAsync(persisted.Id);
        Assert.NotNull(notified);
        Assert.Equal(OpportunityStatus.Notified, notified!.Status);
        Assert.Equal(notifiedAt, notified.NotifiedAt);

        await _repository.UpdateStatusAsync(notified.Id, OpportunityStatus.Saved, notifiedAt.AddMinutes(1));
        await _repository.SaveChangesAsync();

        var saved = await _repository.FindByIdAsync(notified.Id);
        Assert.Equal(OpportunityStatus.Saved, saved!.Status);
        Assert.Equal(notifiedAt, saved.NotifiedAt);
    }

    [Fact]
    public async Task ListPendingForProcessingAsync_ExcludesNotifiedIgnoredAndApplied()
    {
        var now = DateTimeOffset.UtcNow;
        await _repository.AddAsync(CreatePersisted("pending", now));
        await _repository.AddAsync(CreatePersisted("ignored", now) with { Status = OpportunityStatus.Ignored });
        await _repository.AddAsync(CreatePersisted("applied", now) with { Status = OpportunityStatus.Applied });
        await _repository.AddAsync(CreatePersisted("notified", now) with { NotifiedAt = now, Status = OpportunityStatus.Notified });
        await _repository.SaveChangesAsync();

        var pending = await _repository.ListPendingForProcessingAsync();

        Assert.Single(pending);
        Assert.Equal("pending", pending[0].Fingerprint);
    }

    [Fact]
    public async Task UpdateAsync_UpdatesLastSeenAtAndData_ButFirstSeenAtIsPreservedByCaller()
    {
        var day1 = new DateTimeOffset(2026, 8, 12, 0, 0, 0, TimeSpan.Zero);
        var day2 = day1.AddDays(1);

        await _repository.AddAsync(CreatePersisted("linkedin-job:1", day1));
        await _repository.SaveChangesAsync();

        var existing = await _repository.FindByFingerprintAsync("linkedin-job:1");

        var updated = existing! with
        {
            Opportunity = existing.Opportunity with { Title = "Backend Developer (updated)" },
            LastSeenAt = day2,
            UpdatedAt = day2,
        };

        await _repository.UpdateAsync(updated);
        await _repository.SaveChangesAsync();

        var reloaded = await _repository.FindByFingerprintAsync("linkedin-job:1");

        Assert.Equal(day1, reloaded!.FirstSeenAt);
        Assert.Equal(day2, reloaded.LastSeenAt);
        Assert.Equal("Backend Developer (updated)", reloaded.Opportunity.Title);
    }

    [Fact]
    public async Task UpdateAsync_UnknownFingerprint_Throws()
    {
        var now = DateTimeOffset.UtcNow;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _repository.UpdateAsync(CreatePersisted("linkedin-job:missing", now)));
    }

    [Fact]
    public async Task FingerprintUniqueIndex_PreventsDuplicateRowsAtDatabaseLevel()
    {
        var now = DateTimeOffset.UtcNow;

        await _repository.AddAsync(CreatePersisted("linkedin-job:1", now));
        await _repository.SaveChangesAsync();

        // Simula uma segunda inserção com o MESMO fingerprint sem passar pela checagem de
        // dedup da aplicação — o índice único do banco deve ser a última linha de defesa.
        _dbContext.ChangeTracker.Clear();
        var duplicateEntity = new Infrastructure.Persistence.Entities.JobOpportunityEntity
        {
            Id = Guid.NewGuid(),
            Fingerprint = "linkedin-job:1",
            Source = JobSource.LinkedInJob,
            Status = OpportunityStatus.Discovered,
            FirstSeenAt = now,
            LastSeenAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _dbContext.Opportunities.Add(duplicateEntity);

        await Assert.ThrowsAsync<DbUpdateException>(() => _dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task ExternalUrlsAndContactEmails_RoundTripCorrectly()
    {
        var now = DateTimeOffset.UtcNow;
        var opportunity = new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            PostText = "hello",
            ExternalUrls = [new Uri("https://lnkd.in/AbCdEfGh"), new Uri("https://example.com")],
            ContactEmails = ["vagas@example.com"],
        };

        await _repository.AddAsync(new PersistedJobOpportunity
        {
            Fingerprint = "linkedin-post:abc",
            Opportunity = opportunity,
            Status = OpportunityStatus.Discovered,
            FirstSeenAt = now,
            LastSeenAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await _repository.SaveChangesAsync();

        var found = await _repository.FindByFingerprintAsync("linkedin-post:abc");

        Assert.Equal(2, found!.Opportunity.ExternalUrls.Count);
        Assert.Single(found.Opportunity.ContactEmails);
        Assert.Equal("vagas@example.com", found.Opportunity.ContactEmails.Single());
    }
}
