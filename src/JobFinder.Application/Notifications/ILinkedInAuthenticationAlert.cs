namespace JobFinder.Application.Notifications;

public interface ILinkedInAuthenticationAlert
{
    Task NotifyOnceAsync(CancellationToken cancellationToken = default);
}
