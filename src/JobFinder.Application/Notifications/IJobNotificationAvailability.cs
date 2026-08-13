namespace JobFinder.Application.Notifications;

/// <summary>Indica se o canal de notificação está disponível nesta execução.</summary>
public interface IJobNotificationAvailability { bool IsEnabled { get; } }
