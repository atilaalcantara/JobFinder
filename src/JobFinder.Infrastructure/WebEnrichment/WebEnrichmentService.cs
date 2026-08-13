using System.Net;
using System.Net.Http.Headers;
using System.Text;
using JobFinder.Application.WebEnrichment;
using JobFinder.Domain;
using Microsoft.Extensions.Options;

namespace JobFinder.Infrastructure.WebEnrichment;

/// <summary>
/// Implementação padrão de <see cref="IWebEnrichmentService"/>: segue redirecionamentos
/// manualmente (para validar SSRF em cada hop — ver <see cref="SsrfProtectedConnect"/>), lê o
/// corpo com limite de bytes, e extrai título/texto de HTML (via <see cref="IHtmlContentExtractor"/>)
/// ou texto plano. Nunca chama IA nem calcula score.
/// </summary>
public sealed class WebEnrichmentService(
    IHttpClientFactory httpClientFactory,
    IOptions<WebEnrichmentOptions> options,
    IHtmlContentExtractor htmlContentExtractor) : IWebEnrichmentService
{
    /// <summary>Nome do HttpClient nomeado registrado por <c>AddWebEnrichment</c>.</summary>
    public const string HttpClientName = "WebEnrichment";

    private static readonly HttpStatusCode[] RedirectStatusCodes =
    [
        HttpStatusCode.MovedPermanently,
        HttpStatusCode.Found,
        HttpStatusCode.SeeOther,
        HttpStatusCode.TemporaryRedirect,
        HttpStatusCode.PermanentRedirect,
    ];

    public async Task<WebEnrichmentResult> EnrichAsync(Uri url, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(url);

        var o = options.Value;

        if (!IsAllowedScheme(url))
        {
            return Failure(url, url, null, $"Esquema '{url.Scheme}' não é suportado (apenas http/https).");
        }

        var client = httpClientFactory.CreateClient(HttpClientName);

        // O HttpClient nomeado não tem timeout próprio (ver AddWebEnrichment) — o timeout
        // total, incluindo todos os redirecionamentos seguidos, é controlado só por aqui.
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));

        var currentUrl = url;
        var wasRedirected = false;

        for (var redirectCount = 0; ; redirectCount++)
        {
            if (!IsAllowedScheme(currentUrl))
            {
                return Failure(url, currentUrl, null, $"Redirecionamento para um esquema não suportado ('{currentUrl.Scheme}').");
            }

            HttpResponseMessage response;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, currentUrl);
                request.Headers.UserAgent.ParseAdd(o.UserAgent);
                request.Headers.Accept.ParseAdd("text/html,application/xhtml+xml,text/plain;q=0.9,*/*;q=0.1");

                response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Cancelamento externo genuíno — nunca convertido em falha estruturada silenciosa.
                throw;
            }
            catch (OperationCanceledException)
            {
                return Failure(url, currentUrl, null, $"Tempo limite de {o.TimeoutSeconds}s excedido.");
            }
            catch (HttpRequestException ex)
            {
                var blocked = FindException<SsrfBlockedException>(ex);
                return Failure(
                    url,
                    currentUrl,
                    null,
                    blocked is not null ? $"Bloqueado por proteção SSRF: {blocked.Message}" : $"Falha de conexão: {ex.Message}");
            }

            using (response)
            {
                if (RedirectStatusCodes.Contains(response.StatusCode))
                {
                    var location = response.Headers.Location;
                    if (location is null)
                    {
                        return Failure(url, currentUrl, (int)response.StatusCode, $"Redirecionamento ({(int)response.StatusCode}) sem header Location.");
                    }

                    if (redirectCount >= o.MaxRedirects)
                    {
                        return Failure(url, currentUrl, (int)response.StatusCode, $"Excedeu o limite de {o.MaxRedirects} redirecionamentos.");
                    }

                    currentUrl = location.IsAbsoluteUri ? location : new Uri(currentUrl, location);
                    wasRedirected = true;
                    continue;
                }

                return await BuildResultAsync(url, currentUrl, wasRedirected, response, o, timeoutCts.Token).ConfigureAwait(false);
            }
        }
    }

    private async Task<WebEnrichmentResult> BuildResultAsync(
        Uri originalUrl, Uri finalUrl, bool wasRedirected, HttpResponseMessage response, WebEnrichmentOptions o, CancellationToken cancellationToken)
    {
        var statusCode = (int)response.StatusCode;
        var contentType = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();

        if (statusCode is < 200 or >= 300)
        {
            return new WebEnrichmentResult
            {
                OriginalUrl = originalUrl,
                FinalUrl = finalUrl,
                WasRedirected = wasRedirected,
                FetchSucceeded = false,
                HttpStatusCode = statusCode,
                ContentType = contentType,
                FailureReason = $"O servidor respondeu com status {statusCode}.",
            };
        }

        var contentLength = response.Content.Headers.ContentLength;
        if (contentLength is { } length && length > o.MaxContentBytes)
        {
            return new WebEnrichmentResult
            {
                OriginalUrl = originalUrl,
                FinalUrl = finalUrl,
                WasRedirected = wasRedirected,
                FetchSucceeded = false,
                HttpStatusCode = statusCode,
                ContentType = contentType,
                FailureReason = $"Conteúdo excede o limite de {o.MaxContentBytes} bytes (Content-Length declarado: {length}).",
            };
        }

        if (contentType is not ("text/html" or "text/plain"))
        {
            return new WebEnrichmentResult
            {
                OriginalUrl = originalUrl,
                FinalUrl = finalUrl,
                WasRedirected = wasRedirected,
                FetchSucceeded = true,
                HttpStatusCode = statusCode,
                ContentType = contentType,
                IsHtml = false,
            };
        }

        var bytes = await ReadBoundedAsync(response.Content, o.MaxContentBytes, cancellationToken).ConfigureAwait(false);
        var rawText = GetEncoding(response.Content.Headers.ContentType).GetString(bytes);

        if (contentType == "text/html")
        {
            var extraction = await htmlContentExtractor.ExtractAsync(rawText, o.MaxTextCharacters, cancellationToken).ConfigureAwait(false);
            return new WebEnrichmentResult
            {
                OriginalUrl = originalUrl,
                FinalUrl = finalUrl,
                WasRedirected = wasRedirected,
                FetchSucceeded = true,
                HttpStatusCode = statusCode,
                ContentType = contentType,
                IsHtml = true,
                Title = extraction.Title,
                TextContent = extraction.Text,
            };
        }

        var normalized = TextNormalization.NormalizeToNull(rawText);
        return new WebEnrichmentResult
        {
            OriginalUrl = originalUrl,
            FinalUrl = finalUrl,
            WasRedirected = wasRedirected,
            FetchSucceeded = true,
            HttpStatusCode = statusCode,
            ContentType = contentType,
            IsHtml = false,
            TextContent = normalized is null ? null : TextNormalization.Truncate(normalized, o.MaxTextCharacters),
        };
    }

    /// <summary>Lê no máximo <paramref name="maxBytes"/> do corpo, sem alocar o corpo inteiro quando o servidor não declara Content-Length.</summary>
    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, long maxBytes, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        long total = 0;

        while (total < maxBytes)
        {
            var toRead = (int)Math.Min(chunk.Length, maxBytes - total);
            var read = await stream.ReadAsync(chunk.AsMemory(0, toRead), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            buffer.Write(chunk, 0, read);
            total += read;
        }

        return buffer.ToArray();
    }

    private static Encoding GetEncoding(MediaTypeHeaderValue? contentType)
    {
        if (contentType?.CharSet is { Length: > 0 } charSet)
        {
            try
            {
                return Encoding.GetEncoding(charSet);
            }
            catch (ArgumentException)
            {
                // Charset declarado mas não reconhecido pelo runtime — cai para UTF-8 abaixo.
            }
        }

        return Encoding.UTF8;
    }

    private static bool IsAllowedScheme(Uri uri) => uri.Scheme is "http" or "https";

    private static WebEnrichmentResult Failure(Uri originalUrl, Uri finalUrl, int? statusCode, string reason) => new()
    {
        OriginalUrl = originalUrl,
        FinalUrl = finalUrl,
        WasRedirected = originalUrl != finalUrl,
        FetchSucceeded = false,
        HttpStatusCode = statusCode,
        FailureReason = reason,
    };

    private static TException? FindException<TException>(Exception exception) where TException : Exception
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is TException match)
            {
                return match;
            }
        }

        return null;
    }
}
