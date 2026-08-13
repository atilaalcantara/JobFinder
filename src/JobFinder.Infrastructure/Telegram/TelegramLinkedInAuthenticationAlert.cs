using System.Globalization;
using JobFinder.Application.Notifications;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobFinder.Infrastructure.Telegram;

public sealed class TelegramLinkedInAuthenticationAlert(
    ITelegramGateway gateway,
    IOptions<TelegramOptions> telegramOptions,
    IOptions<OperationalAlertsOptions> alertOptions,
    TimeProvider timeProvider,
    ILogger<TelegramLinkedInAuthenticationAlert> logger) : ILinkedInAuthenticationAlert
{
    private readonly SemaphoreSlim stateLock = new(1, 1);

    public async Task NotifyOnceAsync(CancellationToken cancellationToken = default)
    {
        if (!telegramOptions.Value.Enabled) return;

        await stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = timeProvider.GetUtcNow();
            var previous = await ReadLastSentAsync(alertOptions.Value.StatePath, cancellationToken).ConfigureAwait(false);
            var minimumInterval = TimeSpan.FromHours(alertOptions.Value.MinimumIntervalHours);

            if (previous is not null && now - previous.Value < minimumInterval)
            {
                logger.LogInformation(
                    "[ALERT] LinkedIn authentication alert suppressed by throttle. lastSentAt={LastSentAt} minimumIntervalHours={MinimumIntervalHours}",
                    previous, alertOptions.Value.MinimumIntervalHours);
                return;
            }

            const string html =
                "⚠️ <b>LinkedIn login required</b>\n\n" +
                "The saved LinkedIn session is no longer valid, so this run could not collect jobs.\n\n" +
                "On your Mac, run:\n" +
                "<code>cd /Users/atilaalcantara/Documents/JobFinder &amp;&amp; ./scripts/linkedin-login-thorin.sh</code>\n\n" +
                "This alert is sent at most once every 24 hours.";

            await gateway.SendAsync(
                telegramOptions.Value.AllowedUserId,
                new TelegramNotification(html, []),
                cancellationToken).ConfigureAwait(false);

            await WriteLastSentAsync(alertOptions.Value.StatePath, now, cancellationToken).ConfigureAwait(false);
            logger.LogWarning("[ALERT] LinkedIn authentication alert sent. nextEligibleAt={NextEligibleAt}", now + minimumInterval);
        }
        finally
        {
            stateLock.Release();
        }
    }

    private static async Task<DateTimeOffset?> ReadLastSentAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path)) return null;
        var value = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        return DateTimeOffset.TryParseExact(
            value.Trim(),
            "O",
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var timestamp)
            ? timestamp
            : null;
    }

    private static async Task WriteLastSentAsync(
        string path,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = fullPath + ".tmp";
        await File.WriteAllTextAsync(
            temporaryPath,
            timestamp.ToString("O", CultureInfo.InvariantCulture),
            cancellationToken).ConfigureAwait(false);
        File.Move(temporaryPath, fullPath, overwrite: true);
    }
}
