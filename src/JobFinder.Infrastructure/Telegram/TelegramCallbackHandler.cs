using JobFinder.Application.Persistence;

namespace JobFinder.Infrastructure.Telegram;

public sealed class TelegramCallbackHandler(
    TelegramAuthorization authorization,
    IJobOpportunityRepository repository,
    ITelegramGateway gateway,
    TimeProvider timeProvider)
{
    public async Task HandleAsync(long userId, string callbackId, string? data, CancellationToken cancellationToken = default)
    {
        if (!authorization.IsAuthorized(userId)) return;
        if (!TelegramCallbackParser.TryParse(data, out var callback))
        {
            await gateway.AnswerCallbackAsync(callbackId, "Ação inválida.", cancellationToken).ConfigureAwait(false);
            return;
        }

        var parsedCallback = callback!;

        var opportunity = await repository.FindByIdAsync(parsedCallback.OpportunityId, cancellationToken).ConfigureAwait(false);
        if (opportunity is null)
        {
            await gateway.AnswerCallbackAsync(callbackId, "Oportunidade não encontrada.", cancellationToken).ConfigureAwait(false);
            return;
        }

        if (opportunity.Status != parsedCallback.Status)
        {
            await repository.UpdateStatusAsync(opportunity.Id, parsedCallback.Status, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        await gateway.AnswerCallbackAsync(callbackId, parsedCallback.Action == TelegramCallbackAction.Save ? "Salva." : "Descartada.", cancellationToken).ConfigureAwait(false);
    }
}
