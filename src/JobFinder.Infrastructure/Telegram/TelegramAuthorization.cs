using Microsoft.Extensions.Options;

namespace JobFinder.Infrastructure.Telegram;

public sealed class TelegramAuthorization(IOptions<TelegramOptions> options)
{
    public bool IsAuthorized(long userId) => options.Value.Enabled && userId == options.Value.AllowedUserId;
}
