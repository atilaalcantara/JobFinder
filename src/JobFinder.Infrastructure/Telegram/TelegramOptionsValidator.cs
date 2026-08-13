using Microsoft.Extensions.Options;

namespace JobFinder.Infrastructure.Telegram;

public sealed class TelegramOptionsValidator : IValidateOptions<TelegramOptions>
{
    public ValidateOptionsResult Validate(string? name, TelegramOptions options)
    {
        if (!options.Enabled) return ValidateOptionsResult.Success;
        if (string.IsNullOrWhiteSpace(options.BotToken)) return ValidateOptionsResult.Fail("Telegram:BotToken deve ser configurado quando Telegram:Enabled=true.");
        if (options.AllowedUserId <= 0) return ValidateOptionsResult.Fail("Telegram:AllowedUserId must be greater than zero when Telegram is enabled.");
        if (options.MaxSendAttempts is < 1 or > 5) return ValidateOptionsResult.Fail("Telegram:MaxSendAttempts must be between 1 and 5.");
        return options.RetryDelaySeconds is < 0 or > 60
            ? ValidateOptionsResult.Fail("Telegram:RetryDelaySeconds must be between 0 and 60.")
            : ValidateOptionsResult.Success;
    }
}
