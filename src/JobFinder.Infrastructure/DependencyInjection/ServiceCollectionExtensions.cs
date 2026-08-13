using JobFinder.Application.Analysis;
using JobFinder.Application.LinkedIn;
using JobFinder.Application.Notifications;
using JobFinder.Application.Persistence;
using JobFinder.Application.Profile;
using JobFinder.Application.WebEnrichment;
using JobFinder.Infrastructure.Analysis;
using JobFinder.Infrastructure.LinkedIn;
using JobFinder.Infrastructure.LinkedIn.Client;
using JobFinder.Infrastructure.LinkedIn.Configuration;
using JobFinder.Infrastructure.LinkedIn.Parsing;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Profile;
using JobFinder.Infrastructure.Telegram;
using JobFinder.Infrastructure.WebEnrichment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Infrastructure.DependencyInjection;

/// <summary>
/// Ponto único de registro de DI para a infraestrutura do LinkedIn MCP.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTelegram(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TelegramOptions>()
            .Bind(configuration.GetSection(TelegramOptions.SectionName));
        services.AddSingleton<Microsoft.Extensions.Options.IValidateOptions<TelegramOptions>, TelegramOptionsValidator>();
        services.AddOptions<OperationalAlertsOptions>()
            .Bind(configuration.GetSection(OperationalAlertsOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.StatePath), "OperationalAlerts:StatePath must be configured.")
            .Validate(options => options.MinimumIntervalHours is >= 1 and <= 168, "OperationalAlerts:MinimumIntervalHours must be between 1 and 168.");

        services.AddSingleton<TelegramAuthorization>();
        services.AddSingleton<IJobNotificationAvailability, TelegramNotificationAvailability>();
        services.AddSingleton<TelegramBotGateway>();
        services.AddSingleton<ITelegramGateway>(sp => sp.GetRequiredService<TelegramBotGateway>());
        services.AddScoped<IJobOpportunityNotifier, TelegramJobOpportunityNotifier>();
        services.AddSingleton<ILinkedInAuthenticationAlert, TelegramLinkedInAuthenticationAlert>();
        services.AddScoped<TelegramCallbackHandler>();

        if (configuration.GetValue<bool>($"{TelegramOptions.SectionName}:Enabled"))
            services.AddHostedService<TelegramReceiverService>();

        return services;
    }

    /// <summary>
    /// Registra o cliente MCP, os parsers e o adapter de descoberta de vagas do LinkedIn.
    /// Lê a configuração da seção "LinkedInMcp" (ver <see cref="LinkedInMcpOptions"/>).
    /// </summary>
    public static IServiceCollection AddLinkedInMcpInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<LinkedInMcpOptions>()
            .Bind(configuration.GetSection(LinkedInMcpOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.Endpoint), "LinkedInMcp:Endpoint must be configured.")
            .Validate(options => options.ToolTimeoutSeconds > 0, "LinkedInMcp:ToolTimeoutSeconds must be greater than zero.")
            .Validate(options => options.MaxAttempts is >= 1 and <= 5, "LinkedInMcp:MaxAttempts must be between 1 and 5.")
            .Validate(options => options.RetryDelaySeconds is >= 0 and <= 120, "LinkedInMcp:RetryDelaySeconds must be between 0 and 120.");

        services.AddSingleton<ILinkedInMcpClient, LinkedInMcpClient>();

        services.AddSingleton<SearchPostsParser>();
        services.AddSingleton<SearchJobsParser>();
        services.AddSingleton<JobDetailsParser>();

        services.AddSingleton<ILinkedInJobDiscoveryService, LinkedInJobDiscoveryService>();
        services.AddSingleton<IPostPermalinkResolver, PostPermalinkResolver>();

        return services;
    }

    /// <summary>
    /// Registra o <see cref="JobFinderDbContext"/> (SQLite) e o repositório de oportunidades.
    /// Lê a string de conexão de "ConnectionStrings:JobFinder" — nunca hardcoded.
    /// </summary>
    public static IServiceCollection AddJobFinderPersistence(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("JobFinder")
            ?? throw new InvalidOperationException(
                "A connection string 'JobFinder' (seção ConnectionStrings) deve ser configurada.");

        services.AddDbContext<JobFinderDbContext>(options => options.UseSqlite(connectionString));
        services.AddScoped<IJobOpportunityRepository, EfJobOpportunityRepository>();

        return services;
    }

    /// <summary>
    /// Registra a leitura do candidate profile (arquivo JSON). Lê o caminho de
    /// "CandidateProfile:Path" — resolvido relativo ao content root do host quando não for
    /// absoluto (ver <see cref="IContentRootProvider"/>). NÃO registra
    /// <see cref="ICandidateProfileValidator"/> — isso é responsabilidade de
    /// JobFinder.Application (ver AddCandidateProfileValidation).
    /// </summary>
    public static IServiceCollection AddCandidateProfile(
        this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<CandidateProfileOptions>()
            .Bind(configuration.GetSection(CandidateProfileOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.Path), "CandidateProfile:Path deve ser configurado.");

        services.AddSingleton<IContentRootProvider, HostContentRootProvider>();
        services.AddSingleton<ICandidateProfileProvider, JsonCandidateProfileProvider>();

        return services;
    }

    /// <summary>
    /// Registra o analisador de oportunidades via Ollama. Lê a configuração da seção
    /// "AI:Ollama" (ver <see cref="OllamaOptions"/>). Não registra
    /// <see cref="IJobAnalysisPromptBuilder"/> — isso é responsabilidade de
    /// JobFinder.Application (ver AddJobAnalysisPromptBuilder).
    /// </summary>
    public static IServiceCollection AddOllamaJobAnalysis(
        this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<OllamaOptions>()
            .Bind(configuration.GetSection(OllamaOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.Endpoint), "AI:Ollama:Endpoint must be configured.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Model), "AI:Ollama:Model must be configured.")
            .Validate(options => options.ContextSize > 0, "AI:Ollama:ContextSize must be greater than zero.")
            .Validate(options => options.TimeoutSeconds > 0, "AI:Ollama:TimeoutSeconds must be greater than zero.")
            .Validate(options => options.MaxAttempts is >= 1 and <= 3, "AI:Ollama:MaxAttempts must be between 1 and 3.")
            .Validate(options => options.RetryDelaySeconds is >= 0 and <= 120, "AI:Ollama:RetryDelaySeconds must be between 0 and 120.");

        services.AddSingleton<OllamaSharp.IOllamaApiClient>(sp =>
        {
            var endpoint = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<OllamaOptions>>().Value.Endpoint;
            return new OllamaSharp.OllamaApiClient(new Uri(endpoint));
        });
        services.AddSingleton<IJobOpportunityAnalyzer, OllamaJobOpportunityAnalyzer>();

        return services;
    }

    /// <summary>
    /// Registra o Web Enrichment (busca + extração determinística de conteúdo de URLs
    /// externas). Lê a seção "WebEnrichment" (ver <see cref="WebEnrichmentOptions"/>). O
    /// HttpClient nomeado usa um <see cref="System.Net.Http.SocketsHttpHandler"/> com
    /// redirecionamento automático desabilitado (os redirects são resolvidos manualmente por
    /// <see cref="WebEnrichmentService"/>, para validar SSRF em cada hop) e um
    /// <c>ConnectCallback</c> que resolve DNS e valida o IP no momento exato da conexão
    /// (proteção contra DNS rebinding — ver <see cref="SsrfProtectedConnect"/>).
    /// </summary>
    public static IServiceCollection AddWebEnrichment(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<WebEnrichmentOptions>()
            .Bind(configuration.GetSection(WebEnrichmentOptions.SectionName))
            .Validate(o => o.TimeoutSeconds > 0, "WebEnrichment:TimeoutSeconds deve ser maior que zero.")
            .Validate(o => o.MaxRedirects >= 0, "WebEnrichment:MaxRedirects deve ser maior ou igual a zero.")
            .Validate(o => o.MaxContentBytes > 0, "WebEnrichment:MaxContentBytes deve ser maior que zero.")
            .Validate(o => o.MaxTextCharacters > 0, "WebEnrichment:MaxTextCharacters deve ser maior que zero.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.UserAgent), "WebEnrichment:UserAgent não pode ser vazio.");

        services.AddSingleton<IHostAddressResolver, DnsHostAddressResolver>();
        services.AddSingleton<IHtmlContentExtractor, AngleSharpHtmlContentExtractor>();

        services.AddHttpClient(WebEnrichmentService.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(sp => new System.Net.Http.SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                ConnectCallback = SsrfProtectedConnect.Create(sp.GetRequiredService<IHostAddressResolver>()),
            })
            .ConfigureHttpClient(client => client.Timeout = Timeout.InfiniteTimeSpan);

        services.AddSingleton<IWebEnrichmentService, WebEnrichmentService>();

        return services;
    }
}
