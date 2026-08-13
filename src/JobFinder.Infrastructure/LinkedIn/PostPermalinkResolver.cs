using System.Text;
using System.Text.Json;
using JobFinder.Application.LinkedIn;
using JobFinder.Domain;
using JobFinder.Infrastructure.LinkedIn.Client;
using JobFinder.Infrastructure.LinkedIn.Models;
using Microsoft.Extensions.Logging;

namespace JobFinder.Infrastructure.LinkedIn;

/// <summary>
/// Resolves a post permalink by loading the author's profile and matching the discovered
/// post text to a uniquely returned <c>feed_post</c> reference. This is intentionally
/// conservative: ambiguous or missing matches return null rather than a wrong URL.
/// </summary>
public sealed class PostPermalinkResolver(
    ILinkedInMcpClient client,
    ILogger<PostPermalinkResolver> logger) : IPostPermalinkResolver
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };
    private const int MinimumReferenceLength = 24;

    public async Task<Uri?> TryResolveAsync(JobOpportunity opportunity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(opportunity);
        if (opportunity.Source != JobSource.LinkedInPost || opportunity.PostUrl is not null
            || opportunity.AuthorProfileUrl is null || string.IsNullOrWhiteSpace(opportunity.PostText)) return null;

        var username = TryGetUsername(opportunity.AuthorProfileUrl);
        if (username is null) return null;

        try
        {
            var result = await client.GetPersonProfileAsync(username, "posts", cancellationToken).ConfigureAwait(false);
            if (result.IsError || string.IsNullOrWhiteSpace(result.RawText)) return null;

            var payload = JsonSerializer.Deserialize<LinkedInScrapedPayload>(result.RawText, SerializerOptions);
            var post = Normalize(opportunity.PostText);
            if (payload?.References is null || post.Length == 0) return null;

            var matches = payload.References.Values.SelectMany(references => references)
                .Where(reference => string.Equals(reference.Kind, "feed_post", StringComparison.OrdinalIgnoreCase))
                .Select(reference => new { Reference = reference, Text = Normalize(reference.Text) })
                .Where(item => item.Text.Length >= MinimumReferenceLength && post.Contains(item.Text, StringComparison.Ordinal))
                .Select(item => ToAbsoluteLinkedInUri(item.Reference.Url))
                .Where(uri => uri is not null)
                .Distinct()
                .ToList();

            if (matches.Count != 1)
            {
                logger.LogInformation("[LINKEDIN] Post permalink not resolved safely. author={Author} matches={MatchCount}", username, matches.Count);
                return null;
            }

            logger.LogInformation("[LINKEDIN] Post permalink resolved. author={Author}", username);
            return matches[0];
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "[LINKEDIN] Post permalink resolution failed. author={Author}", username);
            return null;
        }
    }

    private static string? TryGetUsername(Uri profileUrl)
    {
        var parts = profileUrl.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && string.Equals(parts[0], "in", StringComparison.OrdinalIgnoreCase) ? parts[1] : null;
    }

    private static Uri? ToAbsoluteLinkedInUri(string? value) => Uri.TryCreate(value, UriKind.RelativeOrAbsolute, out var uri)
        ? uri.IsAbsoluteUri ? uri : new Uri(new Uri("https://www.linkedin.com"), uri)
        : null;

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            builder.Append(char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : ' ');
        }
        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
