using JobFinder.Application.Profile;
using JobFinder.Domain;
using JobFinder.Infrastructure.Profile;
using JobFinder.UnitTests.TestUtilities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobFinder.UnitTests.Profile;

/// <summary>
/// Testes do provider contra o filesystem REAL (diretório temporário isolado por teste) —
/// valida resolução de path, releitura sem cache, e as mensagens de erro para arquivo
/// ausente/vazio/JSON inválido.
/// </summary>
public sealed class JsonCandidateProfileProviderTests : IDisposable
{
    private readonly string _tempDirectory;

    public JsonCandidateProfileProviderTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "jobfinder-profile-tests-" + Guid.NewGuid());
        Directory.CreateDirectory(_tempDirectory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private const string ValidProfileJson = """
        {
          "target": { "roles": ["Backend Developer"], "seniorities": ["mid"] },
          "experience": { "years": 2.5 },
          "skills": { "strong": ["C#"], "experienced": ["PostgreSQL"], "familiar": ["Angular"] },
          "preferences": { "remotePreferred": true }
        }
        """;

    private JsonCandidateProfileProvider CreateProvider(string relativeOrAbsolutePath) => new(
        Options.Create(new CandidateProfileOptions { Path = relativeOrAbsolutePath }),
        new FakeContentRootProvider(_tempDirectory),
        new CandidateProfileValidator(),
        NullLogger<JsonCandidateProfileProvider>.Instance);

    private string WriteProfile(string content, string fileName = "profile.json")
    {
        var path = Path.Combine(_tempDirectory, fileName);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public async Task GetAsync_ValidProfile_ReturnsTypedModel()
    {
        WriteProfile(ValidProfileJson);
        var provider = CreateProvider("profile.json");

        var profile = await provider.GetAsync();

        Assert.Equal(["Backend Developer"], profile.Target.Roles);
        Assert.Equal([CandidateSeniority.Mid], profile.Target.Seniorities);
        Assert.Equal(2.5m, profile.Experience.Years);
        Assert.Equal(["C#"], profile.Skills.Strong);
        Assert.Equal(["PostgreSQL"], profile.Skills.Experienced);
        Assert.Equal(["Angular"], profile.Skills.Familiar);
        Assert.True(profile.Preferences.RemotePreferred);
    }

    [Fact]
    public async Task GetAsync_MissingFile_ThrowsWithClearMessage()
    {
        var provider = CreateProvider("does-not-exist.json");

        var ex = await Assert.ThrowsAsync<CandidateProfileValidationException>(() => provider.GetAsync());

        Assert.Contains("not found", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetAsync_EmptyFile_ThrowsWithClearMessage()
    {
        WriteProfile(string.Empty);
        var provider = CreateProvider("profile.json");

        var ex = await Assert.ThrowsAsync<CandidateProfileValidationException>(() => provider.GetAsync());

        Assert.Contains("empty", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetAsync_InvalidJson_ThrowsAndMentionsJsonProblem()
    {
        WriteProfile("{ this is not valid json ");
        var provider = CreateProvider("profile.json");

        var ex = await Assert.ThrowsAsync<CandidateProfileValidationException>(() => provider.GetAsync());

        Assert.Contains("JSON", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetAsync_SemanticallyInvalidProfile_ThrowsWithValidationErrors()
    {
        WriteProfile("""{ "target": { "roles": [], "seniorities": ["mid"] }, "experience": { "years": 1 } }""");
        var provider = CreateProvider("profile.json");

        var ex = await Assert.ThrowsAsync<CandidateProfileValidationException>(() => provider.GetAsync());

        Assert.NotEmpty(ex.Errors);
    }

    [Fact]
    public async Task GetAsync_CalledTwiceAfterFileChanges_RereadsFileInsteadOfCaching()
    {
        WriteProfile("""{ "target": { "roles": ["Role A"], "seniorities": ["mid"] }, "experience": { "years": 1 } }""");
        var provider = CreateProvider("profile.json");

        var first = await provider.GetAsync();
        Assert.Equal(["Role A"], first.Target.Roles);

        WriteProfile("""{ "target": { "roles": ["Role B"], "seniorities": ["senior"] }, "experience": { "years": 3 } }""");
        var second = await provider.GetAsync();

        Assert.Equal(["Role B"], second.Target.Roles);
        Assert.Equal(CandidateSeniority.Senior, second.Target.Seniorities[0]);
    }

    [Fact]
    public async Task GetAsync_RelativePath_ResolvesAgainstContentRoot()
    {
        Directory.CreateDirectory(Path.Combine(_tempDirectory, "config"));
        File.WriteAllText(Path.Combine(_tempDirectory, "config", "profile.json"), ValidProfileJson);

        var provider = CreateProvider("config/profile.json");

        var profile = await provider.GetAsync();

        Assert.Equal(["Backend Developer"], profile.Target.Roles);
    }
}
