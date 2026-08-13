using JobFinder.Application.Scoring;

namespace JobFinder.UnitTests.Scoring;

public sealed class SkillNormalizerTests
{
    [Theory]
    [InlineData("Postgres", "PostgreSQL")]
    [InlineData("postgres", "postgresql")]
    [InlineData("K8s", "Kubernetes")]
    [InlineData("dotnet", ".NET")]
    [InlineData(".NET Core", ".net")]
    [InlineData("ASP.NET Core", "ASP.NET Core")]
    [InlineData("  C#  ", "C#")]
    public void AreEquivalent_ReturnsTrue_ForKnownAliasesOrIdenticalSkills(string a, string b)
    {
        Assert.True(SkillNormalizer.AreEquivalent(a, b));
    }

    [Theory]
    [InlineData("C", "C++")]
    [InlineData("C", "C#")]
    [InlineData("C++", "C#")]
    [InlineData("Java", "JavaScript")]
    public void AreEquivalent_NeverCollidesSimilarButDistinctSkills(string a, string b)
    {
        Assert.False(SkillNormalizer.AreEquivalent(a, b));
    }

    [Fact]
    public void Normalize_ThrowsOnNull()
    {
        Assert.Throws<ArgumentNullException>(() => SkillNormalizer.Normalize(null!));
    }
}
