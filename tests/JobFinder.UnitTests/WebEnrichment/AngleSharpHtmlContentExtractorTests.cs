using JobFinder.Infrastructure.WebEnrichment;

namespace JobFinder.UnitTests.WebEnrichment;

public sealed class AngleSharpHtmlContentExtractorTests
{
    private readonly AngleSharpHtmlContentExtractor _extractor = new();

    [Fact]
    public async Task ExtractAsync_ExtractsTitleAndRemovesScriptAndStyle()
    {
        const string html = """
            <html>
            <head>
            <title>Backend .NET Developer</title>
            <style>body { color: red; }</style>
            <script>alert('hi');</script>
            </head>
            <body>
            <h1>Backend .NET Developer</h1>
            <p>Requirements: C#, ASP.NET Core.</p>
            </body>
            </html>
            """;

        var result = await _extractor.ExtractAsync(html, maxTextCharacters: 10_000, CancellationToken.None);

        Assert.Equal("Backend .NET Developer", result.Title);
        Assert.NotNull(result.Text);
        Assert.Contains("Requirements: C#, ASP.NET Core.", result.Text);
        Assert.DoesNotContain("alert(", result.Text);
        Assert.DoesNotContain("color: red", result.Text);
    }

    [Fact]
    public async Task ExtractAsync_RemovesNoscriptAndSvg()
    {
        const string html = """
            <html><body>
            <noscript>Enable JavaScript</noscript>
            <svg><text>chart data</text></svg>
            <p>Real content here.</p>
            </body></html>
            """;

        var result = await _extractor.ExtractAsync(html, 10_000, CancellationToken.None);

        Assert.NotNull(result.Text);
        Assert.Contains("Real content here.", result.Text);
        Assert.DoesNotContain("Enable JavaScript", result.Text);
        Assert.DoesNotContain("chart data", result.Text);
    }

    [Fact]
    public async Task ExtractAsync_ReturnsNullTitle_WhenAbsent()
    {
        const string html = "<html><body><p>No title here.</p></body></html>";

        var result = await _extractor.ExtractAsync(html, 10_000, CancellationToken.None);

        Assert.Null(result.Title);
    }

    [Fact]
    public async Task ExtractAsync_NormalizesWhitespace_AndSeparatesBlocksWithoutGluingWords()
    {
        // HTML minificado, sem espaço entre tags adjacentes — não pode virar "SeniorDeveloper".
        const string html = "<html><body><h1>Senior</h1><h1>Developer</h1><p>Requirements:\t\tC#,\n\n\nASP.NET</p></body></html>";

        var result = await _extractor.ExtractAsync(html, 10_000, CancellationToken.None);

        Assert.NotNull(result.Text);
        Assert.DoesNotContain("SeniorDeveloper", result.Text);
        Assert.DoesNotContain("\t", result.Text);
        Assert.Contains("Requirements: C#,", result.Text);
    }

    [Fact]
    public async Task ExtractAsync_TruncatesToMaxTextCharacters()
    {
        var html = $"<html><body><p>{new string('a', 5000)}</p></body></html>";

        var result = await _extractor.ExtractAsync(html, maxTextCharacters: 100, CancellationToken.None);

        Assert.NotNull(result.Text);
        Assert.True(result.Text.Length <= 100);
    }

    [Fact]
    public async Task ExtractAsync_ReturnsNullText_ForEmptyBody()
    {
        const string html = "<html><head><title>Empty</title></head><body></body></html>";

        var result = await _extractor.ExtractAsync(html, 10_000, CancellationToken.None);

        Assert.Null(result.Text);
    }
}
