namespace JobFinder.Infrastructure.Telegram;

public sealed class OperationalAlertsOptions
{
    public const string SectionName = "OperationalAlerts";
    public string StatePath { get; init; } = "operational-alerts.state";
    public int MinimumIntervalHours { get; init; } = 24;
}
