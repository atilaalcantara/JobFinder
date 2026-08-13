using System.Text.Json.Serialization;

namespace JobFinder.Application.Profile;

/// <summary>
/// Espelha exatamente a forma do JSON de <c>config/profile.json</c>, antes de qualquer
/// validação/normalização semântica. Propositalmente "burro" (todos os campos opcionais/
/// strings cruas) para que <see cref="ICandidateProfileValidator"/> possa detectar e
/// reportar problemas com mensagens claras, em vez de deixar a desserialização falhar
/// com uma <see cref="System.Text.Json.JsonException"/> genérica no meio do processo
/// (ex: um valor de enum inválido).
/// </summary>
public sealed class CandidateProfileDocument
{
    [JsonPropertyName("target")]
    public CandidateTargetDocument? Target { get; set; }

    [JsonPropertyName("experience")]
    public CandidateExperienceDocument? Experience { get; set; }

    [JsonPropertyName("skills")]
    public CandidateSkillsDocument? Skills { get; set; }

    [JsonPropertyName("preferences")]
    public CandidatePreferencesDocument? Preferences { get; set; }
}

public sealed class CandidateTargetDocument
{
    [JsonPropertyName("roles")]
    public List<string>? Roles { get; set; }

    /// <summary>Valores crus (ex: "mid") — convertidos para <see cref="Domain.CandidateSeniority"/> só após validação.</summary>
    [JsonPropertyName("seniorities")]
    public List<string>? Seniorities { get; set; }
}

public sealed class CandidateExperienceDocument
{
    [JsonPropertyName("years")]
    public decimal? Years { get; set; }
}

public sealed class CandidateSkillsDocument
{
    [JsonPropertyName("strong")]
    public List<string>? Strong { get; set; }

    [JsonPropertyName("experienced")]
    public List<string>? Experienced { get; set; }

    [JsonPropertyName("familiar")]
    public List<string>? Familiar { get; set; }
}

public sealed class CandidatePreferencesDocument
{
    [JsonPropertyName("remotePreferred")]
    public bool? RemotePreferred { get; set; }

    [JsonPropertyName("maximumJobSeniority")]
    public string? MaximumJobSeniority { get; set; }
}
