using System.Net;
using JobFinder.Infrastructure.WebEnrichment;

namespace JobFinder.UnitTests.WebEnrichment;

public sealed class IpAddressGuardTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("127.255.255.255")]
    [InlineData("10.0.0.1")]
    [InlineData("10.255.255.255")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.168.0.1")]
    [InlineData("192.168.255.255")]
    [InlineData("169.254.0.1")]
    [InlineData("169.254.169.254")] // metadata endpoint (AWS/GCP/Azure)
    [InlineData("0.0.0.0")]
    public void IsBlocked_ReturnsTrue_ForPrivateOrReservedIPv4(string ip)
    {
        Assert.True(IpAddressGuard.IsBlocked(IPAddress.Parse(ip)));
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("1.1.1.1")]
    [InlineData("172.15.255.255")] // logo abaixo de 172.16.0.0/12
    [InlineData("172.32.0.0")] // logo acima de 172.16.0.0/12
    [InlineData("192.167.255.255")]
    [InlineData("11.0.0.1")]
    public void IsBlocked_ReturnsFalse_ForPublicIPv4(string ip)
    {
        Assert.False(IpAddressGuard.IsBlocked(IPAddress.Parse(ip)));
    }

    [Theory]
    [InlineData("::1")]
    [InlineData("fc00::1")]
    [InlineData("fd00::1")]
    [InlineData("fe80::1")]
    public void IsBlocked_ReturnsTrue_ForPrivateOrReservedIPv6(string ip)
    {
        Assert.True(IpAddressGuard.IsBlocked(IPAddress.Parse(ip)));
    }

    [Theory]
    [InlineData("2001:4860:4860::8888")] // Google public DNS
    [InlineData("2606:4700:4700::1111")] // Cloudflare public DNS
    public void IsBlocked_ReturnsFalse_ForPublicIPv6(string ip)
    {
        Assert.False(IpAddressGuard.IsBlocked(IPAddress.Parse(ip)));
    }

    [Fact]
    public void IsBlocked_UnwrapsIPv4MappedIPv6_BeforeChecking()
    {
        // ::ffff:127.0.0.1 é a forma IPv4-mapeada-em-IPv6 do loopback — não pode ser um bypass.
        var mapped = IPAddress.Parse("::ffff:127.0.0.1");

        Assert.True(IpAddressGuard.IsBlocked(mapped));
    }

    [Fact]
    public void IsBlocked_ThrowsOnNull()
    {
        Assert.Throws<ArgumentNullException>(() => IpAddressGuard.IsBlocked(null!));
    }
}
