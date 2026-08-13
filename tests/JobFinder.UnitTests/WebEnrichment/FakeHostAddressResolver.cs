using System.Net;
using JobFinder.Infrastructure.WebEnrichment;

namespace JobFinder.UnitTests.WebEnrichment;

/// <summary>Fake de <see cref="IHostAddressResolver"/> para testar SSRF/DNS rebinding sem rede real.</summary>
internal sealed class FakeHostAddressResolver(Dictionary<string, IPAddress[]> hostsToAddresses) : IHostAddressResolver
{
    public FakeHostAddressResolver(string host, params IPAddress[] addresses)
        : this(new Dictionary<string, IPAddress[]>(StringComparer.OrdinalIgnoreCase) { [host] = addresses })
    {
    }

    public Task<IPAddress[]> GetHostAddressesAsync(string host, CancellationToken cancellationToken) =>
        Task.FromResult(hostsToAddresses.TryGetValue(host, out var addresses) ? addresses : []);
}
