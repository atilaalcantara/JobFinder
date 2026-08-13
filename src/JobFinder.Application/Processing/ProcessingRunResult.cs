using JobFinder.Application.Discovery;

namespace JobFinder.Application.Processing;

public sealed record ProcessingRunResult
{
    public required DiscoveryRunResult Discovery { get; init; }
    public int SelectedForProcessing { get; init; }
    public int Enriched { get; init; }
    public int Analyzed { get; init; }
    public int AnalysisFailed { get; init; }
    public int NotJob { get; init; }
    public int Ineligible { get; init; }
    public int AboveMaximumSeniority { get; init; }
    public int BelowThreshold { get; init; }
    public int CandidatesForNotification { get; init; }
    public int Notified { get; init; }
    public int NotificationFailed { get; init; }
    public int NotificationDisabled { get; init; }
}
