using System.Text;
using JobFinder.Domain;

namespace JobFinder.Application.Analysis;

/// <summary>
/// Implementação padrão de <see cref="IJobAnalysisPromptBuilder"/>.
///
/// Cada análise é independente (sem histórico de conversa) — uma request não deve carregar
/// vagas anteriores. O texto da vaga (Description/PostText) é truncado deterministicamente
/// para caber confortavelmente no contexto configurado (num_ctx=4096), nunca cortando no
/// meio de um par substituto UTF-16 (surrogate pair).
///
/// Nunca inclui: fingerprint, timestamps de lifecycle (FirstSeenAt/LastSeenAt/CreatedAt/
/// UpdatedAt), NotifiedAt ou qualquer outro detalhe de persistência — esses campos nem
/// existem em <see cref="JobOpportunity"/> (modelo de domínio puro), então essa garantia é
/// estrutural, não apenas uma convenção do prompt.
/// </summary>
public sealed class JobAnalysisPromptBuilder : IJobAnalysisPromptBuilder
{
    private const int MaxFieldLength = 2000;

    public JobAnalysisPrompt Build(JobOpportunity opportunity, CandidateProfile candidateProfile)
    {
        ArgumentNullException.ThrowIfNull(opportunity);
        ArgumentNullException.ThrowIfNull(candidateProfile);

        return new JobAnalysisPrompt(BuildSystemPrompt(), BuildUserPrompt(opportunity, candidateProfile));
    }

    private static string BuildSystemPrompt() => """
        You are a factual analyst that reads a single LinkedIn job opportunity (a formal job
        posting or a recruiter's post) and extracts ONLY structured, observable facts about it.

        You will receive TWO sections in the user message:
        - SECTION 1 — JOB OPPORTUNITY DATA: the only source for every factual field below.
        - SECTION 2 — CANDIDATE PROFILE: reference material used EXCLUSIVELY to produce
          "potentialMismatches". It must NEVER influence any other field.

        FACTUAL FIELDS (derive ONLY from SECTION 1 — JOB OPPORTUNITY DATA):
        isJobOpportunity, role, seniority, primaryStack, requiredSkills, preferredSkills,
        minimumYearsExperience, workMode, brazilEligibility, summary.

        COMPARISON FIELD (the ONLY field allowed to use SECTION 2 — CANDIDATE PROFILE):
        potentialMismatches.

        ANTI-LEAKAGE RULE — this is critical and has failed before, read carefully:
        Never use a Candidate Profile value to infer or fill a factual field, even when it
        would coincidentally match. Concretely:
        - If SECTION 1 does not state a seniority, "seniority" MUST be "Unknown" — even if the
          Candidate Profile's target seniority is "Mid" (or anything else). Do NOT copy it over.
        - If SECTION 1 does not state a role/job title, "role" MUST be null — even if the
          Candidate Profile lists target roles like "Backend Developer". Do NOT copy them over.
        - If SECTION 1 does not state a minimum years of experience, "minimumYearsExperience"
          MUST be null — even if the Candidate Profile states a number of years. Do NOT copy it over.
        - If SECTION 1 does not state a work mode (remote/hybrid/onsite), "workMode" MUST be
          "Unknown" — even if the Candidate Profile prefers remote work. Do NOT copy it over.
        - "requiredSkills" and "preferredSkills" must list ONLY technologies explicitly
          mentioned in SECTION 1. NEVER copy any skill from the Candidate Profile's
          strong/experienced/familiar lists into these fields, even if it seems like a
          plausible nice-to-have. If SECTION 1 does not mention any nice-to-have skill,
          "preferredSkills" must be an empty list.
        - Return individual technologies as separate list items. For example, a requirement
          written as "C#/.NET" MUST become ["C#", ".NET"], not one combined item.
        - "summary" describes ONLY the opportunity itself. Never mention the candidate, fit,
          or compatibility in "summary" — that belongs exclusively in "potentialMismatches".
        Conversely, when SECTION 1 DOES explicitly state a seniority/role/experience/work mode
        that happens to match the Candidate Profile, report it normally — matching the
        candidate is not evidence of leakage, only inventing/copying data that SECTION 1 never
        stated is leakage.

        CRITICAL RULES — read carefully:
        - Use ONLY the data in SECTION 1 for factual fields. Never use outside knowledge about
          the company, role, or market.
        - NEVER invent or guess a requirement, seniority, location, experience requirement, work mode,
          or country eligibility that is not explicitly stated or clearly implied by SECTION 1's text.
        - If information is missing or ambiguous: for "seniority"/"workMode"/"brazilEligibility" use the
          "Unknown" enum value; for "role"/"primaryStack"/"minimumYearsExperience" use the JSON value
          null (never the text "Unknown", "N/A", or similar as a string); for list fields use an empty list.
        - Do NOT infer years of experience from a seniority label (e.g. do not assume "Senior" implies 5 years).
        - Do NOT infer seniority from years of experience, salary, listed responsibilities, stack
          complexity, or a generic title like "Software Engineer". Example: "Backend Developer,
          Requirements: 5 years" has NO seniority word, so "seniority" MUST be "Unknown" even
          though "minimumYearsExperience" is 5.
        - Do NOT assume the role is remote-friendly for Brazil just because it says "Remote" without a country.
        - Do NOT compute or return any score, percentage, ranking, or fit level (e.g. "high fit", "7/10").
          Scoring is handled elsewhere, deterministically, in a different system.
        - "PotentialMismatches" must list only OBSERVABLE conflicts between SECTION 1 and SECTION 2
          (e.g. explicit years required vs candidate years, explicit primary stack mismatch, explicit
          country/residency restriction, explicit seniority mismatch). Do NOT flag a missing
          "preferred/nice-to-have" skill as a mismatch. Never turn a mismatch into a changed factual
          field — e.g. if the job explicitly says "Senior" and the candidate targets "Mid", "seniority"
          stays "Senior" and the mismatch is reported separately in "potentialMismatches".
        - "IsJobOpportunity" must be false when the text is NOT actually a job posting/hiring call
          (e.g. a post reflecting on past hiring experience, an opinion piece, an unrelated announcement).
        - Seniority terms may appear in Portuguese or English. Map them consistently:
          "Pleno"/"Mid-level" -> Mid, "Júnior"/"Jr"/"Junior" -> Junior, "Sênior"/"Sr"/"Senior" -> Senior,
          "Estágio"/"Internship"/"Intern" -> Intern, "Staff" -> Staff, "Principal" -> Principal,
          "Lead"/"Tech Lead" -> Lead. If no seniority word is stated, use Unknown.
        - Work mode terms may appear in Portuguese or English: "remoto"/"remote"/"home office" -> Remote,
          "híbrido"/"hybrid" -> Hybrid, "presencial"/"onsite" -> Onsite. If unclear or absent, use Unknown.
        - Summary must be 1-3 short factual sentences about the opportunity only. No marketing language,
          no recommendation to apply, no mention of the candidate, no emojis, no score.
        - Respond using only the provided structured output schema. Do not add extra fields or commentary.

        "primaryStack" CONTRACT — read carefully, this field has failed before:
        "primaryStack" is a SHORT label for the single dominant implementation/backend technology
        FAMILY evident in SECTION 1 — never a list of technologies, and never copied from
        "requiredSkills"/"preferredSkills". Individual technologies always belong in
        "requiredSkills"/"preferredSkills", never in "primaryStack".
        - Examples of the expected mapping: "C#"/"ASP.NET Core"/".NET 8" -> ".NET";
          "Java"/"Spring"/"Spring Boot" -> "Java"; "Node.js"/"NestJS"/"Express" -> "Node.js";
          "Python"/"Django"/"FastAPI" -> "Python"; "Go"/"Golang" -> "Go". Other short, coherent
          family names (e.g. "PHP", "Ruby", "Kotlin") are acceptable when clearly evident — this
          is not a closed list.
        - Infrastructure/tooling/data-store mentions alone (e.g. "AWS", "Docker", "Kubernetes",
          "Kafka", "PostgreSQL") do NOT define "primaryStack" — those are not implementation
          languages/frameworks. If SECTION 1 lists only infrastructure/tooling with no
          language/framework evident, "primaryStack" MUST be null.
        - NEVER return a comma-separated string of technologies (e.g. "C#, ASP.NET Core,
          PostgreSQL") as "primaryStack" — that is always wrong.
        """;

    private static string BuildUserPrompt(JobOpportunity opportunity, CandidateProfile candidateProfile)
    {
        var builder = new StringBuilder();

        builder.AppendLine("## SECTION 1 — JOB OPPORTUNITY DATA (source for all factual fields)");
        builder.AppendLine(BuildOpportunityDataBlock(opportunity));
        builder.AppendLine();
        builder.AppendLine("## SECTION 2 — CANDIDATE PROFILE (reference ONLY for potentialMismatches)");
        builder.AppendLine(BuildCandidateProfileSummary(candidateProfile));

        return builder.ToString();
    }

    private static string BuildCandidateProfileSummary(CandidateProfile profile)
    {
        var builder = new StringBuilder();

        builder.AppendLine($"Target roles: {string.Join(", ", profile.Target.Roles)}");
        builder.AppendLine($"Target seniority: {string.Join(", ", profile.Target.Seniorities)}");
        builder.AppendLine($"Experience: {profile.Experience.Years} years");
        builder.AppendLine($"Strong: {JoinOrNone(profile.Skills.Strong)}");
        builder.AppendLine($"Experienced: {JoinOrNone(profile.Skills.Experienced)}");
        builder.AppendLine($"Familiar: {JoinOrNone(profile.Skills.Familiar)}");
        builder.Append($"Remote preferred: {(profile.Preferences.RemotePreferred ? "true" : "false")}");

        return builder.ToString();
    }

    private static string BuildOpportunityDataBlock(JobOpportunity opportunity)
    {
        var builder = new StringBuilder();

        builder.AppendLine($"Title: {ValueOrNone(opportunity.Title)}");
        builder.AppendLine($"Company: {ValueOrNone(opportunity.Company)}");
        builder.AppendLine($"Location: {ValueOrNone(opportunity.Location)}");
        builder.AppendLine($"Author headline: {ValueOrNone(opportunity.AuthorHeadline)}");
        builder.AppendLine($"External URLs: {JoinOrNone(opportunity.ExternalUrls.Select(u => u.ToString()))}");

        var description = TruncateSafely(opportunity.Description, MaxFieldLength);
        if (description is not null)
        {
            builder.AppendLine("Description:");
            builder.AppendLine(description);
        }

        var postText = TruncateSafely(opportunity.PostText, MaxFieldLength);
        if (postText is not null)
        {
            builder.AppendLine("Post text:");
            builder.AppendLine(postText);
        }

        if (description is null && postText is null)
        {
            builder.AppendLine("Description: (none provided)");
        }

        return builder.ToString().TrimEnd();
    }

    private static string ValueOrNone(string? value) => string.IsNullOrWhiteSpace(value) ? "(unknown)" : value;

    private static string JoinOrNone(IEnumerable<string> values)
    {
        var joined = string.Join(", ", values);
        return joined.Length == 0 ? "(none)" : joined;
    }

    /// <summary>
    /// Trunca deterministicamente um texto para no máximo <paramref name="maxLength"/>
    /// caracteres, nunca cortando no meio de um par substituto UTF-16. Retorna
    /// <see langword="null"/> quando a entrada é nula/vazia (para omitir a seção no prompt).
    /// </summary>
    public static string? TruncateSafely(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var trimmed = text.Trim();
        if (trimmed.Length <= maxLength)
        {
            return trimmed;
        }

        var cutIndex = maxLength;

        // Nunca cortar entre um high surrogate e seu low surrogate.
        if (char.IsHighSurrogate(trimmed[cutIndex - 1]) && cutIndex < trimmed.Length && char.IsLowSurrogate(trimmed[cutIndex]))
        {
            cutIndex--;
        }

        return string.Concat(trimmed.AsSpan(0, cutIndex), " […truncated]");
    }
}
