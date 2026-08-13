namespace JobFinder.Application.Processing;

public sealed class ProcessingOptions
{
    public const string SectionName = "Processing";
    public int MinimumScore { get; init; } = 70;
    public int MaxNotificationsPerRun { get; init; } = 10;
    public bool RunOnStartup { get; init; }
}
