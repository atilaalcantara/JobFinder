namespace JobFinder.Infrastructure.Profile;

/// <summary>
/// Abstração mínima ("equivalente" a <see cref="Microsoft.Extensions.Hosting.IHostEnvironment"/>,
/// mas fácil de simular em testes) usada para resolver caminhos relativos configurados
/// (ex: <c>config/profile.json</c>) de forma previsível, independentemente de onde o
/// processo foi iniciado (dotnet run, IDE, futuro container Docker).
/// </summary>
public interface IContentRootProvider
{
    string ContentRootPath { get; }
}
