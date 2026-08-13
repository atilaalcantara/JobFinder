using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;

namespace JobFinder.Infrastructure.Telegram;

public sealed class TelegramReceiverService(
    TelegramBotGateway gateway,
    IServiceScopeFactory scopeFactory,
    ILogger<TelegramReceiverService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        gateway.GetClient().StartReceiving(HandleUpdateAsync, HandleErrorAsync, cancellationToken: stoppingToken);
        logger.LogInformation("[TELEGRAM] Receiver started; waiting for updates.");
        try { await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken).ConfigureAwait(false); }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task HandleUpdateAsync(ITelegramBotClient _, Update update, CancellationToken cancellationToken)
    {
        if (update.CallbackQuery is { From.Id: var userId, Id: var callbackId } callback)
        {
            logger.LogInformation("[TELEGRAM] Callback received. userId={UserId}", userId);
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<TelegramCallbackHandler>()
                .HandleAsync(userId, callbackId, callback.Data, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (update.Message is { From.Id: var messageUserId, Text: "/start" } message)
        {
            logger.LogInformation("[TELEGRAM] Start command received. userId={UserId}", messageUserId);
            using var scope = scopeFactory.CreateScope();
            var authorization = scope.ServiceProvider.GetRequiredService<TelegramAuthorization>();
            if (authorization.IsAuthorized(messageUserId))
            {
                await gateway.GetClient().SendMessage(message.Chat.Id, "JobFinder bot ativo.", cancellationToken: cancellationToken).ConfigureAwait(false);
                logger.LogInformation("[TELEGRAM] Start command accepted. userId={UserId}", messageUserId);
            }
            else
            {
                logger.LogWarning("[TELEGRAM] Start command ignored because the user is unauthorized. userId={UserId}", messageUserId);
            }
        }
    }

    private Task HandleErrorAsync(ITelegramBotClient client, Exception exception, HandleErrorSource source, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
            return Task.CompletedTask;

        if (exception is RequestException { InnerException: TaskCanceledException }
            || exception.Message.Contains("timed out", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogDebug("[TELEGRAM] Long polling request timed out normally; polling continues.");
            return Task.CompletedTask;
        }

        logger.LogError(exception, "[TELEGRAM] Update receiver failed. source={Source}", source);
        return Task.CompletedTask;
    }
}
