using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace JobFinder.Infrastructure.Telegram;

/// <summary>Único adapter que traduz o contrato interno para Telegram.Bot.</summary>
public sealed class TelegramBotGateway(
    IOptions<TelegramOptions> options,
    ILogger<TelegramBotGateway> logger) : ITelegramGateway
{
    private ITelegramBotClient? client;

    public async Task SendAsync(long chatId, TelegramNotification notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        InlineKeyboardMarkup? markup = notification.Buttons.Count == 0
            ? null
            : new InlineKeyboardMarkup(notification.Buttons.Select(row => row
                .Select(ToInlineButton).ToArray()).ToArray());
        var configuration = options.Value;
        for (var attempt = 1; attempt <= configuration.MaxSendAttempts; attempt++)
        {
            try
            {
                await GetClient().SendMessage(new ChatId(chatId), notification.Html, ParseMode.Html, replyMarkup: markup,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException && attempt < configuration.MaxSendAttempts)
            {
                logger.LogWarning(
                    "[TELEGRAM] Send failed; retrying. attempt={Attempt}/{MaxAttempts} delaySeconds={DelaySeconds} error={Error}",
                    attempt, configuration.MaxSendAttempts, configuration.RetryDelaySeconds, ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(configuration.RetryDelaySeconds), cancellationToken).ConfigureAwait(false);
            }
        }

        throw new InvalidOperationException("The configured Telegram retry policy did not execute an attempt.");
    }

    public Task AnswerCallbackAsync(string callbackId, string? text, CancellationToken cancellationToken = default) =>
        GetClient().AnswerCallbackQuery(callbackId, text: text, cancellationToken: cancellationToken);

    public ITelegramBotClient GetClient() => client ??= new TelegramBotClient(options.Value.BotToken!);

    private static InlineKeyboardButton ToInlineButton(TelegramButton button)
    {
        if (button.Url is not null) return InlineKeyboardButton.WithUrl(button.Text, button.Url.ToString());
        if (!string.IsNullOrWhiteSpace(button.CallbackData)) return InlineKeyboardButton.WithCallbackData(button.Text, button.CallbackData);
        throw new ArgumentException("A Telegram button must have either a callback data value or a URL.", nameof(button));
    }
}
