using System.Text.Json;
using JobFinder.Infrastructure.LinkedIn.Models;

namespace JobFinder.UnitTests.Fixtures;

/// <summary>
/// Carrega os fixtures reais e sanitizados do spike de contrato do LinkedIn MCP
/// (copiados para o diretório de saída a partir de docs/linkedin-mcp/*.json).
/// </summary>
internal static class FixtureLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    public static LinkedInScrapedPayload LoadSearchPosts() => Load("search-posts-example.json");

    public static LinkedInScrapedPayload LoadSearchJobs() => Load("search-jobs-example.json");

    public static LinkedInScrapedPayload LoadJobDetails() => Load("job-details-example.json");

    private static LinkedInScrapedPayload Load(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName);
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<LinkedInScrapedPayload>(json, SerializerOptions)
            ?? throw new InvalidOperationException($"Fixture '{fileName}' desserializou como null.");
    }
}
