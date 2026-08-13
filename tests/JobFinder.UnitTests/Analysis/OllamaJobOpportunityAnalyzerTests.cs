using JobFinder.Application.Analysis;
using JobFinder.Domain;
using JobFinder.Infrastructure.Analysis;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OllamaSharp.Models.Chat;

namespace JobFinder.UnitTests.Analysis;

public sealed class OllamaJobOpportunityAnalyzerTests
{
    private static readonly CandidateProfile Profile = new()
    {
        Target = new CandidateTarget { Roles = ["Backend Developer"], Seniorities = [CandidateSeniority.Mid] },
        Experience = new CandidateExperience { Years = 2 },
    };

    private static readonly JobOpportunity Opportunity = new()
    {
        Source = JobSource.LinkedInJob,
        SourceId = "job-1",
        Title = "Backend Developer .NET",
        Description = "We need a .NET developer.",
    };

    private const string ValidResponseJson = """
        {
          "isJobOpportunity": true,
          "role": "Backend Developer",
          "seniority": "Mid",
          "primaryStack": ".NET",
          "requiredSkills": ["C#"],
          "preferredSkills": [],
          "minimumYearsExperience": 2,
          "workMode": "Remote",
          "brazilEligibility": "Yes",
          "summary": "Matches candidate profile.",
          "potentialMismatches": []
        }
        """;

    private static OllamaJobOpportunityAnalyzer CreateAnalyzer(
        FakeOllamaApiClient client, OllamaOptions? options = null) =>
        new(
            client,
            Options.Create(options ?? new OllamaOptions
            {
                Endpoint = "http://127.0.0.1:11434",
                Model = "gemma4:e2b-it-qat",
                Think = false,
                Temperature = 0,
                ContextSize = 4096,
                TimeoutSeconds = 30,
            }),
            new JobAnalysisPromptBuilder(),
            NullLogger<OllamaJobOpportunityAnalyzer>.Instance);

    [Fact]
    public async Task AnalyzeAsync_ReturnsMappedAnalysis_OnValidResponse()
    {
        var client = new FakeOllamaApiClient(ValidResponseJson);
        var analyzer = CreateAnalyzer(client);

        var result = await analyzer.AnalyzeAsync(Opportunity, Profile);

        Assert.True(result.IsJobOpportunity);
        Assert.Equal(JobSeniority.Mid, result.Seniority);
        Assert.Equal(WorkMode.Remote, result.WorkMode);
        Assert.Equal(BrazilEligibility.Yes, result.BrazilEligibility);
    }

    [Fact]
    public async Task AnalyzeAsync_SendsConfiguredModelThinkTemperatureAndContextSize()
    {
        var client = new FakeOllamaApiClient(ValidResponseJson);
        var options = new OllamaOptions
        {
            Endpoint = "http://127.0.0.1:11434",
            Model = "gemma4:e2b-it-qat",
            Think = false,
            Temperature = 0,
            ContextSize = 4096,
            TimeoutSeconds = 30,
        };
        var analyzer = CreateAnalyzer(client, options);

        await analyzer.AnalyzeAsync(Opportunity, Profile);

        Assert.NotNull(client.LastRequest);
        Assert.Equal("gemma4:e2b-it-qat", client.LastRequest!.Model);
        Assert.False(client.LastRequest.Stream);

        // Prova concreta de que think=false chega até a request real enviada ao Ollama.
        Assert.NotNull(client.LastRequest.Think);
        Assert.False(client.LastRequest.Think!.Value.ToBoolean());

        Assert.Equal(0f, client.LastRequest.Options?.Temperature);
        Assert.Equal(4096, client.LastRequest.Options?.NumCtx);
        Assert.NotNull(client.LastRequest.Format);
    }

    [Fact]
    public async Task AnalyzeAsync_SendsSystemAndUserMessagesFromPromptBuilder()
    {
        var client = new FakeOllamaApiClient(ValidResponseJson);
        var analyzer = CreateAnalyzer(client);

        await analyzer.AnalyzeAsync(Opportunity, Profile);

        var messages = client.LastRequest!.Messages!.ToList();
        Assert.Equal(2, messages.Count);
        Assert.Equal(ChatRole.System, messages[0].Role);
        Assert.Equal(ChatRole.User, messages[1].Role);
        Assert.Contains("Backend Developer .NET", messages[1].Content);
    }

    [Fact]
    public async Task AnalyzeAsync_SendsThinkTrue_WhenConfiguredExplicitly()
    {
        // Prova de que o valor de Think reflete de fato a configuração (não está hardcoded
        // como false na implementação) — com Think=true configurado, a request deve carregar true.
        var client = new FakeOllamaApiClient(ValidResponseJson);
        var options = new OllamaOptions
        {
            Endpoint = "http://127.0.0.1:11434",
            Model = "gemma4:e2b-it-qat",
            Think = true,
            TimeoutSeconds = 30,
        };
        var analyzer = CreateAnalyzer(client, options);

        await analyzer.AnalyzeAsync(Opportunity, Profile);

        Assert.True(client.LastRequest!.Think!.Value.ToBoolean());
    }

    [Fact]
    public async Task AnalyzeAsync_WrapsHttpRequestException()
    {
        var client = new FakeOllamaApiClient((_, _) => throw new HttpRequestException("connection refused"));
        var analyzer = CreateAnalyzer(client);

        var exception = await Assert.ThrowsAsync<JobOpportunityAnalysisException>(
            () => analyzer.AnalyzeAsync(Opportunity, Profile));
        Assert.Contains("conectar", exception.Message);
    }

    [Fact]
    public async Task AnalyzeAsync_WrapsInvalidJsonAsSchemaMismatch()
    {
        var client = new FakeOllamaApiClient("not valid json");
        var analyzer = CreateAnalyzer(client);

        var exception = await Assert.ThrowsAsync<JobOpportunityAnalysisException>(
            () => analyzer.AnalyzeAsync(Opportunity, Profile));
        Assert.Contains("schema", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AnalyzeAsync_WrapsTimeoutAsJobOpportunityAnalysisException()
    {
        var client = new FakeOllamaApiClient(async (_, ct) =>
        {
            // Simula um provedor lento que estoura o timeout configurado (não o cancelamento externo).
            await Task.Delay(50, CancellationToken.None);
            throw new OperationCanceledException(ct);
        });
        var options = new OllamaOptions
        {
            Endpoint = "http://127.0.0.1:11434",
            Model = "gemma4:e2b-it-qat",
            TimeoutSeconds = 30,
        };
        var analyzer = CreateAnalyzer(client, options);

        var exception = await Assert.ThrowsAsync<JobOpportunityAnalysisException>(
            () => analyzer.AnalyzeAsync(Opportunity, Profile, CancellationToken.None));
        Assert.Contains("timeout", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AnalyzeAsync_PropagatesExternalCancellation_WithoutWrapping()
    {
        var client = new FakeOllamaApiClient((_, ct) => throw new OperationCanceledException(ct));
        var analyzer = CreateAnalyzer(client);

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => analyzer.AnalyzeAsync(Opportunity, Profile, cts.Token));
    }

    [Fact]
    public async Task AnalyzeAsync_ThrowsOnNullOpportunity()
    {
        var analyzer = CreateAnalyzer(new FakeOllamaApiClient(ValidResponseJson));

        await Assert.ThrowsAsync<ArgumentNullException>(() => analyzer.AnalyzeAsync(null!, Profile));
    }
}
