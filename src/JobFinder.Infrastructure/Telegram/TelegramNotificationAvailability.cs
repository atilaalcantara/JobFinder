using JobFinder.Application.Notifications;
using Microsoft.Extensions.Options;

namespace JobFinder.Infrastructure.Telegram;

public sealed class TelegramNotificationAvailability(IOptions<TelegramOptions> options) : IJobNotificationAvailability
{
    public bool IsEnabled => options.Value.Enabled;
}
