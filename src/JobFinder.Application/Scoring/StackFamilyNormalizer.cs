namespace JobFinder.Application.Scoring;

/// <summary>
/// Agrupa tecnologias individuais em uma família de implementação/backend (ex: "C#",
/// "ASP.NET Core" e ".NET" pertencem à família ".NET"). Usado exclusivamente para comparar
/// <see cref="Domain.JobOpportunityAnalysis.PrimaryStack"/> com as skills do Candidate
/// Profile — nunca para matching de required/preferred skills individuais (essas usam
/// <see cref="SkillNormalizer"/>, que preserva a identidade de cada tecnologia).
///
/// Pequeno e explícito de propósito: não é uma ontologia fechada. Um valor não reconhecido é
/// devolvido como veio (trimado) — famílias que a IA já retorna corretamente (ex: "PHP",
/// "Ruby", "Kotlin") continuam funcionando por comparação direta, sem precisar constar aqui.
/// </summary>
public static class StackFamilyNormalizer
{
    private static readonly IReadOnlyDictionary<string, string> FamilyByToken = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["c#"] = ".NET",
        ["csharp"] = ".NET",
        [".net"] = ".NET",
        ["dotnet"] = ".NET",
        [".net core"] = ".NET",
        ["asp.net"] = ".NET",
        ["asp.net core"] = ".NET",

        ["java"] = "Java",
        ["spring"] = "Java",
        ["spring boot"] = "Java",

        ["node"] = "Node.js",
        ["node.js"] = "Node.js",
        ["nodejs"] = "Node.js",
        ["nestjs"] = "Node.js",
        ["nest.js"] = "Node.js",
        ["express"] = "Node.js",
        ["express.js"] = "Node.js",

        ["python"] = "Python",
        ["django"] = "Python",
        ["fastapi"] = "Python",

        ["go"] = "Go",
        ["golang"] = "Go",
    };

    /// <summary>Família tecnológica reconhecida para <paramref name="value"/>, ou o próprio valor (trimado) quando não reconhecido.</summary>
    public static string ToFamily(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var trimmed = value.Trim();
        return FamilyByToken.TryGetValue(trimmed, out var family) ? family : trimmed;
    }

    /// <summary>Se duas menções de tecnologia pertencem à mesma família (comparação case-insensitive).</summary>
    public static bool AreSameFamily(string a, string b) =>
        string.Equals(ToFamily(a), ToFamily(b), StringComparison.OrdinalIgnoreCase);
}
