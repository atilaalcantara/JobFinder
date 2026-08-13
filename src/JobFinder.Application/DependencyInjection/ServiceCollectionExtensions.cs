using JobFinder.Application.Analysis;
using JobFinder.Application.Discovery;
using JobFinder.Application.Profile;
using JobFinder.Application.Processing;
using JobFinder.Application.Scoring;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace JobFinder.Application.DependencyInjection;

/// <summary>
/// Registro de DI para os serviços de discovery da Application (sem nenhuma
/// dependência de infraestrutura — MCP e EF Core são conectados via as
/// interfaces <see cref="Application.LinkedIn.ILinkedInJobDiscoveryService"/> e
/// <see cref="Application.Persistence.IJobOpportunityRepository"/>, registradas em Infrastructure).
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddJobDiscoveryPipeline(
        this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<DiscoveryOptions>()
            .Bind(configuration.GetSection(DiscoveryOptions.SectionName))
            .Validate(options => options.MaximumAgeDays > 0, "Discovery:MaximumAgeDays must be greater than zero.")
            .Validate(options => options.MaxPagesPerQuery is >= 1 and <= 10, "Discovery:MaxPagesPerQuery must be between 1 and 10.");

        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton<IOpportunityAgePolicy, OpportunityAgePolicy>();
        services.AddSingleton<IOpportunityFingerprintService, OpportunityFingerprintService>();
        services.AddScoped<IJobDiscoveryPipeline, JobDiscoveryPipeline>();

        return services;
    }

    /// <summary>
    /// Registra a validação (pura, sem dependência de infraestrutura) do candidate profile.
    /// A leitura/desserialização do arquivo é registrada separadamente por
    /// JobFinder.Infrastructure (ver AddCandidateProfile).
    /// </summary>
    public static IServiceCollection AddCandidateProfileValidation(this IServiceCollection services)
    {
        services.TryAddSingleton<ICandidateProfileValidator, CandidateProfileValidator>();

        return services;
    }

    /// <summary>
    /// Registra o prompt builder (puro, sem dependência de infraestrutura) usado pela
    /// análise de oportunidades via IA. A chamada real ao provedor (Ollama) é registrada
    /// separadamente por JobFinder.Infrastructure (ver AddOllamaJobAnalysis).
    /// </summary>
    public static IServiceCollection AddJobAnalysisPromptBuilder(this IServiceCollection services)
    {
        services.TryAddSingleton<IJobAnalysisPromptBuilder, JobAnalysisPromptBuilder>();

        return services;
    }

    /// <summary>
    /// Registra o Scoring Engine determinístico (puro, sem dependência de IA/Infrastructure).
    /// Lê pesos/frações opcionalmente da seção "Scoring" do appsettings.json (ver
    /// <see cref="ScoringOptions"/>) — na ausência dela, os defaults documentados na Fase 5
    /// são usados. Fail-fast via <see cref="ScoringOptionsValidator"/> se a configuração for inválida.
    /// </summary>
    public static IServiceCollection AddJobScoring(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ScoringOptions>().Bind(configuration.GetSection(ScoringOptions.SectionName));
        services.TryAddSingleton<IValidateOptions<ScoringOptions>, ScoringOptionsValidator>();
        services.TryAddSingleton<IJobOpportunityScorer, JobOpportunityScorer>();

        return services;
    }

    public static IServiceCollection AddOpportunityProcessingPipeline(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ProcessingOptions>().Bind(configuration.GetSection(ProcessingOptions.SectionName));
        services.TryAddSingleton<IValidateOptions<ProcessingOptions>, ProcessingOptionsValidator>();
        services.TryAddSingleton<IEnrichmentUrlSelector, EnrichmentUrlSelector>();
        services.AddScoped<IJobNotificationPolicy>(sp => new JobNotificationPolicy(sp.GetRequiredService<IOptions<ProcessingOptions>>().Value));
        services.AddScoped<IOpportunityProcessingPipeline, OpportunityProcessingPipeline>();
        return services;
    }
}
