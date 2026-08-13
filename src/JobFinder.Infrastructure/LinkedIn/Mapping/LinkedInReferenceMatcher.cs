using System.Text.RegularExpressions;
using JobFinder.Infrastructure.LinkedIn.Models;

namespace JobFinder.Infrastructure.LinkedIn.Mapping;

/// <summary>
/// Correlaciona blocos de texto scraped com a lista de <see cref="LinkedInReference"/>
/// retornada pelo MCP, e converte URLs relativas do LinkedIn em absolutas.
///
/// O spike de contrato confirmou que NÃO existe vínculo explícito (por índice/id) entre
/// uma referência e o post/vaga de onde ela veio — a correlação é sempre best-effort.
/// Esta classe centraliza essa heurística (consumo por correspondência textual) para que
/// os parsers não precisem reimplementá-la.
/// </summary>
public static partial class LinkedInReferenceMatcher
{
    private const string LinkedInBaseUrl = "https://www.linkedin.com";

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRun();

    /// <summary>Converte uma URL relativa do LinkedIn (ex: "/in/user/") em absoluta.</summary>
    public static Uri? ToAbsoluteLinkedInUrl(string? relativeUrl)
    {
        if (string.IsNullOrWhiteSpace(relativeUrl))
        {
            return null;
        }

        // Uri.TryCreate com UriKind.Absolute também "aceita" um caminho começando com "/"
        // como uma URI file:// válida — por isso exigimos explicitamente esquema http(s)
        // para considerar a entrada já absoluta.
        if (Uri.TryCreate(relativeUrl, UriKind.Absolute, out var alreadyAbsolute)
            && (alreadyAbsolute.Scheme == Uri.UriSchemeHttp || alreadyAbsolute.Scheme == Uri.UriSchemeHttps))
        {
            return alreadyAbsolute;
        }

        var path = relativeUrl.StartsWith('/') ? relativeUrl : $"/{relativeUrl}";
        return Uri.TryCreate($"{LinkedInBaseUrl}{path}", UriKind.Absolute, out var uri) ? uri : null;
    }

    /// <summary>
    /// Busca, dentro de uma lista de referências ainda não consumidas, a primeira cuja
    /// propriedade <c>Text</c> apareça dentro de <paramref name="blockText"/> e cujo
    /// <c>Kind</c> seja um dos informados em <paramref name="kinds"/>.
    ///
    /// A comparação normaliza espaços em branco (incluindo quebras de linha) em ambos os
    /// lados antes de verificar a inclusão: o texto de uma referência costuma concatenar
    /// múltiplas linhas visuais do card com espaço simples, enquanto o bloco scraped
    /// preserva as quebras de linha originais — comparar sem normalizar geraria falso negativo.
    ///
    /// Quando encontrada, remove a referência de <paramref name="remaining"/> (consumo)
    /// para que não seja reaproveitada por outro bloco.
    /// </summary>
    public static LinkedInReference? ConsumeFirstMatch(
        List<LinkedInReference> remaining,
        string blockText,
        params ReadOnlySpan<string> kinds)
    {
        var normalizedBlock = NormalizeWhitespace(blockText);

        for (var i = 0; i < remaining.Count; i++)
        {
            var candidate = remaining[i];

            if (string.IsNullOrWhiteSpace(candidate.Text) || string.IsNullOrWhiteSpace(candidate.Kind))
            {
                continue;
            }

            if (!kinds.Contains(candidate.Kind, StringComparer.Ordinal))
            {
                continue;
            }

            if (normalizedBlock.Contains(NormalizeWhitespace(candidate.Text), StringComparison.Ordinal))
            {
                remaining.RemoveAt(i);
                return candidate;
            }
        }

        return null;
    }

    private static string NormalizeWhitespace(string text) => WhitespaceRun().Replace(text, " ").Trim();
}
