using JobFinder.Application.Persistence;
using JobFinder.Domain;
using JobFinder.Infrastructure.Telegram;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace JobFinder.UnitTests.Telegram;

public sealed class TelegramTests
{
    [Fact]
    public void OptionsBinding_UsesLaterConfigurationValue_AndPassesValidation()
    {
        var secretLikeValues = new Dictionary<string, string?>
        {
            ["Telegram:Enabled"] = "true",
            ["Telegram:AllowedUserId"] = "1457165585",
            ["Telegram:BotToken"] = "secret-provider-value",
        };
        var environmentLikeValues = new Dictionary<string, string?> { ["Telegram:BotToken"] = "environment-provider-value" };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(secretLikeValues).AddInMemoryCollection(environmentLikeValues).Build();
        var options = configuration.GetSection("Telegram").Get<TelegramOptions>();

        Assert.NotNull(options);
        Assert.Equal("environment-provider-value", options!.BotToken);
        Assert.True(new TelegramOptionsValidator().Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData(false, null, 0, true)]
    [InlineData(true, null, 1457165585, false)]
    [InlineData(true, "token", 0, false)]
    [InlineData(true, "token", 1457165585, true)]
    public void OptionsValidator_EnforcesOnlyEnabledConfiguration(bool enabled, string? token, long userId, bool valid)
    {
        var result = new TelegramOptionsValidator().Validate(null, new TelegramOptions { Enabled = enabled, BotToken = token, AllowedUserId = userId });
        Assert.Equal(valid, result.Succeeded);
    }

    [Theory]
    [InlineData("job:save:11111111111111111111111111111111", TelegramCallbackAction.Save)]
    [InlineData("job:ignore:11111111111111111111111111111111", TelegramCallbackAction.Ignore)]
    public void CallbackParser_ValidData_Parses(string data, TelegramCallbackAction expected)
    {
        Assert.True(TelegramCallbackParser.TryParse(data, out var callback));
        Assert.Equal(expected, callback!.Action);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("save:11111111111111111111111111111111")]
    [InlineData("job:delete:11111111111111111111111111111111")] [InlineData("job:save:not-a-guid")]
    [InlineData("job:save:11111111111111111111111111111111:extra")]
    public void CallbackParser_InvalidData_IsRejected(string? data) =>
        Assert.False(TelegramCallbackParser.TryParse(data, out _));

    [Fact]
    public void Formatter_EscapesExternalContent_AndUsesPersistedId()
    {
        var job = CreatePersisted() with { Opportunity = new JobOpportunity { Source = JobSource.LinkedInJob, Title = "<script>", Company = "A & B" } };
        var notification = TelegramJobOpportunityFormatter.Format(job);

        Assert.Contains("&lt;script&gt;", notification.Html);
        Assert.Contains("A &amp; B", notification.Html);
        Assert.All(notification.Buttons.SelectMany(x => x), b => Assert.Contains(job.Id.ToString("N"), b.CallbackData));
    }

    [Fact]
    public void Formatter_FormatsSourceApplicationAndPosterLinks()
    {
        var job = CreatePersisted() with
        {
            Opportunity = new JobOpportunity
            {
                Source = JobSource.LinkedInPost,
                Title = "Backend Developer",
                Company = "Example",
                Location = "Remote, Brazil",
                PublishedAgoRaw = "2 h",
                PostText = "We are hiring a .NET backend developer.",
                ApplyUrl = new Uri("https://example.com/apply"),
                AuthorName = "Jane Recruiter",
                AuthorHeadline = "Technical Recruiter",
                AuthorProfileUrl = new Uri("https://www.linkedin.com/in/jane"),
                ContactEmails = ["jobs@example.com"],
            },
        };

        var notification = TelegramJobOpportunityFormatter.Format(job);

        Assert.Contains("✨ New opportunity", notification.Html);
        Assert.Contains("Found via:</b> LinkedIn post", notification.Html);
        Assert.Contains("External application link", notification.Html);
        Assert.Contains("Jane Recruiter", notification.Html);
        Assert.Contains("mailto:jobs@example.com", notification.Html);
        Assert.Contains(notification.Buttons.SelectMany(row => row), button => button.Text == "🎯 Apply externally" && button.Url == job.Opportunity.ApplyUrl);
        Assert.Contains(notification.Buttons.SelectMany(row => row), button => button.Text == "👤 View poster" && button.Url == job.Opportunity.AuthorProfileUrl);
    }

    [Fact]
    public void Formatter_PostSummary_ExcludesScrapedAuthorHeaderAndLongHeadline()
    {
        var job = CreatePersisted() with
        {
            Opportunity = new JobOpportunity
            {
                Source = JobSource.LinkedInPost,
                Company = "3T Deploy",
                AuthorName = "3T Deploy",
                AuthorHeadline = "Very long marketing headline that must not appear in the message",
                PostText = "3T Deploy\n1 d •\nSeguir\nBuscamos Desarrollador/a Angular / .NET / Python\nEn 3T Deploy estamos ampliando el equipo.",
            },
        };

        var notification = TelegramJobOpportunityFormatter.Format(job);

        Assert.Contains("Buscamos Desarrollador/a", notification.Html);
        Assert.DoesNotContain("Very long marketing headline", notification.Html);
        Assert.DoesNotContain("<b>👤 Posted by:</b>", notification.Html);
    }

    [Fact]
    public async Task Notify_Success_MarksOnlyAfterSend_AndSecondCallDoesNotResend()
    {
        var repository = new FakeRepository(); var gateway = new FakeGateway(); var job = CreatePersisted();
        var notifier = new TelegramJobOpportunityNotifier(gateway, repository, Options.Create(EnabledOptions()), TimeProvider.System);

        await notifier.NotifyAsync(job);
        await notifier.NotifyAsync(job with { NotifiedAt = DateTimeOffset.UtcNow });

        Assert.Equal(1, gateway.SendCount);
        Assert.Equal(job.Id, repository.MarkedId);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Notify_Failure_DoesNotMark()
    {
        var repository = new FakeRepository(); var gateway = new FakeGateway { ThrowOnSend = true };
        var notifier = new TelegramJobOpportunityNotifier(gateway, repository, Options.Create(EnabledOptions()), TimeProvider.System);

        await Assert.ThrowsAsync<InvalidOperationException>(() => notifier.NotifyAsync(CreatePersisted()));
        Assert.Null(repository.MarkedId);
    }

    [Fact]
    public async Task CallbackHandler_AuthorizedSave_UpdatesStatus_AndRepeatedActionIsSafe()
    {
        var job = CreatePersisted(); var repository = new FakeRepository { Found = job }; var gateway = new FakeGateway();
        var handler = new TelegramCallbackHandler(new TelegramAuthorization(Options.Create(EnabledOptions())), repository, gateway, TimeProvider.System);
        var data = TelegramCallbackParser.Format(TelegramCallbackAction.Save, job.Id);

        await handler.HandleAsync(1457165585, "cb", data);
        repository.Found = job with { Status = OpportunityStatus.Saved };
        await handler.HandleAsync(1457165585, "cb2", data);

        Assert.Equal(1, repository.UpdateCount);
        Assert.Equal(OpportunityStatus.Saved, repository.UpdatedStatus);
        Assert.Equal(2, gateway.AnswerCount);
    }

    [Fact]
    public async Task CallbackHandler_UnauthorizedOrInvalid_DoesNotTouchRepository()
    {
        var repository = new FakeRepository { Found = CreatePersisted() }; var gateway = new FakeGateway();
        var handler = new TelegramCallbackHandler(new TelegramAuthorization(Options.Create(EnabledOptions())), repository, gateway, TimeProvider.System);

        await handler.HandleAsync(1, "cb", TelegramCallbackParser.Format(TelegramCallbackAction.Save, repository.Found.Id));
        await handler.HandleAsync(1457165585, "cb", "bad");

        Assert.Equal(0, repository.FindCount);
        Assert.Equal(0, repository.UpdateCount);
        Assert.Equal(1, gateway.AnswerCount);
    }

    private static TelegramOptions EnabledOptions() => new() { Enabled = true, BotToken = "test-token", AllowedUserId = 1457165585 };
    private static PersistedJobOpportunity CreatePersisted() { var now = DateTimeOffset.UtcNow; return new PersistedJobOpportunity { Id = Guid.Parse("11111111-1111-1111-1111-111111111111"), Fingerprint = "job:1", Opportunity = new JobOpportunity { Source = JobSource.LinkedInJob, Title = "Developer" }, Status = OpportunityStatus.Discovered, FirstSeenAt = now, LastSeenAt = now, CreatedAt = now, UpdatedAt = now }; }

    private sealed class FakeGateway : ITelegramGateway
    { public int SendCount; public int AnswerCount; public bool ThrowOnSend; public Task SendAsync(long chatId, TelegramNotification notification, CancellationToken cancellationToken = default) { SendCount++; if (ThrowOnSend) throw new InvalidOperationException("failed"); return Task.CompletedTask; } public Task AnswerCallbackAsync(string callbackId, string? text, CancellationToken cancellationToken = default) { AnswerCount++; return Task.CompletedTask; } }
    private sealed class FakeRepository : IJobOpportunityRepository
    { public PersistedJobOpportunity? Found; public int FindCount; public int UpdateCount; public int SaveCount; public Guid? MarkedId; public OpportunityStatus? UpdatedStatus; public Task<PersistedJobOpportunity?> FindByFingerprintAsync(string _, CancellationToken __ = default) => Task.FromResult<PersistedJobOpportunity?>(Found); public Task<PersistedJobOpportunity?> FindByIdAsync(Guid _, CancellationToken __ = default) { FindCount++; return Task.FromResult(Found); } public Task<IReadOnlyList<PersistedJobOpportunity>> ListPendingForProcessingAsync(CancellationToken _ = default) => Task.FromResult<IReadOnlyList<PersistedJobOpportunity>>(Found is null ? [] : [Found]); public Task AddAsync(PersistedJobOpportunity _, CancellationToken __ = default) => Task.CompletedTask; public Task UpdateAsync(PersistedJobOpportunity _, CancellationToken __ = default) => Task.CompletedTask; public Task UpdateStatusAsync(Guid _, OpportunityStatus status, DateTimeOffset __, CancellationToken ___ = default) { UpdateCount++; UpdatedStatus = status; return Task.CompletedTask; } public Task MarkNotifiedAsync(Guid id, DateTimeOffset _, CancellationToken __ = default) { MarkedId = id; return Task.CompletedTask; } public Task SaveChangesAsync(CancellationToken _ = default) { SaveCount++; return Task.CompletedTask; } }
}
