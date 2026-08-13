namespace JobFinder.Infrastructure.Profile;

/// <summary>
/// Configuração tipada (Options Pattern) para localizar o candidate profile.
/// Mapeia a seção "CandidateProfile" do appsettings.json.
/// </summary>
public sealed class CandidateProfileOptions
{
    public const string SectionName = "CandidateProfile";

    /// <summary>
    /// Caminho do arquivo do perfil. Se relativo, é resolvido a partir de
    /// <see cref="IContentRootProvider.ContentRootPath"/> — nunca hardcoded na implementação.
    /// </summary>
    public required string Path { get; set; }
}
