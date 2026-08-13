using System.Text.RegularExpressions;

namespace JobFinder.Infrastructure.LinkedIn.Parsing;

/// <summary>
/// Ponto único de extração por regex/heurística sobre texto scraped do LinkedIn.
/// Nenhuma outra classe do projeto deve declarar suas próprias regex para estes
/// propósitos — centralizar aqui evita duplicação e facilita ajuste quando o
/// formato do MCP comunitário mudar.
/// </summary>
public static partial class LinkedInTextHelper
{
    // /jobs/view/{id}/ (com ou sem barra final, aceita querystring depois)
    [GeneratedRegex(@"/jobs/view/(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex JobIdPattern();

    // URLs absolutas http(s), incluindo encurtadores como lnkd.in.
    [GeneratedRegex(@"https?://[^\s""'<>\)\]]+", RegexOptions.CultureInvariant)]
    private static partial Regex AbsoluteUrlPattern();

    // E-mails em texto livre.
    [GeneratedRegex(@"[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();

    // Timestamps relativos observados no spike: "9 h", "8 h", "1 d", "3 sem", "há 1 semana", "há 2 dias", "1 mês".
    [GeneratedRegex(
        @"(?:há\s+)?(\d+)\s*(h|hora|horas|d|dia|dias|sem|semana|semanas|m[êe]s|meses|min|minuto|minutos|w)\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RelativeTimestampPattern();

    // Linhas de "ruído" entre o nome do autor e o headline: indicador de grau de conexão
    // (ex: "• 3º e +"), marcadores soltos, etc.
    [GeneratedRegex(@"^[•\s]*(\d+[ºª°]\s*(e\s*\+)?)?[•\s]*$", RegexOptions.CultureInvariant)]
    private static partial Regex ConnectionDegreeNoisePattern();

    private static readonly HashSet<string> AuthorHeaderCallToActionDenylist = new(StringComparer.OrdinalIgnoreCase)
    {
        "Seguir",
        "Conectar",
        "Agende uma reunião",
        "Enviar mensagem",
        "Mensagem",
    };

    /// <summary>
    /// Extrai o job id numérico de uma URL no formato <c>/jobs/view/{id}/</c>.
    /// Retorna <see langword="null"/> quando a URL não corresponde ao padrão.
    /// </summary>
    public static string? TryExtractJobId(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var match = JobIdPattern().Match(url);
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>
    /// Extrai todas as URLs externas absolutas (http/https) presentes em um texto livre,
    /// na ordem em que aparecem, sem duplicatas. Inclui encurtadores (ex: lnkd.in) —
    /// a resolução do destino real é responsabilidade de uma etapa futura (Web Fetcher).
    /// </summary>
    public static IReadOnlyList<Uri> ExtractExternalUrls(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        List<Uri> result = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in AbsoluteUrlPattern().Matches(text))
        {
            var raw = match.Value.TrimEnd('.', ',', ';', ':', '!', '?');
            if (seen.Add(raw) && Uri.TryCreate(raw, UriKind.Absolute, out var uri))
            {
                result.Add(uri);
            }
        }

        return result;
    }

    /// <summary>Extrai e-mails presentes explicitamente em um texto livre, sem duplicatas.</summary>
    public static IReadOnlyList<string> ExtractEmails(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        List<string> result = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in EmailPattern().Matches(text))
        {
            if (seen.Add(match.Value))
            {
                result.Add(match.Value);
            }
        }

        return result;
    }

    /// <summary>
    /// Procura o primeiro timestamp relativo reconhecível em um trecho de texto
    /// (ex: "9 h", "há 1 semana"). Retorna o texto bruto exatamente como encontrado,
    /// sem nenhuma conversão. Use <see cref="TryApproximatePublishedAt"/> para uma
    /// conversão aproximada e segura.
    /// </summary>
    public static string? TryExtractRelativeTimestampRaw(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var match = RelativeTimestampPattern().Match(text);
        return match.Success ? match.Value.Trim() : null;
    }

    /// <summary>
    /// Converte um timestamp relativo bruto (ex: "9 h", "há 2 dias") em um instante
    /// aproximado, relativo a <paramref name="referenceNow"/>. Só converte quando a
    /// unidade é reconhecida sem ambiguidade; caso contrário retorna <see langword="null"/>
    /// — o valor bruto deve ser preservado pelo chamador, nunca um timestamp inventado.
    /// </summary>
    public static DateTimeOffset? TryApproximatePublishedAt(string? relativeRaw, DateTimeOffset referenceNow)
    {
        if (string.IsNullOrWhiteSpace(relativeRaw))
        {
            return null;
        }

        var match = RelativeTimestampPattern().Match(relativeRaw);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var amount))
        {
            return null;
        }

        var unit = match.Groups[2].Value.ToLowerInvariant();

        return unit switch
        {
            "min" or "minuto" or "minutos" => referenceNow.AddMinutes(-amount),
            "h" or "hora" or "horas" => referenceNow.AddHours(-amount),
            "d" or "dia" or "dias" => referenceNow.AddDays(-amount),
            "sem" or "semana" or "semanas" or "w" => referenceNow.AddDays(-7 * amount),
            "mês" or "mes" or "meses" => referenceNow.AddDays(-30 * amount),
            _ => null,
        };
    }

    /// <summary>
    /// Reconhece linhas que são apenas "ruído" estrutural do cabeçalho de um post
    /// (indicador de grau de conexão, chamadas de ação como "Seguir"/"Conectar") e que,
    /// portanto, não devem ser tratadas como candidatas a headline do autor.
    /// </summary>
    public static bool IsAuthorHeaderNoiseLine(string line)
    {
        var trimmed = line.Trim();

        if (trimmed.Length == 0)
        {
            return true;
        }

        if (AuthorHeaderCallToActionDenylist.Contains(trimmed))
        {
            return true;
        }

        return ConnectionDegreeNoisePattern().IsMatch(trimmed);
    }
}
