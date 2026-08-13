using JobFinder.Application.Discovery;
using JobFinder.Application.Persistence;
using JobFinder.Domain;
using JobFinder.Infrastructure.Persistence;
using JobFinder.UnitTests.TestUtilities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobFinder.UnitTests.Discovery;

/// <summary>
/// Testes de integração do pipeline completo: fake do LinkedIn MCP (sem rede) + SQLite
/// real em memória (via <see cref="EfJobOpportunityRepository"/>) + políticas reais de
/// idade/fingerprint. Cobre deduplicação de jobs e posts fim a fim.
/// </summary>
public sealed class JobDiscoveryPipelineTests : IDisposable
{
    private static readonly DateTimeOffset ReferenceNow = new(2026, 8, 12, 12, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection _connection;
    private readonly JobFinderDbContext _dbContext;
    private readonly IJobOpportunityRepository _repository;
    private readonly FakeLinkedInJobDiscoveryService _linkedIn = new();
    private readonly TestTimeProvider _timeProvider = new(ReferenceNow);

    public JobDiscoveryPipelineTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<JobFinderDbContext>().UseSqlite(_connection).Options;
        _dbContext = new JobFinderDbContext(options);
        _dbContext.Database.EnsureCreated();

        _repository = new EfJobOpportunityRepository(_dbContext);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    private JobDiscoveryPipeline CreatePipeline(int maximumAgeDays = 14) => new(
        _linkedIn,
        new OpportunityAgePolicy(Options.Create(new DiscoveryOptions { MaximumAgeDays = maximumAgeDays }), _timeProvider),
        new OpportunityFingerprintService(),
        _repository,
        Options.Create(new DiscoveryOptions
        {
            MaximumAgeDays = maximumAgeDays,
            PostQueries = ["C# Backend Developer"],
            JobQueries = [".NET Backend Developer"],
        }),
        _timeProvider,
        NullLogger<JobDiscoveryPipeline>.Instance);

    private JobDiscoveryPipeline CreatePipelineWithRepeatedQueries() => new(
        _linkedIn,
        new OpportunityAgePolicy(Options.Create(new DiscoveryOptions { MaximumAgeDays = 14 }), _timeProvider),
        new OpportunityFingerprintService(),
        _repository,
        Options.Create(new DiscoveryOptions
        {
            MaximumAgeDays = 14,
            PostQueries = ["first", "second"],
            JobQueries = ["first", "second"],
        }),
        _timeProvider,
        NullLogger<JobDiscoveryPipeline>.Instance);

    private async Task<int> CountStoredAsync() => await _dbContext.Opportunities.CountAsync();

    [Fact]
    public async Task RunAsync_NewJobAndPost_ArePersistedAsNew()
    {
        _linkedIn.JobsToReturn = [new JobOpportunity
        {
            Source = JobSource.LinkedInJob,
            SourceId = "4446253350",
            Title = "Desenvolvedor Backend .NET PL",
            PublishedAt = ReferenceNow.AddDays(-1),
        }];
        _linkedIn.PostsToReturn = [new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            AuthorName = "Jane Recruiter",
            PostText = "We're hiring a Backend Developer.",
            PublishedAt = ReferenceNow.AddDays(-2),
        }];

        var pipeline = CreatePipeline();
        var result = await pipeline.RunAsync();

        Assert.Equal(1, result.JobsFound);
        Assert.Equal(1, result.PostsFound);
        Assert.Equal(0, result.RejectedByAge);
        Assert.Equal(2, result.NewOpportunities);
        Assert.Equal(0, result.ExistingOpportunities);
        Assert.Equal(2, await CountStoredAsync());
    }

    [Fact]
    public async Task RunAsync_UsesConfiguredLinkedInJobFilters()
    {
        var pipeline = new JobDiscoveryPipeline(
            _linkedIn,
            new OpportunityAgePolicy(Options.Create(new DiscoveryOptions { MaximumAgeDays = 14 }), _timeProvider),
            new OpportunityFingerprintService(), _repository,
            Options.Create(new DiscoveryOptions
            {
                MaximumAgeDays = 14,
                MaxPagesPerQuery = 2,
                JobQueries = [".NET Backend Developer"],
                JobExperienceLevel = "mid_senior",
                JobWorkType = "remote",
                JobType = "full_time,contract",
                JobSortBy = "date",
            }),
            _timeProvider,
            NullLogger<JobDiscoveryPipeline>.Instance);

        await pipeline.RunAsync();

        var query = Assert.Single(_linkedIn.SearchJobsCalls);
        Assert.Equal(2, query.MaxPages);
        Assert.Equal("past_week", query.DatePosted);
        Assert.Equal("mid_senior", query.ExperienceLevel);
        Assert.Equal("remote", query.WorkType);
        Assert.Equal("full_time,contract", query.JobType);
        Assert.Equal("date", query.SortBy);
    }

    [Fact]
    public async Task RunAsync_SameJobFoundTwice_DoesNotCreateSecondRow_OnlyUpdatesLastSeenAt()
    {
        _linkedIn.JobsToReturn = [new JobOpportunity
        {
            Source = JobSource.LinkedInJob,
            SourceId = "123",
            Title = "Backend Developer",
            PublishedAt = ReferenceNow.AddDays(-1),
        }];
        _linkedIn.PostsToReturn = [];

        var pipeline = CreatePipeline();

        var firstRun = await pipeline.RunAsync();
        var firstSeenAt = (await _repository.FindByFingerprintAsync("linkedin-job:123"))!.FirstSeenAt;

        _timeProvider.Advance(TimeSpan.FromDays(1));
        var secondRun = await pipeline.RunAsync();

        Assert.Equal(1, firstRun.NewOpportunities);
        Assert.Equal(0, secondRun.NewOpportunities);
        Assert.Equal(1, secondRun.ExistingOpportunities);
        Assert.Equal(1, await CountStoredAsync());

        var stored = await _repository.FindByFingerprintAsync("linkedin-job:123");
        Assert.Equal(firstSeenAt, stored!.FirstSeenAt); // preservado
        Assert.Equal(ReferenceNow.AddDays(1), stored.LastSeenAt); // atualizado
    }

    [Fact]
    public async Task RunAsync_SamePostFoundTwice_DoesNotCreateSecondRow_PreservesFirstSeenAt()
    {
        _linkedIn.JobsToReturn = [];
        _linkedIn.PostsToReturn = [new JobOpportunity
        {
            Source = JobSource.LinkedInPost,
            AuthorName = "Jane Recruiter",
            PostText = "We're hiring a Backend Developer.",
            PublishedAt = ReferenceNow.AddDays(-1),
        }];

        var pipeline = CreatePipeline();

        var firstRun = await pipeline.RunAsync();
        _timeProvider.Advance(TimeSpan.FromDays(1));
        var secondRun = await pipeline.RunAsync();

        Assert.Equal(1, firstRun.NewOpportunities);
        Assert.Equal(1, secondRun.ExistingOpportunities);
        Assert.Equal(0, secondRun.NewOpportunities);
        Assert.Equal(1, await CountStoredAsync());
    }

    [Fact]
    public async Task RunAsync_SameOpportunityReturnedByMultipleQueries_IsInsertedOnlyOnce()
    {
        _linkedIn.JobsToReturn = [new JobOpportunity
        {
            Source = JobSource.LinkedInJob,
            SourceId = "same-job",
            PublishedAt = ReferenceNow.AddDays(-1),
        }];

        var result = await CreatePipelineWithRepeatedQueries().RunAsync();

        Assert.Equal(2, result.JobsFound);
        Assert.Equal(1, result.NewOpportunities);
        Assert.Equal(1, await CountStoredAsync());
    }

    [Fact]
    public async Task RunAsync_OpportunityOlderThanMaximumAge_IsRejectedAndNotPersisted()
    {
        _linkedIn.JobsToReturn = [new JobOpportunity
        {
            Source = JobSource.LinkedInJob,
            SourceId = "999",
            PublishedAt = ReferenceNow.AddDays(-20),
        }];

        var result = await CreatePipeline().RunAsync();

        Assert.Equal(1, result.RejectedByAge);
        Assert.Equal(0, result.NewOpportunities);
        Assert.Equal(0, await CountStoredAsync());
    }

    [Fact]
    public async Task RunAsync_UnknownAge_IsNotRejectedAndIsPersisted()
    {
        _linkedIn.JobsToReturn = [new JobOpportunity
        {
            Source = JobSource.LinkedInJob,
            SourceId = "1000",
            PublishedAt = null,
        }];

        var result = await CreatePipeline().RunAsync();

        Assert.Equal(0, result.RejectedByAge);
        Assert.Equal(1, result.NewOpportunities);
        Assert.Equal(1, await CountStoredAsync());
    }

    [Fact]
    public async Task RunAsync_OneQueryFails_OtherQueryStillProcessed()
    {
        _linkedIn.ThrowOnSearchPosts = true;
        _linkedIn.JobsToReturn = [new JobOpportunity
        {
            Source = JobSource.LinkedInJob,
            SourceId = "42",
            PublishedAt = ReferenceNow.AddDays(-1),
        }];

        var result = await CreatePipeline().RunAsync();

        Assert.Single(result.FailedQueries);
        Assert.Equal(1, result.JobsFound);
        Assert.Equal(1, result.NewOpportunities);
        Assert.Equal(1, await CountStoredAsync());
    }
}
