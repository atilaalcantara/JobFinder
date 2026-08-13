using System.Net;
using JobFinder.Infrastructure.WebEnrichment;

namespace JobFinder.UnitTests.WebEnrichment;

public sealed class SsrfProtectedConnectTests
{
    [Fact]
    public async Task ValidateAsync_AllowsPublicIpLiteral()
    {
        var resolver = new FakeHostAddressResolver([]);

        var address = await SsrfProtectedConnect.ValidateAsync("8.8.8.8", resolver, CancellationToken.None);

        Assert.Equal(IPAddress.Parse("8.8.8.8"), address);
    }

    [Fact]
    public async Task ValidateAsync_AllowsHostnameResolvingToPublicIp()
    {
        var resolver = new FakeHostAddressResolver("public.example", IPAddress.Parse("8.8.8.8"));

        var address = await SsrfProtectedConnect.ValidateAsync("public.example", resolver, CancellationToken.None);

        Assert.Equal(IPAddress.Parse("8.8.8.8"), address);
    }

    [Fact]
    public async Task ValidateAsync_BlocksLocalhostHostnameLiteral()
    {
        var resolver = new FakeHostAddressResolver([]);

        await Assert.ThrowsAsync<SsrfBlockedException>(() => SsrfProtectedConnect.ValidateAsync("localhost", resolver, CancellationToken.None));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.0.0.1")]
    [InlineData("192.168.1.1")]
    [InlineData("172.16.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("::1")]
    [InlineData("fc00::1")]
    [InlineData("fe80::1")]
    public async Task ValidateAsync_BlocksPrivateIpLiteral(string ip)
    {
        var resolver = new FakeHostAddressResolver([]);

        await Assert.ThrowsAsync<SsrfBlockedException>(() => SsrfProtectedConnect.ValidateAsync(ip, resolver, CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_DnsRebinding_BlocksHostnameResolvingToPrivateIp()
    {
        var resolver = new FakeHostAddressResolver("evil.example", IPAddress.Parse("127.0.0.1"));

        var exception = await Assert.ThrowsAsync<SsrfBlockedException>(
            () => SsrfProtectedConnect.ValidateAsync("evil.example", resolver, CancellationToken.None));

        Assert.Contains("evil.example", exception.Message);
    }

    [Fact]
    public async Task ValidateAsync_DnsRebinding_BlocksWhenAnyResolvedAddressIsPrivate()
    {
        // Um host que resolve para um IP público E um privado deve ser bloqueado — não basta
        // que o primeiro endereço resolvido seja público.
        var resolver = new FakeHostAddressResolver("evil.example", IPAddress.Parse("8.8.8.8"), IPAddress.Parse("127.0.0.1"));

        await Assert.ThrowsAsync<SsrfBlockedException>(
            () => SsrfProtectedConnect.ValidateAsync("evil.example", resolver, CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_BlocksHostname_WhenDnsResolvesToNoAddresses()
    {
        var resolver = new FakeHostAddressResolver("unresolvable.example", []);

        await Assert.ThrowsAsync<SsrfBlockedException>(
            () => SsrfProtectedConnect.ValidateAsync("unresolvable.example", resolver, CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_ThrowsOnNullOrEmptyHost()
    {
        var resolver = new FakeHostAddressResolver([]);

        await Assert.ThrowsAsync<ArgumentException>(() => SsrfProtectedConnect.ValidateAsync("", resolver, CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_ThrowsOnNullResolver()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => SsrfProtectedConnect.ValidateAsync("example.com", null!, CancellationToken.None));
    }
}
