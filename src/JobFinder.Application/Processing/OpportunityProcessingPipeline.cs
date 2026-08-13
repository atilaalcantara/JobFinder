using JobFinder.Application.Analysis;
using JobFinder.Application.Discovery;
using JobFinder.Application.LinkedIn;
using JobFinder.Application.Notifications;
using JobFinder.Application.Persistence;
using JobFinder.Application.Profile;
using JobFinder.Application.Scoring;
using JobFinder.Application.WebEnrichment;
using JobFinder.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Diagnostics;

namespace JobFinder.Application.Processing;

public sealed class OpportunityProcessingPipeline(
    IJobDiscoveryPipeline discovery,
    IPostPermalinkResolver postPermalinkResolver,
    IJobOpportunityRepository repository,
    ICandidateProfileProvider profileProvider,
    IWebEnrichmentService enrichment,
    IEnrichmentUrlSelector urlSelector,
    IJobOpportunityAnalyzer analyzer,
    IJobOpportunityScorer scorer,
    IJobNotificationPolicy notificationPolicy,
    IJobOpportunityNotifier notifier,
    IJobNotificationAvailability notificationAvailability,
    IOptions<ProcessingOptions> options,
    ILogger<OpportunityProcessingPipeline> logger) : IOpportunityProcessingPipeline
{
    public async Task<ProcessingRunResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        logger.LogInformation("[PROCESSING] Started. minimumScore={MinimumScore} maxNotifications={MaxNotifications}", options.Value.MinimumScore, options.Value.MaxNotificationsPerRun);
        var discoveryResult = await discovery.RunAsync(cancellationToken).ConfigureAwait(false);
        var pending = await repository.ListPendingForProcessingAsync(cancellationToken).ConfigureAwait(false);
        var profile = await profileProvider.GetAsync(cancellationToken).ConfigureAwait(false);
        var result = new ProcessingRunResult { Discovery = discoveryResult, SelectedForProcessing = pending.Count };
        List<(PersistedJobOpportunity Opportunity, JobOpportunityScore Score)> candidates = [];
        logger.LogInformation("[PROCESSING] Pending opportunities selected. count={PendingCount}", pending.Count);

        foreach (var persisted in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var input = persisted.Opportunity;
            var url = urlSelector.Select(input);
            if (url is not null)
            {
                try
                {
                    var enriched = await enrichment.EnrichAsync(url, cancellationToken).ConfigureAwait(false);
                    if (enriched.FetchSucceeded && !string.IsNullOrWhiteSpace(enriched.TextContent))
                    {
                        input = Compose(input, enriched.TextContent);
                        result = result with { Enriched = result.Enriched + 1 };
                    }
                    else logger.LogWarning("[PROCESSING] Enrichment unavailable. opportunityId={OpportunityId} reason={Reason}", persisted.Id, enriched.FailureReason);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning("[PROCESSING] Enrichment failed; source content will be used. opportunityId={OpportunityId} error={Error}", persisted.Id, ex.Message);
                }
            }

            JobOpportunityAnalysis analysis;
            try
            {
                analysis = await analyzer.AnalyzeAsync(input, profile, cancellationToken).ConfigureAwait(false);
                result = result with { Analyzed = result.Analyzed + 1 };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("[PROCESSING] Analysis failed. opportunityId={OpportunityId} error={Error}", persisted.Id, ex.Message);
                result = result with { AnalysisFailed = result.AnalysisFailed + 1 };
                continue;
            }

            if (!analysis.IsJobOpportunity)
            {
                logger.LogInformation("[PROCESSING] Opportunity rejected. opportunityId={OpportunityId} sourceId={SourceId} decision=not_a_job", persisted.Id, persisted.Opportunity.SourceId);
                result = result with { NotJob = result.NotJob + 1 };
                continue;
            }
            if (profile.Preferences.MaximumJobSeniority is { } maximumSeniority
                && analysis.Seniority != JobSeniority.Unknown
                && analysis.Seniority > maximumSeniority)
            {
                logger.LogInformation("[PROCESSING] Opportunity rejected. opportunityId={OpportunityId} sourceId={SourceId} seniority={Seniority} maximumJobSeniority={MaximumJobSeniority} decision=above_maximum_seniority", persisted.Id, persisted.Opportunity.SourceId, analysis.Seniority, maximumSeniority);
                result = result with { AboveMaximumSeniority = result.AboveMaximumSeniority + 1 };
                continue;
            }
            JobOpportunityScore score;
            try { score = scorer.Score(analysis, profile); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("[PROCESSING] Scoring failed. opportunityId={OpportunityId} error={Error}", persisted.Id, ex.Message);
                result = result with { AnalysisFailed = result.AnalysisFailed + 1 };
                continue;
            }
            if (!score.IsEligible)
            {
                logger.LogInformation("[PROCESSING] Opportunity rejected. opportunityId={OpportunityId} sourceId={SourceId} score={Score} decision=ineligible components={Components} warnings={Warnings}", persisted.Id, persisted.Opportunity.SourceId, score.Score, FormatComponents(score), FormatValues(score.Warnings));
                result = result with { Ineligible = result.Ineligible + 1 };
                continue;
            }
            if (!notificationPolicy.ShouldNotify(score))
            {
                logger.LogInformation("[PROCESSING] Opportunity deferred. opportunityId={OpportunityId} sourceId={SourceId} score={Score} threshold={Threshold} decision=below_threshold components={Components} missingRequired={MissingRequired} missingPreferred={MissingPreferred}", persisted.Id, persisted.Opportunity.SourceId, score.Score, options.Value.MinimumScore, FormatComponents(score), FormatValues(score.MissingRequiredSkills), FormatValues(score.MissingPreferredSkills));
                result = result with { BelowThreshold = result.BelowThreshold + 1 };
                continue;
            }
            var notificationOpportunity = await ResolvePostPermalinkAsync(persisted, cancellationToken).ConfigureAwait(false);
            logger.LogInformation("[PROCESSING] Opportunity approved. opportunityId={OpportunityId} sourceId={SourceId} score={Score} components={Components}", notificationOpportunity.Id, notificationOpportunity.Opportunity.SourceId, score.Score, FormatComponents(score));
            candidates.Add((notificationOpportunity, score));
        }

        result = result with { CandidatesForNotification = candidates.Count };
        if (!notificationAvailability.IsEnabled)
        {
            result = result with { NotificationDisabled = candidates.Count };
            logger.LogInformation("[PROCESSING] Completed. elapsedMs={ElapsedMs} selected={Selected} analyzed={Analyzed} analysisFailed={AnalysisFailed} notJob={NotJob} ineligible={Ineligible} aboveMaximumSeniority={AboveMaximumSeniority} belowThreshold={BelowThreshold} approved={Approved} notified=0 notificationsDisabled={NotificationsDisabled}", stopwatch.ElapsedMilliseconds, result.SelectedForProcessing, result.Analyzed, result.AnalysisFailed, result.NotJob, result.Ineligible, result.AboveMaximumSeniority, result.BelowThreshold, result.CandidatesForNotification, result.NotificationDisabled);
            return result;
        }

        var successes = 0;
        foreach (var candidate in candidates.OrderByDescending(x => x.Score.Score)
                     .ThenByDescending(x => x.Opportunity.Opportunity.PublishedAt ?? DateTimeOffset.MinValue)
                     .ThenBy(x => x.Opportunity.FirstSeenAt).ThenBy(x => x.Opportunity.Id))
        {
            if (successes >= options.Value.MaxNotificationsPerRun) break;
            try
            {
                await notifier.NotifyAsync(candidate.Opportunity, cancellationToken).ConfigureAwait(false);
                successes++;
                result = result with { Notified = result.Notified + 1 };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("[PROCESSING] Notification failed. opportunityId={OpportunityId} error={Error}", candidate.Opportunity.Id, ex.Message);
                result = result with { NotificationFailed = result.NotificationFailed + 1 };
            }
        }
        logger.LogInformation("[PROCESSING] Completed. elapsedMs={ElapsedMs} selected={Selected} analyzed={Analyzed} analysisFailed={AnalysisFailed} notJob={NotJob} ineligible={Ineligible} aboveMaximumSeniority={AboveMaximumSeniority} belowThreshold={BelowThreshold} approved={Approved} notified={Notified} notificationFailed={NotificationFailed}", stopwatch.ElapsedMilliseconds, result.SelectedForProcessing, result.Analyzed, result.AnalysisFailed, result.NotJob, result.Ineligible, result.AboveMaximumSeniority, result.BelowThreshold, result.CandidatesForNotification, result.Notified, result.NotificationFailed);
        return result;
    }

    private static JobOpportunity Compose(JobOpportunity source, string text) => source with
    {
        Description = string.Join("\n\n", new[] { source.Description, source.PostText, "External context:\n" + text }.Where(x => !string.IsNullOrWhiteSpace(x)))
    };

    private async Task<PersistedJobOpportunity> ResolvePostPermalinkAsync(PersistedJobOpportunity persisted, CancellationToken cancellationToken)
    {
        var postUrl = await postPermalinkResolver.TryResolveAsync(persisted.Opportunity, cancellationToken).ConfigureAwait(false);
        if (postUrl is null) return persisted;

        var updated = persisted with { Opportunity = persisted.Opportunity with { PostUrl = postUrl } };
        await repository.UpdateAsync(updated, cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return updated;
    }

    private static string FormatComponents(JobOpportunityScore score) => string.Join(
        ",",
        score.Components.Select(component => $"{component.Name}={component.Earned.ToString(CultureInfo.InvariantCulture)}/{component.Maximum.ToString(CultureInfo.InvariantCulture)}({component.Status})"));

    private static string FormatValues(IReadOnlyList<string> values) => values.Count == 0 ? "none" : string.Join(",", values);
}
