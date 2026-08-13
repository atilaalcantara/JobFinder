namespace JobFinder.Application.Scoring;

/// <summary>
/// Compara o cargo extraído de uma vaga com os cargos-alvo do Candidate Profile via
/// tokenização + um pequeno alias explícito de sinônimos comuns (não é fuzzy matching
/// genérico). A similaridade é a interseção de Jaccard entre os conjuntos de tokens
/// normalizados do cargo da vaga e de cada cargo-alvo, tomando o melhor resultado.
/// </summary>
public static class RoleMatcher
{
    private static readonly IReadOnlyDictionary<string, string> TokenAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["engineer"] = "developer",
        ["engineering"] = "developer",
        ["desenvolvedor"] = "developer",
        ["desenvolvedora"] = "developer",
        ["programador"] = "developer",
        ["programadora"] = "developer",
        ["back-end"] = "backend",
        ["front-end"] = "frontend",
    };

    private static readonly char[] TokenSeparators = [' ', '-', '/', ',', '.'];

    /// <summary>Melhor similaridade (0..1) entre <paramref name="jobRole"/> e qualquer item de <paramref name="targetRoles"/>.</summary>
    public static decimal BestSimilarity(string jobRole, IReadOnlyList<string> targetRoles)
    {
        ArgumentNullException.ThrowIfNull(jobRole);
        ArgumentNullException.ThrowIfNull(targetRoles);

        var jobTokens = Tokenize(jobRole);
        if (jobTokens.Count == 0 || targetRoles.Count == 0)
        {
            return 0m;
        }

        return targetRoles.Select(Tokenize).Select(targetTokens => Jaccard(jobTokens, targetTokens)).Prepend(0m).Max();
    }

    private static HashSet<string> Tokenize(string text)
    {
        var rawTokens = text.ToLowerInvariant().Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
        return rawTokens.Select(t => TokenAliases.TryGetValue(t, out var alias) ? alias : t).ToHashSet();
    }

    private static decimal Jaccard(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0)
        {
            return 0m;
        }

        var intersection = a.Intersect(b).Count();
        var union = a.Union(b).Count();
        return union == 0 ? 0m : (decimal)intersection / union;
    }
}
