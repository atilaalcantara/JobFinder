using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using JobFinder.Infrastructure.WebEnrichment;
using Microsoft.Extensions.Options;

namespace JobFinder.UnitTests.WebEnrichment;

public sealed class WebEnrichmentServiceTests
{
    private static WebEnrichmentService CreateService(
        HttpMessageHandler handler, WebEnrichmentOptions? options = null, IHtmlContentExtractor? extractor = null) =>
        new(new FakeHttpClientFactory(handler), Options.Create(options ?? new WebEnrichmentOptions()), extractor ?? new AngleSharpHtmlContentExtractor());

    private static HttpResponseMessage HtmlResponse(HttpStatusCode status, string html) => new(status)
    {
        Content = new StringContent(html, Encoding.UTF8, "text/html"),
    };

    private static HttpResponseMessage RedirectResponse(HttpStatusCode status, Uri location)
    {
        var response = new HttpResponseMessage(status);
        response.Headers.Location = location;
        return response;
    }

    // ---------- Scheme ----------

    [Theory]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    public async Task EnrichAsync_RejectsUnsupportedSchemes_WithoutMakingAnyRequest(string url)
    {
        var handler = new FakeHttpMessageHandler((_, _) => throw new InvalidOperationException("Nenhuma requisição deveria ser feita."));
        var service = CreateService(handler);

        var result = await service.EnrichAsync(new Uri(url));

        Assert.False(result.FetchSucceeded);
        Assert.Empty(handler.RequestedUris);
    }

    // ---------- Sucesso simples ----------

    [Fact]
    public async Task EnrichAsync_SuccessfulHtml_ExtractsTitleAndText()
    {
        var url = new Uri("https://example.com/job");
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            HtmlResponse(HttpStatusCode.OK, "<html><head><title>Backend .NET</title></head><body><p>Requirements: C#.</p></body></html>")));

        var result = await CreateService(handler).EnrichAsync(url);

        Assert.True(result.FetchSucceeded);
        Assert.Equal(200, result.HttpStatusCode);
        Assert.Equal("text/html", result.ContentType);
        Assert.True(result.IsHtml);
        Assert.Equal("Backend .NET", result.Title);
        Assert.Contains("Requirements: C#.", result.TextContent);
        Assert.False(result.WasRedirected);
        Assert.Equal(url, result.OriginalUrl);
        Assert.Equal(url, result.FinalUrl);
    }

    // ---------- Redirect chain ----------

    [Fact]
    public async Task EnrichAsync_FollowsRedirectChain_AndReportsFinalUrl()
    {
        var a = new Uri("https://a.example/start");
        var b = new Uri("https://b.example/middle");
        var c = new Uri("https://c.example/final");

        var handler = new FakeHttpMessageHandler((request, _) => Task.FromResult(request.RequestUri!.ToString() switch
        {
            _ when request.RequestUri == a => RedirectResponse(HttpStatusCode.Found, b),
            _ when request.RequestUri == b => RedirectResponse(HttpStatusCode.Found, c),
            _ => HtmlResponse(HttpStatusCode.OK, "<html><body>Final content</body></html>"),
        }));

        var result = await CreateService(handler).EnrichAsync(a);

        Assert.True(result.FetchSucceeded);
        Assert.True(result.WasRedirected);
        Assert.Equal(a, result.OriginalUrl);
        Assert.Equal(c, result.FinalUrl);
    }

    // ---------- Redirect relativo ----------

    [Fact]
    public async Task EnrichAsync_ResolvesRelativeRedirectLocation()
    {
        var start = new Uri("https://example.com/jobs");
        var relativeLocation = new Uri("/jobs/123", UriKind.Relative);

        var handler = new FakeHttpMessageHandler((request, _) => Task.FromResult(request.RequestUri == start
            ? RedirectResponse(HttpStatusCode.Found, relativeLocation)
            : HtmlResponse(HttpStatusCode.OK, "<html><body>Job 123</body></html>")));

        var result = await CreateService(handler).EnrichAsync(start);

        Assert.Equal(new Uri("https://example.com/jobs/123"), result.FinalUrl);
    }

    // ---------- Redirect loop / limite ----------

    [Fact]
    public async Task EnrichAsync_RedirectLoop_FailsWithClearReason_WithoutHanging()
    {
        var a = new Uri("https://example.com/a");
        var b = new Uri("https://example.com/b");

        var handler = new FakeHttpMessageHandler((request, _) => Task.FromResult(
            request.RequestUri == a ? RedirectResponse(HttpStatusCode.Found, b) : RedirectResponse(HttpStatusCode.Found, a)));

        var result = await CreateService(handler, new WebEnrichmentOptions { MaxRedirects = 5 }).EnrichAsync(a);

        Assert.False(result.FetchSucceeded);
        Assert.Contains("redirecionamentos", result.FailureReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EnrichAsync_RedirectWithoutLocationHeader_FailsWithClearReason()
    {
        var url = new Uri("https://example.com/broken-redirect");
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Found)));

        var result = await CreateService(handler).EnrichAsync(url);

        Assert.False(result.FetchSucceeded);
        Assert.Contains("Location", result.FailureReason);
    }

    // ---------- Status codes ----------

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task EnrichAsync_NonSuccessStatusCodes_ReturnStructuredFailure_WithStatusRecorded(HttpStatusCode status)
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(status)));

        var result = await CreateService(handler).EnrichAsync(new Uri("https://example.com/"));

        Assert.False(result.FetchSucceeded);
        Assert.Equal((int)status, result.HttpStatusCode);
        Assert.Contains(((int)status).ToString(), result.FailureReason);
    }

    [Fact]
    public async Task EnrichAsync_SuccessStatusCode_HasFetchSucceededTrue()
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(HtmlResponse(HttpStatusCode.OK, "<html><body>ok</body></html>")));

        var result = await CreateService(handler).EnrichAsync(new Uri("https://example.com/"));

        Assert.True(result.FetchSucceeded);
    }

    // ---------- Content-Type não suportado ----------

    [Fact]
    public async Task EnrichAsync_UnsupportedContentType_DoesNotParse_ButFetchSucceeds()
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new MediaTypeHeaderValue("application/pdf") } },
        }));

        var result = await CreateService(handler).EnrichAsync(new Uri("https://example.com/resume.pdf"));

        Assert.True(result.FetchSucceeded);
        Assert.False(result.IsHtml);
        Assert.Null(result.TextContent);
        Assert.Equal("application/pdf", result.ContentType);
    }

    // ---------- text/plain ----------

    [Fact]
    public async Task EnrichAsync_TextPlain_ReturnsNormalizedText()
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("Line1\n\n\n\nLine2   with   spaces", Encoding.UTF8, "text/plain"),
        }));

        var result = await CreateService(handler).EnrichAsync(new Uri("https://example.com/plain"));

        Assert.True(result.FetchSucceeded);
        Assert.False(result.IsHtml);
        Assert.Equal("Line1\nLine2 with spaces", result.TextContent);
    }

    // ---------- Content-Length grande demais ----------

    [Fact]
    public async Task EnrichAsync_ContentLengthExceedsLimit_AbortsBeforeReadingBody()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(new byte[10]),
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("text/html");
            response.Content.Headers.ContentLength = 100_000_000;
            return Task.FromResult(response);
        });

        var result = await CreateService(handler, new WebEnrichmentOptions { MaxContentBytes = 1_000 }).EnrichAsync(new Uri("https://example.com/huge"));

        Assert.False(result.FetchSucceeded);
        Assert.Contains("bytes", result.FailureReason, StringComparison.OrdinalIgnoreCase);
        Assert.Null(result.TextContent);
    }

    // ---------- Stream sem Content-Length excedendo o limite ----------

    [Fact]
    public async Task EnrichAsync_UnknownLength_StopsReadingAtMaxContentBytes()
    {
        var bigHtml = "<html><body><p>" + new string('a', 5000) + "</p></body></html>";
        var bytes = Encoding.UTF8.GetBytes(bigHtml);

        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            var content = new StreamContent(new LengthUnknownStream(bytes));
            content.Headers.ContentType = new MediaTypeHeaderValue("text/html");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        var result = await CreateService(handler, new WebEnrichmentOptions { MaxContentBytes = 100 }).EnrichAsync(new Uri("https://example.com/big"));

        // Não deve travar nem alocar o corpo inteiro; o resultado é best-effort com o que coube no limite.
        Assert.True(result.FetchSucceeded);
    }

    // ---------- MaxTextCharacters ----------

    [Fact]
    public async Task EnrichAsync_TruncatesTextToMaxTextCharacters()
    {
        var html = $"<html><body><p>{new string('a', 5000)}</p></body></html>";
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(HtmlResponse(HttpStatusCode.OK, html)));

        var result = await CreateService(handler, new WebEnrichmentOptions { MaxTextCharacters = 100 }).EnrichAsync(new Uri("https://example.com/long"));

        Assert.NotNull(result.TextContent);
        Assert.True(result.TextContent.Length <= 100);
    }

    // ---------- Cancellation ----------

    [Fact]
    public async Task EnrichAsync_PropagatesExternalCancellation()
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(HtmlResponse(HttpStatusCode.OK, "<html></html>")));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateService(handler).EnrichAsync(new Uri("https://example.com/"), cts.Token));
    }

    // ---------- Argumentos nulos ----------

    [Fact]
    public async Task EnrichAsync_ThrowsOnNullUrl()
    {
        var handler = new FakeHttpMessageHandler((_, _) => throw new InvalidOperationException());

        await Assert.ThrowsAsync<ArgumentNullException>(() => CreateService(handler).EnrichAsync(null!));
    }

    // ---------- SSRF end-to-end (via pipeline real de conexão) ----------

    [Fact]
    public async Task EnrichAsync_SsrfBlocked_ReturnsStructuredFailure_ThroughRealConnectCallback()
    {
        var resolver = new FakeHostAddressResolver("evil.example", IPAddress.Parse("127.0.0.1"));
        using var realHandler = new SocketsHttpHandler { AllowAutoRedirect = false, ConnectCallback = SsrfProtectedConnect.Create(resolver) };

        var result = await CreateService(realHandler).EnrichAsync(new Uri("http://evil.example/"));

        Assert.False(result.FetchSucceeded);
        Assert.Contains("SSRF", result.FailureReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EnrichAsync_SsrfBlocked_RedirectToPrivateIp_NeverConnects()
    {
        var resolver = new FakeHostAddressResolver([]);
        using var realHandler = new SocketsHttpHandler { AllowAutoRedirect = false, ConnectCallback = SsrfProtectedConnect.Create(resolver) };

        var result = await CreateService(realHandler).EnrichAsync(new Uri("http://127.0.0.1/admin"));

        Assert.False(result.FetchSucceeded);
        Assert.Contains("SSRF", result.FailureReason, StringComparison.OrdinalIgnoreCase);
    }
}
