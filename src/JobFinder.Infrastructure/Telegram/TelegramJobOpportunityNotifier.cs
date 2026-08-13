using JobFinder.Application.Notifications;
using JobFinder.Application.Persistence;
using Microsoft.Extensions.Options;

namespace JobFinder.Infrastructure.Telegram;

public sealed class TelegramJobOpportunityNotifier(
    ITelegramGateway gateway,
    IJobOpportunityRepository repository,
    IOptions<TelegramOptions> options,
    TimeProvider timeProvider) : IJobOpportunityNotifier
{
    public async Task NotifyAsync(PersistedJobOpportunity opportunity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(opportunity);
        var config = options.Value;
        if (!config.Enabled || opportunity.NotifiedAt is not null) return;

        await gateway.SendAsync(config.AllowedUserId, TelegramJobOpportunityFormatter.Format(opportunity), cancellationToken).ConfigureAwait(false);
        await repository.MarkNotifiedAsync(opportunity.Id, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
