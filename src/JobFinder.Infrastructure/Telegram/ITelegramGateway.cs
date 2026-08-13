namespace JobFinder.Infrastructure.Telegram;

/// <summary>One Telegram inline button: either a callback to JobFinder or an external URL.</summary>
public sealed record TelegramButton(string Text, string? CallbackData = null, Uri? Url = null);
public sealed record TelegramNotification(string Html, IReadOnlyList<IReadOnlyList<TelegramButton>> Buttons);

public interface ITelegramGateway
{
    Task SendAsync(long chatId, TelegramNotification notification, CancellationToken cancellationToken = default);
    Task AnswerCallbackAsync(string callbackId, string? text, CancellationToken cancellationToken = default);
}
