using JobFinder.Application.Scoring;

namespace JobFinder.UnitTests.Scoring;

public sealed class StackFamilyNormalizerTests
{
    [Theory]
    [InlineData("C#", ".NET")]
    [InlineData("ASP.NET Core", ".NET")]
    [InlineData(".NET 8", ".NET 8")] // não reconhecido literalmente (contém a versão) - devolve como veio
    [InlineData("Spring Boot", "Java")]
    [InlineData("Java", "Java")]
    [InlineData("Node.js", "Node.js")]
    [InlineData("NestJS", "Node.js")]
    [InlineData("Python", "Python")]
    [InlineData("Django", "Python")]
    [InlineData("Go", "Go")]
    [InlineData("Golang", "Go")]
    [InlineData("PHP", "PHP")] // não está no dicionário - devolve como veio (não é uma lista fechada)
    public void ToFamily_MapsKnownTechnologiesToFamily(string input, string expectedFamily)
    {
        Assert.Equal(expectedFamily, StackFamilyNormalizer.ToFamily(input));
    }

    [Fact]
    public void AreSameFamily_TreatsCSharpAndAspNetCoreAsDotNet()
    {
        Assert.True(StackFamilyNormalizer.AreSameFamily("C#", "ASP.NET Core"));
    }

    [Fact]
    public void AreSameFamily_JavaAndDotNetAreNotTheSameFamily()
    {
        Assert.False(StackFamilyNormalizer.AreSameFamily("Java", ".NET"));
    }

    [Fact]
    public void AreSameFamily_InfrastructureToolsOnly_AreNotAFamily()
    {
        // Ferramentas/infra isoladas nunca definem uma família de implementação.
        Assert.False(StackFamilyNormalizer.AreSameFamily("AWS", "Docker"));
        Assert.False(StackFamilyNormalizer.AreSameFamily("Kubernetes", "PostgreSQL"));
    }

    [Fact]
    public void ToFamily_ThrowsOnNull()
    {
        Assert.Throws<ArgumentNullException>(() => StackFamilyNormalizer.ToFamily(null!));
    }
}
