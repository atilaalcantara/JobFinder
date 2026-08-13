using Microsoft.Extensions.Hosting;

namespace JobFinder.Infrastructure.Profile;

/// <summary>Implementação real de <see cref="IContentRootProvider"/>, baseada no host ASP.NET/Generic Host.</summary>
public sealed class HostContentRootProvider(IHostEnvironment environment) : IContentRootProvider
{
    public string ContentRootPath => environment.ContentRootPath;
}
