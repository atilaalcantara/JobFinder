namespace JobFinder.Infrastructure.WebEnrichment;

/// <summary>
/// Sinaliza que uma conexão foi recusada pela proteção contra SSRF (host bloqueado
/// explicitamente, ou resolvido — via DNS, no momento real da conexão, para prevenir DNS
/// rebinding — para um endereço privado/loopback/link-local).
/// </summary>
public sealed class SsrfBlockedException(string message) : Exception(message);
