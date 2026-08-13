using System.Text.Json.Serialization;

namespace JobFinder.Infrastructure.LinkedIn.Models;

/// <summary>
/// Uma referência (link interno do LinkedIn) encontrada dentro de uma seção scraped.
/// Formato confirmado no spike: <c>kind</c> é sempre "person", "job" ou "company";
/// <c>url</c> é sempre relativo ao domínio linkedin.com (ex: "/jobs/view/{id}/").
/// </summary>
public sealed class LinkedInReference
{
    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("context")]
    public string? Context { get; set; }
}
