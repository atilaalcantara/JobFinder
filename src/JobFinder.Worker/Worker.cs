using JobFinder.Application.Discovery;
using JobFinder.Application.Processing;
using JobFinder.Application.LinkedIn;
using JobFinder.Application.Notifications;
using Microsoft.Extensions.Options;

namespace JobFinder.Worker;

/// <summary>
/// Bootstrap do Worker: confirma que a DI/configuração foi montada com sucesso e,
/// opcionalmente, executa UMA descoberta ao iniciar (flag "RunDiscoveryOnStartup",
/// default <see langword="false"/> — nunca dispara scraping sem essa configuração explícita).
///
/// NÃO implementa scheduler/loop periódico nesta fase — isso será um prompt futuro. O
/// processo permanece ativo (idle) até ser encerrado.
/// </summary>
public sealed class Worker(
    ILogger<Worker> logger,
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    IOptions<SchedulingOptions> schedulingOptions,
    TimeProvider timeProvider,
    ILinkedInAuthenticationAlert authenticationAlert) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("[WORKER] Started. Bootstrap and dependency injection are ready.");

        if (configuration.GetValue<bool>("Processing:RunOnStartup"))
        {
            logger.LogInformation("[WORKER] One processing run requested at startup.");
            using var scope = scopeFactory.CreateScope();
            await RunWithAuthenticationAlertAsync(
                () => scope.ServiceProvider.GetRequiredService<IOpportunityProcessingPipeline>().RunAsync(stoppingToken),
                stoppingToken);
        }
        else if (configuration.GetValue("RunDiscoveryOnStartup", false))
        {
            logger.LogInformation("[WORKER] One discovery run requested at startup.");

            using var scope = scopeFactory.CreateScope();
            var pipeline = scope.ServiceProvider.GetRequiredService<IJobDiscoveryPipeline>();
            await RunWithAuthenticationAlertAsync(() => pipeline.RunAsync(stoppingToken), stoppingToken);
        }
        else if (schedulingOptions.Value.Enabled)
        {
            await RunDailyAsync(schedulingOptions.Value, stoppingToken);
        }
        else
        {
            logger.LogInformation("[WORKER] No startup run requested. Scheduler is not enabled.");
        }

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Encerramento normal solicitado pelo host.
        }
    }

    private async Task RunDailyAsync(SchedulingOptions schedule, CancellationToken stoppingToken)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(schedule.TimeZoneId);
        var dailyRunAt = TimeOnly.ParseExact(schedule.DailyRunAt, "HH:mm");
        logger.LogInformation("[SCHEDULER] Enabled. dailyRunAt={DailyRunAt} timeZone={TimeZoneId}", schedule.DailyRunAt, schedule.TimeZoneId);

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = timeProvider.GetUtcNow();
            var localNow = TimeZoneInfo.ConvertTime(now, timeZone);
            var todayAtRunTime = new DateTimeOffset(localNow.Date + dailyRunAt.ToTimeSpan(), localNow.Offset);
            var next = todayAtRunTime > localNow ? todayAtRunTime : todayAtRunTime.AddDays(1);
            var delay = next.ToUniversalTime() - now;
            logger.LogInformation("[SCHEDULER] Next processing run scheduled. at={NextRunUtc}", next.ToUniversalTime());
            await Task.Delay(delay, timeProvider, stoppingToken).ConfigureAwait(false);

            try
            {
                logger.LogInformation("[SCHEDULER] Starting scheduled processing run.");
                using var scope = scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IOpportunityProcessingPipeline>().RunAsync(stoppingToken);
            }
            catch (LinkedInAuthenticationRequiredException ex)
            {
                logger.LogWarning("[SCHEDULER] Scheduled run stopped because LinkedIn authentication is required. error={Error}", ex.Message);
                await authenticationAlert.NotifyOnceAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "[SCHEDULER] Scheduled processing run failed.");
            }
        }
    }

    private async Task RunWithAuthenticationAlertAsync(Func<Task> run, CancellationToken cancellationToken)
    {
        try
        {
            await run().ConfigureAwait(false);
        }
        catch (LinkedInAuthenticationRequiredException ex)
        {
            logger.LogWarning("[WORKER] Run stopped because LinkedIn authentication is required. error={Error}", ex.Message);
            await authenticationAlert.NotifyOnceAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
