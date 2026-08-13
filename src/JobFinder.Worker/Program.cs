using JobFinder.Application.DependencyInjection;
using JobFinder.Application.Profile;
using JobFinder.Infrastructure.Analysis;
using JobFinder.Infrastructure.DependencyInjection;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Telegram;
using JobFinder.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

// Production secrets are mounted as Docker secret files. Double underscores in
// file names map to configuration section separators (Telegram__BotToken, etc.).
builder.Configuration.AddKeyPerFile(
    builder.Configuration["Secrets:Directory"] ?? "/run/secrets",
    optional: true);

builder.Services.AddLinkedInMcpInfrastructure(builder.Configuration);
builder.Services.AddJobFinderPersistence(builder.Configuration);
builder.Services.AddJobDiscoveryPipeline(builder.Configuration);
builder.Services.AddCandidateProfileValidation();
builder.Services.AddCandidateProfile(builder.Configuration);
builder.Services.AddJobAnalysisPromptBuilder();
builder.Services.AddOllamaJobAnalysis(builder.Configuration);
builder.Services.AddWebEnrichment(builder.Configuration);
builder.Services.AddJobScoring(builder.Configuration);
builder.Services.AddOpportunityProcessingPipeline(builder.Configuration);
builder.Services.AddTelegram(builder.Configuration);
builder.Services.AddOptions<SchedulingOptions>()
    .Bind(builder.Configuration.GetSection(SchedulingOptions.SectionName))
    .Validate(options => TimeOnly.TryParseExact(options.DailyRunAt, "HH:mm", out _), "Scheduling:DailyRunAt must use HH:mm.")
    .Validate(options => TryFindTimeZone(options.TimeZoneId), "Scheduling:TimeZoneId is invalid.");
builder.Services.AddHostedService<Worker>();

var host = builder.Build();

// Aplica migrations pendentes automaticamente (idempotente) antes de qualquer discovery.
using (var migrationScope = host.Services.CreateScope())
{
    var dbContext = migrationScope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
    dbContext.Database.Migrate();
}

// Fail-fast: carrega e valida o candidate profile uma vez no startup. Um profile.json
// quebrado deve impedir a aplicação de subir, com um erro claro (não uma stack trace obscura).
using (var profileScope = host.Services.CreateScope())
{
    var profileLogger = profileScope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CandidateProfile");
    var profileProvider = profileScope.ServiceProvider.GetRequiredService<ICandidateProfileProvider>();

    try
    {
        var profile = await profileProvider.GetAsync();
        var skillCount = profile.Skills.Strong.Count + profile.Skills.Experienced.Count + profile.Skills.Familiar.Count;

        profileLogger.LogInformation(
            "[PROFILE] Loaded. targetRoles={RoleCount} seniorities={SeniorityCount} skills={SkillCount}",
            profile.Target.Roles.Count,
            profile.Target.Seniorities.Count,
            skillCount);
    }
    catch (CandidateProfileValidationException ex)
    {
        profileLogger.LogCritical("{Message}", ex.Message);
        throw;
    }
}

// Fail-fast: valida a configuracao do Ollama (AI:Ollama) no startup, sem chamar o
// servidor de fato (apenas toca IOptions<OllamaOptions>.Value para disparar as regras
// de .Validate() registradas em AddOllamaJobAnalysis).
using (var ollamaScope = host.Services.CreateScope())
{
    var ollamaLogger = ollamaScope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AI.Ollama");

    try
    {
        var ollamaOptions = ollamaScope.ServiceProvider.GetRequiredService<IOptions<OllamaOptions>>().Value;

        ollamaLogger.LogInformation(
            "[OLLAMA] Configuration loaded. endpoint={Endpoint} model={Model} think={Think} temperature={Temperature} contextSize={ContextSize} timeoutSeconds={TimeoutSeconds}",
            ollamaOptions.Endpoint,
            ollamaOptions.Model,
            ollamaOptions.Think,
            ollamaOptions.Temperature,
            ollamaOptions.ContextSize,
            ollamaOptions.TimeoutSeconds);
    }
    catch (OptionsValidationException ex)
    {
        ollamaLogger.LogCritical("{Message}", string.Join(" ", ex.Failures));
        throw;
    }
}

using (var telegramScope = host.Services.CreateScope())
{
    var telegramLogger = telegramScope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Telegram");
    try
    {
        var telegramOptions = telegramScope.ServiceProvider.GetRequiredService<IOptions<TelegramOptions>>().Value;
        telegramLogger.LogInformation("[TELEGRAM] Configuration loaded. enabled={Enabled} allowedUserId={AllowedUserId}", telegramOptions.Enabled, telegramOptions.AllowedUserId);
    }
    catch (OptionsValidationException ex)
    {
        telegramLogger.LogCritical("Telegram configuration invalid: {Message}", string.Join(" ", ex.Failures));
        throw;
    }
}

host.Run();

static bool TryFindTimeZone(string timeZoneId)
{
    try { _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); return true; }
    catch (TimeZoneNotFoundException) { return false; }
    catch (InvalidTimeZoneException) { return false; }
}
