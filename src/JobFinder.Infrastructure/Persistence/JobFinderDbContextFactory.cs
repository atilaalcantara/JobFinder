using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace JobFinder.Infrastructure.Persistence;

/// <summary>
/// Permite que as ferramentas de design-time do EF Core (`dotnet ef migrations`,
/// `dotnet ef database update`) criem <see cref="JobFinderDbContext"/> sem precisar
/// subir o Worker inteiro. Usado apenas em tempo de desenvolvimento — a aplicação em
/// runtime usa a string de conexão registrada via DI (ver ServiceCollectionExtensions).
/// </summary>
public sealed class JobFinderDbContextFactory : IDesignTimeDbContextFactory<JobFinderDbContext>
{
    private const string DefaultConnectionString = "Data Source=jobfinder.db";

    public JobFinderDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("JobFinder") ?? DefaultConnectionString;

        var optionsBuilder = new DbContextOptionsBuilder<JobFinderDbContext>();
        optionsBuilder.UseSqlite(connectionString);

        return new JobFinderDbContext(optionsBuilder.Options);
    }
}
