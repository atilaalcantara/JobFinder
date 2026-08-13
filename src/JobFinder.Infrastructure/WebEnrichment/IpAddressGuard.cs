using System.Net;
using System.Net.Sockets;

namespace JobFinder.Infrastructure.WebEnrichment;

/// <summary>
/// Verifica se um <see cref="IPAddress"/> pertence a uma faixa privada/loopback/link-local/
/// reservada — usado para bloquear SSRF (Server-Side Request Forgery). Função pura e
/// testável sem rede real.
///
/// Faixas bloqueadas (IPv4): 0.0.0.0/8, 10.0.0.0/8, 127.0.0.0/8, 169.254.0.0/16,
/// 172.16.0.0/12, 192.168.0.0/16. Faixas bloqueadas (IPv6): ::1 (loopback), fc00::/7
/// (unique local), fe80::/10 (link-local). Endereços IPv4 mapeados em IPv6
/// (<c>::ffff:x.x.x.x</c>) são desembrulhados antes da checagem, para que essa forma não
/// vire um bypass das regras de IPv4.
/// </summary>
public static class IpAddressGuard
{
    private static readonly (byte[] Prefix, int Bits)[] BlockedIPv4Ranges =
    [
        ([0, 0, 0, 0], 8),
        ([10, 0, 0, 0], 8),
        ([127, 0, 0, 0], 8),
        ([169, 254, 0, 0], 16),
        ([172, 16, 0, 0], 12),
        ([192, 168, 0, 0], 16),
    ];

    private static readonly (byte[] Prefix, int Bits)[] BlockedIPv6Ranges =
    [
        (IPAddress.Parse("fc00::").GetAddressBytes(), 7),
        (IPAddress.Parse("fe80::").GetAddressBytes(), 10),
    ];

    public static bool IsBlocked(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily switch
        {
            AddressFamily.InterNetwork => IsInAnyRange(address.GetAddressBytes(), BlockedIPv4Ranges),
            AddressFamily.InterNetworkV6 => IPAddress.IsLoopback(address) || IsInAnyRange(address.GetAddressBytes(), BlockedIPv6Ranges),

            // Família de endereço desconhecida: bloqueia por segurança (fail-safe).
            _ => true,
        };
    }

    private static bool IsInAnyRange(byte[] address, (byte[] Prefix, int Bits)[] ranges) =>
        ranges.Any(r => IsInRange(address, r.Prefix, r.Bits));

    private static bool IsInRange(byte[] address, byte[] prefix, int bits)
    {
        var fullBytes = bits / 8;
        for (var i = 0; i < fullBytes; i++)
        {
            if (address[i] != prefix[i])
            {
                return false;
            }
        }

        var remainingBits = bits % 8;
        if (remainingBits == 0)
        {
            return true;
        }

        var mask = (byte)(0xFF << (8 - remainingBits));
        return (address[fullBytes] & mask) == (prefix[fullBytes] & mask);
    }
}
