using JobFinder.Application.Persistence;

namespace JobFinder.Application.Notifications;

/// <summary>Entrega uma oportunidade já persistida por um canal de notificação.</summary>
public interface IJobOpportunityNotifier
{
    Task NotifyAsync(PersistedJobOpportunity opportunity, CancellationToken cancellationToken = default);
}
