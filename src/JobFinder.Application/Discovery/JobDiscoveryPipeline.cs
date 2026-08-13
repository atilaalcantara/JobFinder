using JobFinder.Application.LinkedIn;
using JobFinder.Application.Persistence;
using JobFinder.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;

namespace JobFinder.Application.Discovery;

/// <summary>
/// Implementação padrão de <see cref="IJobDiscoveryPipeline"/>.
///
/// Resiliência: falha em UMA query (posts ou jobs) não derruba a execução — é registrada em
/// <see cref="DiscoveryRunResult.FailedQueries"/> e as demais seguem normalmente. O mesmo vale
/// para falha ao processar um item individual (idade/fingerprint) — contabilizada em
/// <see cref="DiscoveryRunResult.FailedItems"/>. Já uma falha do repositório (banco) NÃO é
/// capturada aqui: propaga como erro crítico, pois nesse ponto não há garantia de que o
/// restante da execução possa continuar de forma consistente.
/// </summary>
public sealed class JobDiscoveryPipeline(
    ILinkedInJobDiscoveryService linkedIn,
    IOpportunityAgePolicy agePolicy,
    IOpportunityFingerprintService fingerprintService,
    IJobOpportunityRepository repository,
    IOptions<DiscoveryOptions> options,
    TimeProvider timeProvider,
    ILogger<JobDiscoveryPipeline> logger) : IJobDiscoveryPipeline
{
    // The source-side recency filter limits scraping volume. The exact age rule is still
    // enforced internally because LinkedIn timestamps can be relative or incomplete.
    private const string PostsRecencyFilter = "past-week";
    private const string JobsRecencyFilter = "past_week";

    public async Task<DiscoveryRunResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var discoveryOptions = options.Value;

        logger.LogInformation(
            "[DISCOVERY] Started. postQueries={PostQueryCount} jobQueries={JobQueryCount} maximumAgeDays={MaximumAgeDays} maxPagesPerQuery={MaxPagesPerQuery} jobExperienceLevel={JobExperienceLevel} jobWorkType={JobWorkType}",
            discoveryOptions.PostQueries.Count, discoveryOptions.JobQueries.Count, discoveryOptions.MaximumAgeDays,
            discoveryOptions.MaxPagesPerQuery, discoveryOptions.JobExperienceLevel, discoveryOptions.JobWorkType);

        List<string> failedQueries = [];

        var posts = await RunQueriesAsync(
            discoveryOptions.PostQueries,
            query => linkedIn.SearchPostsAsync(new SearchPostsQuery(query, DatePosted: PostsRecencyFilter, MaxPages: discoveryOptions.MaxPagesPerQuery), cancellationToken),
            "search_posts",
            failedQueries,
            cancellationToken).ConfigureAwait(false);

        var jobs = await RunQueriesAsync(
            discoveryOptions.JobQueries,
            query => linkedIn.SearchJobsAsync(new SearchJobsQuery(
                query,
                MaxPages: discoveryOptions.MaxPagesPerQuery,
                DatePosted: JobsRecencyFilter,
                JobType: discoveryOptions.JobType,
                ExperienceLevel: discoveryOptions.JobExperienceLevel,
                WorkType: discoveryOptions.JobWorkType,
                SortBy: discoveryOptions.JobSortBy), cancellationToken),
            "search_jobs",
            failedQueries,
            cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "[DISCOVERY] Search complete. postsFound={PostsFound} jobsFound={JobsFound} failedQueries={FailedQueries}",
            posts.Count, jobs.Count, failedQueries.Count);

        var rejectedByAge = 0;
        var newOpportunities = 0;
        var existingOpportunities = 0;
        var failedItems = 0;
        // Os resultados de queries diferentes podem conter a mesma oportunidade. Como os
        // inserts são confirmados apenas ao fim do batch, consultar somente o banco não
        // detecta duplicatas já adicionadas ao ChangeTracker nesta mesma execução.
        HashSet<string> fingerprintsSeenInRun = new(StringComparer.Ordinal);

        foreach (var opportunity in posts.Concat(jobs))
        {
            string fingerprint;
            try
            {
                var assessment = agePolicy.Assess(opportunity);
                if (!assessment.IsWithinMaximumAge)
                {
                    rejectedByAge++;
                    continue;
                }

                fingerprint = fingerprintService.ComputeFingerprint(opportunity);
                if (!fingerprintsSeenInRun.Add(fingerprint))
                {
                    logger.LogDebug("[DISCOVERY] Duplicate within this run skipped. fingerprint={Fingerprint}", fingerprint);
                    continue;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failedItems++;
                logger.LogWarning("[DISCOVERY] Opportunity skipped because age or fingerprint evaluation failed. error={Error}", ex.Message);
                continue;
            }

            // A partir daqui só há interação com o repositório: uma falha de banco é crítica
            // e propaga (não é capturada), pois compromete a consistência do restante da execução.
            var now = timeProvider.GetUtcNow();
            var existing = await repository.FindByFingerprintAsync(fingerprint, cancellationToken).ConfigureAwait(false);

            if (existing is null)
            {
                await repository.AddAsync(new PersistedJobOpportunity
                {
                    Fingerprint = fingerprint,
                    Opportunity = opportunity,
                    Status = OpportunityStatus.Discovered,
                    FirstSeenAt = now,
                    LastSeenAt = now,
                    NotifiedAt = null,
                    CreatedAt = now,
                    UpdatedAt = now,
                }, cancellationToken).ConfigureAwait(false);

                newOpportunities++;
            }
            else
            {
                var merged = JobOpportunityMerger.Merge(existing.Opportunity, opportunity);

                await repository.UpdateAsync(existing with
                {
                    Opportunity = merged,
                    LastSeenAt = now,
                    UpdatedAt = now,
                }, cancellationToken).ConfigureAwait(false);

                existingOpportunities++;
            }
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "[DISCOVERY] Completed. elapsedMs={ElapsedMs} rejectedByAge={Rejected} new={New} existing={Existing} failedItems={Failed} failedQueries={FailedQueries}",
            stopwatch.ElapsedMilliseconds, rejectedByAge, newOpportunities, existingOpportunities, failedItems, failedQueries.Count);

        return new DiscoveryRunResult(
            PostsFound: posts.Count,
            JobsFound: jobs.Count,
            RejectedByAge: rejectedByAge,
            NewOpportunities: newOpportunities,
            ExistingOpportunities: existingOpportunities,
            FailedItems: failedItems,
            FailedQueries: failedQueries);
    }

    private async Task<List<JobOpportunity>> RunQueriesAsync(
        IReadOnlyList<string> queries,
        Func<string, Task<IReadOnlyCollection<JobOpportunity>>> execute,
        string toolName,
        List<string> failedQueries,
        CancellationToken cancellationToken)
    {
        List<JobOpportunity> results = [];

        foreach (var query in queries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var items = await execute(query).ConfigureAwait(false);
                results.AddRange(items);
                logger.LogDebug("[DISCOVERY] Query completed. tool={ToolName} query={Query} items={Count}", toolName, query, items.Count);
            }
            catch (LinkedInAuthenticationRequiredException)
            {
                throw;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failedQueries.Add($"{toolName}:{query}");
                logger.LogWarning("[DISCOVERY] Query failed. tool={ToolName} query={Query} error={Error}", toolName, query, ex.Message);
            }
        }

        return results;
    }
}
