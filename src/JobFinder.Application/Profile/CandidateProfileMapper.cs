using JobFinder.Domain;

namespace JobFinder.Application.Profile;

/// <summary>
/// Converte um <see cref="CandidateProfileDocument"/> JÁ VALIDADO em um
/// <see cref="CandidateProfile"/> fortemente tipado. Nunca deve ser chamado sobre um
/// documento que <see cref="ICandidateProfileValidator"/> não tenha aprovado — os
/// <c>!</c>/<c>.Value</c> abaixo assumem que os campos obrigatórios já foram confirmados.
/// </summary>
public static class CandidateProfileMapper
{
    public static CandidateProfile Map(CandidateProfileDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return new CandidateProfile
        {
            Target = new CandidateTarget
            {
                Roles = document.Target!.Roles!.Select(role => role.Trim()).ToList(),
                Seniorities = document.Target.Seniorities!
                    .Select(seniority => Enum.Parse<CandidateSeniority>(seniority.Trim(), ignoreCase: true))
                    .ToList(),
            },
            Experience = new CandidateExperience { Years = document.Experience!.Years!.Value },
            Skills = new CandidateSkills
            {
                Strong = (document.Skills?.Strong ?? []).Select(skill => skill.Trim()).ToList(),
                Experienced = (document.Skills?.Experienced ?? []).Select(skill => skill.Trim()).ToList(),
                Familiar = (document.Skills?.Familiar ?? []).Select(skill => skill.Trim()).ToList(),
            },
            Preferences = new CandidatePreferences
            {
                RemotePreferred = document.Preferences?.RemotePreferred ?? false,
                MaximumJobSeniority = string.IsNullOrWhiteSpace(document.Preferences?.MaximumJobSeniority)
                    ? null
                    : Enum.Parse<JobSeniority>(document.Preferences.MaximumJobSeniority.Trim(), ignoreCase: true),
            },
        };
    }
}
