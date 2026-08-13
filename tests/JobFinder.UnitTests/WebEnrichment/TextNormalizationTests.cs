using JobFinder.Infrastructure.WebEnrichment;

namespace JobFinder.UnitTests.WebEnrichment;

public sealed class TextNormalizationTests
{
    [Fact]
    public void NormalizeToNull_ReturnsNull_ForNullOrWhitespace()
    {
        Assert.Null(TextNormalization.NormalizeToNull(null));
        Assert.Null(TextNormalization.NormalizeToNull("   \n\t  "));
    }

    [Fact]
    public void NormalizeToNull_CollapsesHorizontalWhitespace_ToSingleSpace()
    {
        var result = TextNormalization.NormalizeToNull("Senior   Developer\t\tRequired");

        Assert.Equal("Senior Developer Required", result);
    }

    [Fact]
    public void NormalizeToNull_CollapsesMultipleNewlines_ToSingleNewline()
    {
        var result = TextNormalization.NormalizeToNull("Line1\n\n\n\nLine2");

        Assert.Equal("Line1\nLine2", result);
    }

    [Fact]
    public void NormalizeToNull_TrimsLeadingAndTrailingWhitespace()
    {
        var result = TextNormalization.NormalizeToNull("   Hello World   ");

        Assert.Equal("Hello World", result);
    }

    [Fact]
    public void Truncate_LeavesShortTextUntouched()
    {
        Assert.Equal("short", TextNormalization.Truncate("short", 100));
    }

    [Fact]
    public void Truncate_CutsAtExactLength()
    {
        var result = TextNormalization.Truncate(new string('a', 100), 50);

        Assert.Equal(50, result.Length);
    }

    [Fact]
    public void Truncate_NeverSplitsASurrogatePair()
    {
        var emoji = "😀";
        var text = new string('a', 9) + emoji + new string('b', 10);

        var result = TextNormalization.Truncate(text, 10);

        Assert.False(char.IsHighSurrogate(result[^1]));
        Assert.StartsWith(new string('a', 9), result);
    }
}
