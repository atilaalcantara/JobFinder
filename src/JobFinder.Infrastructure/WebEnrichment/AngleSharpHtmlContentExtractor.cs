using System.Text;
using AngleSharp;
using AngleSharp.Dom;

namespace JobFinder.Infrastructure.WebEnrichment;

/// <summary>Título e texto legível extraídos de um documento HTML.</summary>
public readonly record struct HtmlExtractionResult(string? Title, string? Text);

/// <summary>
/// Extrai título e texto legível de HTML usando AngleSharp (nunca regex sobre o HTML em si —
/// regex só é usado depois, sobre texto já extraído, para normalizar whitespace — ver <see cref="TextNormalization"/>).
/// </summary>
public interface IHtmlContentExtractor
{
    Task<HtmlExtractionResult> ExtractAsync(string html, int maxTextCharacters, CancellationToken cancellationToken);
}

public sealed class AngleSharpHtmlContentExtractor : IHtmlContentExtractor
{
    // Removidos por completo do texto extraído — nunca são conteúdo legível da página.
    private static readonly string[] RemovedTagSelectors = ["script", "style", "noscript", "svg"];

    // Elementos tratados como "bloco": inserimos uma quebra de linha ao redor deles para que
    // textos de tags adjacentes (comum em HTML minificado, sem espaço entre tags) não colem
    // um no outro (ex: "SeniorDeveloperRequirements").
    private static readonly HashSet<string> BlockTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "br", "li", "h1", "h2", "h3", "h4", "h5", "h6", "tr", "section",
        "article", "ul", "ol", "table", "header", "footer", "nav", "blockquote", "pre",
    };

    public async Task<HtmlExtractionResult> ExtractAsync(string html, int maxTextCharacters, CancellationToken cancellationToken)
    {
        var context = BrowsingContext.New(Configuration.Default);
        using var document = await context.OpenAsync(req => req.Content(html), cancellationToken).ConfigureAwait(false);

        foreach (var element in document.QuerySelectorAll(string.Join(',', RemovedTagSelectors)).ToList())
        {
            element.RemoveFromParent();
        }

        var title = TextNormalization.NormalizeToNull(document.Title);

        var builder = new StringBuilder();
        AppendText(document.Body ?? document.DocumentElement, builder);
        var text = TextNormalization.NormalizeToNull(builder.ToString());

        return new HtmlExtractionResult(title, text is null ? null : TextNormalization.Truncate(text, maxTextCharacters));
    }

    private static void AppendText(INode node, StringBuilder builder)
    {
        foreach (var child in node.ChildNodes)
        {
            switch (child)
            {
                case IText text:
                    builder.Append(text.Data);
                    break;
                case IElement element:
                    var isBlock = BlockTags.Contains(element.TagName);
                    if (isBlock)
                    {
                        builder.Append('\n');
                    }

                    AppendText(element, builder);

                    if (isBlock)
                    {
                        builder.Append('\n');
                    }

                    break;
            }
        }
    }
}
