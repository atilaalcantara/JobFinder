using JobFinder.Infrastructure.LinkedIn.Parsing;

namespace JobFinder.UnitTests.Parsing;

public sealed class LinkedInTextHelperTests
{
    [Theory]
    [InlineData("/jobs/view/4451195718/", "4451195718")]
    [InlineData("/jobs/view/123", "123")]
    [InlineData("https://www.linkedin.com/jobs/view/999/?trk=abc", "999")]
    public void TryExtractJobId_ValidUrl_ReturnsJobId(string url, string expectedJobId)
    {
        var jobId = LinkedInTextHelper.TryExtractJobId(url);

        Assert.Equal(expectedJobId, jobId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/in/someone/")]
    [InlineData("/company/acme/")]
    public void TryExtractJobId_NonJobUrl_ReturnsNull(string? url)
    {
        Assert.Null(LinkedInTextHelper.TryExtractJobId(url));
    }

    [Fact]
    public void ExtractExternalUrls_FindsShortenedLinkAndKeepsOrder()
    {
        const string text = "Apply here: https://lnkd.in/AbCdEfGh and also see https://example.com/careers.";

        var urls = LinkedInTextHelper.ExtractExternalUrls(text);

        Assert.Equal(2, urls.Count);
        Assert.Equal(new Uri("https://lnkd.in/AbCdEfGh"), urls[0]);
        Assert.Equal(new Uri("https://example.com/careers"), urls[1]);
    }

    [Fact]
    public void ExtractExternalUrls_NoUrls_ReturnsEmpty()
    {
        var urls = LinkedInTextHelper.ExtractExternalUrls("Nenhum link aqui, só texto normal.");

        Assert.Empty(urls);
    }

    [Fact]
    public void ExtractExternalUrls_DuplicateUrls_ReturnsDistinct()
    {
        const string text = "https://lnkd.in/AbCdEfGh https://lnkd.in/AbCdEfGh";

        var urls = LinkedInTextHelper.ExtractExternalUrls(text);

        Assert.Single(urls);
    }

    [Fact]
    public void ExtractEmails_FindsEmailInFreeText()
    {
        const string text = "Envie seu currículo para o email vagas@example.com informando o assunto.";

        var emails = LinkedInTextHelper.ExtractEmails(text);

        Assert.Equal(["vagas@example.com"], emails);
    }

    [Fact]
    public void ExtractEmails_NoEmail_ReturnsEmpty()
    {
        var emails = LinkedInTextHelper.ExtractEmails("Sem contato aqui.");

        Assert.Empty(emails);
    }

    [Theory]
    [InlineData("9 h • ", "9 h")]
    [InlineData("1 d • ", "1 d")]
    [InlineData("Anunciada há 1 semana", "há 1 semana")]
    [InlineData("3 sem • ", "3 sem")]
    public void TryExtractRelativeTimestampRaw_RecognizesKnownPatterns(string line, string expectedRaw)
    {
        var raw = LinkedInTextHelper.TryExtractRelativeTimestampRaw(line);

        Assert.Equal(expectedRaw, raw);
    }

    [Fact]
    public void TryExtractRelativeTimestampRaw_NoTimestamp_ReturnsNull()
    {
        var raw = LinkedInTextHelper.TryExtractRelativeTimestampRaw("Seguir");

        Assert.Null(raw);
    }

    [Fact]
    public void TryApproximatePublishedAt_Hours_SubtractsHoursFromReference()
    {
        var referenceNow = new DateTimeOffset(2026, 8, 12, 12, 0, 0, TimeSpan.Zero);

        var approx = LinkedInTextHelper.TryApproximatePublishedAt("9 h", referenceNow);

        Assert.Equal(referenceNow.AddHours(-9), approx);
    }

    [Fact]
    public void TryApproximatePublishedAt_Weeks_SubtractsSevenDaysPerWeek()
    {
        var referenceNow = new DateTimeOffset(2026, 8, 12, 12, 0, 0, TimeSpan.Zero);

        var approx = LinkedInTextHelper.TryApproximatePublishedAt("há 1 semana", referenceNow);

        Assert.Equal(referenceNow.AddDays(-7), approx);
    }

    [Fact]
    public void TryApproximatePublishedAt_UnrecognizedRaw_ReturnsNullInsteadOfGuessing()
    {
        var approx = LinkedInTextHelper.TryApproximatePublishedAt("agorinha mesmo", DateTimeOffset.UtcNow);

        Assert.Null(approx);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Seguir")]
    [InlineData("Conectar")]
    [InlineData("• 3º e +")]
    public void IsAuthorHeaderNoiseLine_KnownNoisePatterns_ReturnsTrue(string line)
    {
        Assert.True(LinkedInTextHelper.IsAuthorHeaderNoiseLine(line));
    }

    [Fact]
    public void IsAuthorHeaderNoiseLine_RealHeadline_ReturnsFalse()
    {
        Assert.False(LinkedInTextHelper.IsAuthorHeaderNoiseLine("Business Manager at Example Corp"));
    }
}
