using System.Text.Json;
using JobFinder.Application.Profile;
using JobFinder.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobFinder.Infrastructure.Profile;

/// <summary>
/// Implementação de <see cref="ICandidateProfileProvider"/> baseada em um arquivo JSON
/// local (<c>config/profile.json</c> por padrão).
///
/// NÃO mantém cache permanente: cada chamada de <see cref="GetAsync"/> relê e revalida o
/// arquivo do zero, para que o perfil possa ser editado manualmente sem recompilar/reiniciar
/// a aplicação.
/// </summary>
public sealed class JsonCandidateProfileProvider(
    IOptions<CandidateProfileOptions> options,
    IContentRootProvider contentRootProvider,
    ICandidateProfileValidator validator,
    ILogger<JsonCandidateProfileProvider> logger) : ICandidateProfileProvider
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<CandidateProfile> GetAsync(CancellationToken cancellationToken = default)
    {
        var path = ResolvePath();

        if (!File.Exists(path))
        {
            throw new CandidateProfileValidationException([$"Candidate profile file not found at '{path}'."]);
        }

        var json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(json))
        {
            throw new CandidateProfileValidationException([$"Candidate profile file is empty: '{path}'."]);
        }

        CandidateProfileDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<CandidateProfileDocument>(json, SerializerOptions);
        }
        catch (JsonException ex)
        {
            throw new CandidateProfileValidationException(
                [$"Candidate profile file contains invalid JSON: {ex.Message}"], ex);
        }

        if (document is null)
        {
            throw new CandidateProfileValidationException(
                ["Candidate profile file does not contain a valid profile object."]);
        }

        var validation = validator.Validate(document);
        if (!validation.IsValid)
        {
            throw new CandidateProfileValidationException(validation.Errors);
        }

        logger.LogDebug("[PROFILE] File loaded and validated. path={Path}", path);

        return CandidateProfileMapper.Map(document);
    }

    private string ResolvePath()
    {
        var configuredPath = options.Value.Path;

        return System.IO.Path.IsPathRooted(configuredPath)
            ? configuredPath
            : System.IO.Path.Combine(contentRootProvider.ContentRootPath, configuredPath);
    }
}
