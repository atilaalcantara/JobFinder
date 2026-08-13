namespace JobFinder.Infrastructure.Telegram;

public sealed class TelegramOptions
{
    public const string SectionName = "Telegram";

    public bool Enabled { get; init; }
    public string? BotToken { get; init; }
    public long AllowedUserId { get; init; }
    public int MaxSendAttempts { get; init; } = 3;
    public int RetryDelaySeconds { get; init; } = 3;
}
