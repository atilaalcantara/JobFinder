using System.Text.RegularExpressions;

namespace JobFinder.Infrastructure.WebEnrichment;

/// <summary>
/// Normalização de whitespace e truncamento de texto já extraído (nunca aplicado a HTML
/// bruto — a extração de HTML em si usa AngleSharp, nunca regex).
/// </summary>
public static partial class TextNormalization
{
    /// <summary>Colapsa runs de whitespace (preservando quebras de parágrafo) e retorna null se o resultado for vazio.</summary>
    public static string? NormalizeToNull(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var normalized = WhitespaceRunPattern().Replace(text, m => m.Value.Contains('\n') ? "\n" : " ").Trim();
        return normalized.Length == 0 ? null : normalized;
    }

    /// <summary>Trunca sem cortar no meio de um par substituto UTF-16 (surrogate pair).</summary>
    public static string Truncate(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        var cutIndex = maxLength;
        if (cutIndex > 0 && cutIndex < text.Length && char.IsHighSurrogate(text[cutIndex - 1]) && char.IsLowSurrogate(text[cutIndex]))
        {
            cutIndex--;
        }

        return text[..cutIndex];
    }

    [GeneratedRegex(@"[ \t\r\n\f\v]+")]
    private static partial Regex WhitespaceRunPattern();
}
