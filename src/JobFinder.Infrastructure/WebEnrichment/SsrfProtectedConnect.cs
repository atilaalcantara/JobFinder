using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace JobFinder.Infrastructure.WebEnrichment;

/// <summary>
/// Constrói o <see cref="SocketsHttpHandler.ConnectCallback"/> usado para proteger contra
/// SSRF: resolve o host via <see cref="IHostAddressResolver"/> no momento exato da conexão
/// TCP e conecta diretamente ao IP validado (nunca deixa o runtime/SO resolver de novo depois
/// da validação) — isso fecha a janela de DNS rebinding (resolver → validar → *reresolver e
/// conectar* seria vulnerável a uma resposta DNS diferente na segunda resolução).
///
/// Como cada nova conexão TCP (incluindo a de cada hop de redirecionamento, já que os
/// redirecionamentos são resolvidos manualmente — ver WebEnrichmentService) passa por este
/// callback, todo o fluxo fica protegido, não apenas a URL inicial.
/// </summary>
public static class SsrfProtectedConnect
{
    private static readonly string[] BlockedHostnames = ["localhost"];

    public static Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>> Create(IHostAddressResolver hostAddressResolver) =>
        async (context, cancellationToken) =>
        {
            var address = await ValidateAsync(context.DnsEndPoint.Host, hostAddressResolver, cancellationToken).ConfigureAwait(false);

            // Conecta diretamente ao endereço já validado — nunca resolve o host de novo.
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(address, context.DnsEndPoint.Port, cancellationToken).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        };

    /// <summary>
    /// Resolve <paramref name="host"/> e valida que nenhum endereço resolvido é
    /// privado/loopback/link-local (ver <see cref="IpAddressGuard"/>), lançando
    /// <see cref="SsrfBlockedException"/> caso contrário. Retorna o primeiro endereço
    /// validado — a mesma resolução usada para validar é a usada para conectar, o que
    /// elimina a janela de DNS rebinding. Público para ser testável isoladamente, sem
    /// precisar de <see cref="System.Net.Http.HttpClient"/>/rede real.
    /// </summary>
    public static async Task<IPAddress> ValidateAsync(string host, IHostAddressResolver hostAddressResolver, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(hostAddressResolver);

        if (BlockedHostnames.Contains(host, StringComparer.OrdinalIgnoreCase))
        {
            throw new SsrfBlockedException($"O host '{host}' está bloqueado.");
        }

        IPAddress[] addresses;
        if (IPAddress.TryParse(host, out var literalAddress))
        {
            addresses = [literalAddress];
        }
        else
        {
            addresses = await hostAddressResolver.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
        }

        if (addresses.Length == 0)
        {
            throw new SsrfBlockedException($"O host '{host}' não resolveu para nenhum endereço.");
        }

        var blocked = addresses.FirstOrDefault(IpAddressGuard.IsBlocked);
        if (blocked is not null)
        {
            throw new SsrfBlockedException($"O host '{host}' resolveu para um endereço bloqueado ({blocked}).");
        }

        return addresses[0];
    }
}
