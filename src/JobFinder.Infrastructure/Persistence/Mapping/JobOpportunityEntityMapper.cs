using System.Text.Json;
using JobFinder.Application.Persistence;
using JobFinder.Domain;
using JobFinder.Infrastructure.Persistence.Entities;

namespace JobFinder.Infrastructure.Persistence.Mapping;

/// <summary>
/// Converte entre <see cref="PersistedJobOpportunity"/> (modelo agnóstico de EF, usado pela
/// Application) e <see cref="JobOpportunityEntity"/> (entidade EF Core real).
/// </summary>
internal static class JobOpportunityEntityMapper
{
    private static readonly JsonSerializerOptions JsonOptions = new();

    public static JobOpportunityEntity ToNewEntity(PersistedJobOpportunity persisted)
    {
        var entity = new JobOpportunityEntity
        {
            Id = Guid.NewGuid(),
            Fingerprint = persisted.Fingerprint,
        };

        ApplyUpdates(entity, persisted);
        return entity;
    }

    /// <summary>Copia todos os campos atualizáveis de <paramref name="persisted"/> para a entidade rastreada.</summary>
    public static void ApplyUpdates(JobOpportunityEntity entity, PersistedJobOpportunity persisted)
    {
        var opportunity = persisted.Opportunity;

        entity.Source = opportunity.Source;
        entity.SourceId = opportunity.SourceId;
        entity.Title = opportunity.Title;
        entity.Company = opportunity.Company;
        entity.Location = opportunity.Location;
        entity.Description = opportunity.Description;
        entity.PostText = opportunity.PostText;
        entity.PostUrl = opportunity.PostUrl?.ToString();
        entity.JobUrl = opportunity.JobUrl?.ToString();
        entity.ApplyUrl = opportunity.ApplyUrl?.ToString();
        entity.AuthorName = opportunity.AuthorName;
        entity.AuthorHeadline = opportunity.AuthorHeadline;
        entity.AuthorProfileUrl = opportunity.AuthorProfileUrl?.ToString();
        entity.PublishedAt = opportunity.PublishedAt;
        entity.PublishedAgoRaw = opportunity.PublishedAgoRaw;
        entity.ExternalUrlsJson = JsonSerializer.Serialize(opportunity.ExternalUrls.Select(u => u.ToString()), JsonOptions);
        entity.ContactEmailsJson = JsonSerializer.Serialize(opportunity.ContactEmails, JsonOptions);
        entity.Status = persisted.Status;
        entity.FirstSeenAt = persisted.FirstSeenAt;
        entity.LastSeenAt = persisted.LastSeenAt;
        entity.NotifiedAt = persisted.NotifiedAt;
        entity.CreatedAt = persisted.CreatedAt;
        entity.UpdatedAt = persisted.UpdatedAt;
    }

    public static PersistedJobOpportunity ToPersisted(JobOpportunityEntity entity)
    {
        var opportunity = new JobOpportunity
        {
            Source = entity.Source,
            SourceId = entity.SourceId,
            Title = entity.Title,
            Company = entity.Company,
            Location = entity.Location,
            Description = entity.Description,
            PostText = entity.PostText,
            PostUrl = TryParseUri(entity.PostUrl),
            JobUrl = TryParseUri(entity.JobUrl),
            ApplyUrl = TryParseUri(entity.ApplyUrl),
            AuthorName = entity.AuthorName,
            AuthorHeadline = entity.AuthorHeadline,
            AuthorProfileUrl = TryParseUri(entity.AuthorProfileUrl),
            PublishedAt = entity.PublishedAt,
            PublishedAgoRaw = entity.PublishedAgoRaw,
            ExternalUrls = DeserializeUris(entity.ExternalUrlsJson),
            ContactEmails = DeserializeStrings(entity.ContactEmailsJson),
        };

        return new PersistedJobOpportunity
        {
            Id = entity.Id,
            Fingerprint = entity.Fingerprint,
            Opportunity = opportunity,
            Status = entity.Status,
            FirstSeenAt = entity.FirstSeenAt,
            LastSeenAt = entity.LastSeenAt,
            NotifiedAt = entity.NotifiedAt,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt,
        };
    }

    private static Uri? TryParseUri(string? value) =>
        !string.IsNullOrWhiteSpace(value) && Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null;

    private static IReadOnlyCollection<Uri> DeserializeUris(string json)
    {
        var values = DeserializeStrings(json);
        List<Uri> uris = [];
        foreach (var value in values)
        {
            var uri = TryParseUri(value);
            if (uri is not null)
            {
                uris.Add(uri);
            }
        }

        return uris;
    }

    private static IReadOnlyCollection<string> DeserializeStrings(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
