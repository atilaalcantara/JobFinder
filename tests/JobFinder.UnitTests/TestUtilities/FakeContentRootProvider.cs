using JobFinder.Infrastructure.Profile;

namespace JobFinder.UnitTests.TestUtilities;

/// <summary>Duplo de teste de <see cref="IContentRootProvider"/> apontando para um diretório controlado.</summary>
internal sealed class FakeContentRootProvider(string contentRootPath) : IContentRootProvider
{
    public string ContentRootPath { get; } = contentRootPath;
}
