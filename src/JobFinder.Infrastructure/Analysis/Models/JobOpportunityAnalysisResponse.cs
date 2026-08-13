using System.Text.Json.Serialization;
using JobFinder.Domain;

namespace JobFinder.Infrastructure.Analysis.Models;

/// <summary>
/// Espelha o Structured Output (JSON Schema) real enviado/recebido do Ollama para a análise
/// de uma oportunidade. Usa os enums de domínio diretamente (Infrastructure já depende de
/// Domain) para que o JSON Schema gerado a partir deste tipo restrinja os valores possíveis
/// via a palavra-chave "enum" — o modelo fica constrangido a emitir só um valor válido.
///
/// Ainda assim, os invariantes são revalidados após a resposta (ver
/// JobOpportunityAnalysisMapper) — o schema reduz drasticamente, mas não elimina por
/// completo, a chance de uma resposta inconsistente.
/// </summary>
public sealed class JobOpportunityAnalysisResponse
{
    [JsonPropertyName("isJobOpportunity")]
    public bool IsJobOpportunity { get; set; }

    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("seniority")]
    public JobSeniority Seniority { get; set; } = JobSeniority.Unknown;

    [JsonPropertyName("primaryStack")]
    public string? PrimaryStack { get; set; }

    [JsonPropertyName("requiredSkills")]
    public List<string>? RequiredSkills { get; set; }

    [JsonPropertyName("preferredSkills")]
    public List<string>? PreferredSkills { get; set; }

    [JsonPropertyName("minimumYearsExperience")]
    public double? MinimumYearsExperience { get; set; }

    [JsonPropertyName("workMode")]
    public WorkMode WorkMode { get; set; } = WorkMode.Unknown;

    [JsonPropertyName("brazilEligibility")]
    public BrazilEligibility BrazilEligibility { get; set; } = BrazilEligibility.Unknown;

    [JsonPropertyName("summary")]
    public string? Summary { get; set; }

    [JsonPropertyName("potentialMismatches")]
    public List<string>? PotentialMismatches { get; set; }
}
