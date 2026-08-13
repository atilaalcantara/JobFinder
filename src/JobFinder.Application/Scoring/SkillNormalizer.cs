namespace JobFinder.Application.Scoring;

/// <summary>
/// Normaliza nomes de skills individuais para uma forma canônica, reduzindo falsos "missing"
/// causados por variações superficiais de escrita (ex: "Postgres" vs "PostgreSQL"). Pequeno e
/// explícito de propósito — não é uma ontologia de tecnologia, e preserva a identidade de cada
/// tecnologia (não agrupa por família; ver <see cref="StackFamilyNormalizer"/> para isso).
///
/// Cuidado deliberado: não usa substring/matching parcial — "C", "C++" e "C#" nunca colidem,
/// pois a normalização só faz trim + lowercase + colapso de espaços, sem remover pontuação.
/// </summary>
public static class SkillNormalizer
{
    private static readonly IReadOnlyDictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["postgres"] = "postgresql",
        ["k8s"] = "kubernetes",
        ["dotnet"] = ".net",
        [".net core"] = ".net",
    };

    /// <summary>Forma canônica de uma skill (lowercase, sem espaços extras, com aliases conhecidos aplicados).</summary>
    public static string Normalize(string skill)
    {
        ArgumentNullException.ThrowIfNull(skill);

        var canonical = string.Join(' ', skill.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

        return Aliases.TryGetValue(canonical, out var alias) ? alias : canonical;
    }

    /// <summary>Se duas skills, após normalização, representam a mesma tecnologia.</summary>
    public static bool AreEquivalent(string a, string b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
}
