using JobFinder.Application.Scoring;

namespace JobFinder.UnitTests.Scoring;

public sealed class RoleMatcherTests
{
    [Fact]
    public void BestSimilarity_ExactMatch_ReturnsOne()
    {
        var similarity = RoleMatcher.BestSimilarity("Backend Developer", ["Backend Developer"]);

        Assert.Equal(1m, similarity);
    }

    [Fact]
    public void BestSimilarity_EngineerIsTreatedAsSynonymOfDeveloper()
    {
        var similarity = RoleMatcher.BestSimilarity("Backend Engineer", ["Backend Developer"]);

        Assert.Equal(1m, similarity);
    }

    [Fact]
    public void BestSimilarity_PortugueseDesenvolvedorIsTreatedAsSynonymOfDeveloper()
    {
        var similarity = RoleMatcher.BestSimilarity("Desenvolvedor Backend", ["Backend Developer"]);

        Assert.Equal(1m, similarity);
    }

    [Fact]
    public void BestSimilarity_DotNetBackendDeveloper_HasFullMatchAgainstDotNetDeveloperTarget()
    {
        var similarity = RoleMatcher.BestSimilarity(".NET Backend Developer", [".NET Developer", "Backend Developer"]);

        Assert.True(similarity > 0.5m);
    }

    [Fact]
    public void BestSimilarity_TakesBestAmongMultipleTargetRoles()
    {
        var similarity = RoleMatcher.BestSimilarity("Backend Developer", ["Frontend Developer", "Backend Developer"]);

        Assert.Equal(1m, similarity);
    }

    [Fact]
    public void BestSimilarity_UnrelatedRole_ReturnsZero()
    {
        var similarity = RoleMatcher.BestSimilarity("Data Scientist", ["Backend Developer", ".NET Developer"]);

        Assert.Equal(0m, similarity);
    }

    [Fact]
    public void BestSimilarity_ReturnsZero_WhenNoTargetRoles()
    {
        var similarity = RoleMatcher.BestSimilarity("Backend Developer", []);

        Assert.Equal(0m, similarity);
    }

    [Fact]
    public void BestSimilarity_ThrowsOnNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => RoleMatcher.BestSimilarity(null!, ["Backend Developer"]));
        Assert.Throws<ArgumentNullException>(() => RoleMatcher.BestSimilarity("Backend Developer", null!));
    }
}
