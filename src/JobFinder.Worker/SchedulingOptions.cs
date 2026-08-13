namespace JobFinder.Worker;

public sealed class SchedulingOptions
{
    public const string SectionName = "Scheduling";
    public bool Enabled { get; init; }
    public string TimeZoneId { get; init; } = "America/Sao_Paulo";
    public string DailyRunAt { get; init; } = "06:00";
}
