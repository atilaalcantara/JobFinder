using System.Net;

namespace JobFinder.Infrastructure.WebEnrichment;

/// <summary>
/// Abstração de resolução DNS, para que a proteção contra SSRF/DNS rebinding seja testável
/// sem depender de rede real. Implementação real usa <see cref="Dns"/>; testes usam um fake.
/// </summary>
public interface IHostAddressResolver
{
    Task<IPAddress[]> GetHostAddressesAsync(string host, CancellationToken cancellationToken);
}

/// <summary>Implementação real, delegando para <see cref="Dns.GetHostAddressesAsync(string, CancellationToken)"/>.</summary>
internal sealed class DnsHostAddressResolver : IHostAddressResolver
{
    public Task<IPAddress[]> GetHostAddressesAsync(string host, CancellationToken cancellationToken) =>
        Dns.GetHostAddressesAsync(host, cancellationToken);
}
