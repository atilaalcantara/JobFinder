using JobFinder.Infrastructure.Telegram;
using JobFinder.UnitTests.TestUtilities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobFinder.UnitTests.Telegram;

public sealed class TelegramLinkedInAuthenticationAlertTests
{
    [Fact]
    public async Task NotifyOnceAsync_SendsAtMostOnceWithinConfiguredInterval()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"jobfinder-alert-{Guid.NewGuid():N}");
        var statePath = Path.Combine(directory, "alert.state");
        try
        {
            var gateway = new CapturingGateway();
            var time = new TestTimeProvider(new DateTimeOffset(2026, 8, 13, 9, 0, 0, TimeSpan.Zero));
            var alert = new TelegramLinkedInAuthenticationAlert(
                gateway,
                Options.Create(new TelegramOptions { Enabled = true, BotToken = "test", AllowedUserId = 123 }),
                Options.Create(new OperationalAlertsOptions { StatePath = statePath, MinimumIntervalHours = 24 }),
                time,
                NullLogger<TelegramLinkedInAuthenticationAlert>.Instance);

            await alert.NotifyOnceAsync();
            time.Advance(TimeSpan.FromHours(23));
            await alert.NotifyOnceAsync();
            Assert.Single(gateway.Notifications);

            time.Advance(TimeSpan.FromHours(1));
            await alert.NotifyOnceAsync();
            Assert.Equal(2, gateway.Notifications.Count);
            Assert.All(gateway.Notifications, notification => Assert.Empty(notification.Buttons));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class CapturingGateway : ITelegramGateway
    {
        public List<TelegramNotification> Notifications { get; } = [];

        public Task SendAsync(long chatId, TelegramNotification notification, CancellationToken cancellationToken = default)
        {
            Notifications.Add(notification);
            return Task.CompletedTask;
        }

        public Task AnswerCallbackAsync(string callbackId, string? text, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
