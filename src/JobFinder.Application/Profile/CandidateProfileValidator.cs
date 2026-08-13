using JobFinder.Domain;

namespace JobFinder.Application.Profile;

/// <summary>Implementação padrão de <see cref="ICandidateProfileValidator"/>.</summary>
public sealed class CandidateProfileValidator : ICandidateProfileValidator
{
    public CandidateProfileValidationResult Validate(CandidateProfileDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        List<string> errors = [];

        ValidateTarget(document.Target, errors);
        ValidateExperience(document.Experience, errors);
        ValidateSkills(document.Skills, errors);
        ValidatePreferences(document.Preferences, errors);

        return errors.Count == 0
            ? CandidateProfileValidationResult.Success()
            : CandidateProfileValidationResult.Failure(errors);
    }

    private static void ValidateTarget(CandidateTargetDocument? target, List<string> errors)
    {
        if (target?.Roles is null or { Count: 0 })
        {
            errors.Add("target.roles must contain at least one role.");
        }
        else
        {
            ValidateNoEmptyAndNoDuplicates(target.Roles, "target.roles", errors);
        }

        if (target?.Seniorities is null or { Count: 0 })
        {
            errors.Add("target.seniorities must contain at least one seniority.");
            return;
        }

        foreach (var raw in target.Seniorities)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                errors.Add("target.seniorities contains an empty value.");
                continue;
            }

            if (!Enum.TryParse<CandidateSeniority>(raw.Trim(), ignoreCase: true, out _))
            {
                errors.Add($"target.seniorities contains an invalid value: '{raw.Trim()}'.");
            }
        }
    }

    private static void ValidateExperience(CandidateExperienceDocument? experience, List<string> errors)
    {
        if (experience?.Years is not { } years)
        {
            errors.Add("experience.years is required.");
            return;
        }

        if (years < 0)
        {
            errors.Add("experience.years must be greater than or equal to 0.");
        }
    }

    private static void ValidateSkills(CandidateSkillsDocument? skills, List<string> errors)
    {
        if (skills is null)
        {
            return;
        }

        var strong = skills.Strong ?? [];
        var experienced = skills.Experienced ?? [];
        var familiar = skills.Familiar ?? [];

        ValidateNoEmptyAndNoDuplicates(strong, "skills.strong", errors);
        ValidateNoEmptyAndNoDuplicates(experienced, "skills.experienced", errors);
        ValidateNoEmptyAndNoDuplicates(familiar, "skills.familiar", errors);

        ValidateNoCrossBucketOverlap(
            [("strong", strong), ("experienced", experienced), ("familiar", familiar)], errors);
    }

    private static void ValidatePreferences(CandidatePreferencesDocument? preferences, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(preferences?.MaximumJobSeniority)) return;

        if (!Enum.TryParse<JobSeniority>(preferences.MaximumJobSeniority.Trim(), ignoreCase: true, out var seniority)
            || seniority == JobSeniority.Unknown)
        {
            errors.Add($"preferences.maximumJobSeniority contains an invalid value: '{preferences.MaximumJobSeniority.Trim()}'.");
        }
    }

    private static void ValidateNoEmptyAndNoDuplicates(IReadOnlyList<string> values, string fieldName, List<string> errors)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (var value in values)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                errors.Add($"{fieldName} contains an empty value.");
                continue;
            }

            if (!seen.Add(Normalize(value)))
            {
                errors.Add($"{fieldName} contains a duplicate value: '{value.Trim()}'.");
            }
        }
    }

    /// <summary>
    /// Garante que a mesma skill (por comparação normalizada) não apareça em mais de um
    /// bucket de confiança simultaneamente.
    /// </summary>
    private static void ValidateNoCrossBucketOverlap(
        IReadOnlyList<(string Bucket, IReadOnlyList<string> Values)> buckets, List<string> errors)
    {
        Dictionary<string, (string Bucket, string Original)> firstSeenPerNormalizedValue = [];

        foreach (var (bucket, values) in buckets)
        {
            foreach (var value in values)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    continue; // já reportado por ValidateNoEmptyAndNoDuplicates
                }

                var normalized = Normalize(value);

                if (firstSeenPerNormalizedValue.TryGetValue(normalized, out var firstSeen))
                {
                    if (firstSeen.Bucket != bucket)
                    {
                        errors.Add($"skill '{firstSeen.Original}' appears in both '{firstSeen.Bucket}' and '{bucket}'.");
                    }
                }
                else
                {
                    firstSeenPerNormalizedValue[normalized] = (bucket, value.Trim());
                }
            }
        }
    }

    /// <summary>Trim + colapso de espaços em branco + lowercase invariante, só para comparação — nunca para armazenamento.</summary>
    private static string Normalize(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToLowerInvariant();
}
