using JobFinder.Application.Analysis;
using JobFinder.Domain;
using JobFinder.Infrastructure.Analysis.Models;

namespace JobFinder.Infrastructure.Analysis;

/// <summary>
/// Converte o <see cref="JobOpportunityAnalysisResponse"/> (Structured Output bruto do
/// Ollama) em <see cref="JobOpportunityAnalysis"/> (Domain), validando invariantes simples
/// que o JSON Schema por si só não garante (ver seção "Structured Output deve ser REAL" —
/// o schema reduz a chance de resposta inválida, mas não é uma segunda IA validando a primeira).
/// </summary>
public static class JobOpportunityAnalysisMapper
{
    public static JobOpportunityAnalysis Map(JobOpportunityAnalysisResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        if (response.MinimumYearsExperience is { } years && years < 0)
        {
            throw new JobOpportunityAnalysisException(
                $"O modelo retornou minimumYearsExperience negativo ({years}), o que viola o contrato esperado.");
        }

        if (!Enum.IsDefined(response.Seniority))
        {
            throw new JobOpportunityAnalysisException($"O modelo retornou um valor de seniority fora do enum esperado: {response.Seniority}.");
        }

        if (!Enum.IsDefined(response.WorkMode))
        {
            throw new JobOpportunityAnalysisException($"O modelo retornou um valor de workMode fora do enum esperado: {response.WorkMode}.");
        }

        if (!Enum.IsDefined(response.BrazilEligibility))
        {
            throw new JobOpportunityAnalysisException($"O modelo retornou um valor de brazilEligibility fora do enum esperado: {response.BrazilEligibility}.");
        }

        var analysis = new JobOpportunityAnalysis
        {
            IsJobOpportunity = response.IsJobOpportunity,
            Role = NormalizeIdentifier(response.Role),
            Seniority = response.Seniority,
            PrimaryStack = NormalizeIdentifier(response.PrimaryStack),
            RequiredSkills = NormalizeList(response.RequiredSkills),
            PreferredSkills = NormalizeList(response.PreferredSkills),
            MinimumYearsExperience = (decimal?)response.MinimumYearsExperience,
            WorkMode = response.WorkMode,
            BrazilEligibility = response.BrazilEligibility,
            Summary = NormalizeToNull(response.Summary),
            PotentialMismatches = NormalizeList(response.PotentialMismatches),
        };

        // Invariant: se o texto não é uma vaga, nenhum campo derivado de "como se fosse vaga"
        // pode sobreviver — mesmo que o modelo tenha preenchido algo (ex.: vazando skills do
        // candidate profile em preferredSkills). Consumidores não precisam lembrar de checar
        // IsJobOpportunity antes de ler os demais campos.
        return analysis.IsJobOpportunity ? analysis : ToNonOpportunity(analysis);
    }

    private static JobOpportunityAnalysis ToNonOpportunity(JobOpportunityAnalysis analysis) => analysis with
    {
        Role = null,
        Seniority = JobSeniority.Unknown,
        PrimaryStack = null,
        RequiredSkills = [],
        PreferredSkills = [],
        MinimumYearsExperience = null,
        WorkMode = WorkMode.Unknown,
        BrazilEligibility = BrazilEligibility.Unknown,
        PotentialMismatches = [],
    };

    /// <summary>Strings em branco (whitespace-only) viram null — nunca ficam "vazias, mas presentes".</summary>
    private static string? NormalizeToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Como <see cref="NormalizeToNull"/>, mas também trata o literal "unknown"/"n/a"/"none"
    /// (case-insensitive) como null — o modelo às vezes escreve esse texto em vez de emitir
    /// JSON null em campos identificadores como Role/PrimaryStack, mesmo com o schema permitindo null.
    /// </summary>
    private static string? NormalizeIdentifier(string? value)
    {
        var normalized = NormalizeToNull(value);
        return normalized is null || IsUnknownSentinel(normalized) ? null : normalized;
    }

    private static bool IsUnknownSentinel(string value) =>
        value.Equals("unknown", StringComparison.OrdinalIgnoreCase)
        || value.Equals("n/a", StringComparison.OrdinalIgnoreCase)
        || value.Equals("none", StringComparison.OrdinalIgnoreCase);

    /// <summary>Listas nulas viram vazias; itens em branco são descartados.</summary>
    private static IReadOnlyList<string> NormalizeList(List<string>? values) =>
        values is null
            ? []
            : values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).ToList();
}
