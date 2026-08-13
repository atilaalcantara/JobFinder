using JobFinder.Domain;
using Microsoft.Extensions.Options;

namespace JobFinder.Application.Discovery;

/// <summary>
/// Implementação padrão de <see cref="IOpportunityAgePolicy"/>.
///
/// Usa exclusivamente <see cref="JobOpportunity.PublishedAt"/> (já calculado pelos
/// parsers do LinkedIn a partir do timestamp relativo, quando isso for seguro — ver
/// JobFinder.Infrastructure/LinkedIn/Parsing/LinkedInTextHelper). Quando
/// <see cref="JobOpportunity.PublishedAt"/> é null (timestamp relativo ausente ou não
/// reconhecido), a idade é tratada como desconhecida e a oportunidade NUNCA é rejeitada
/// automaticamente por idade — evita descartar uma vaga potencialmente boa por falta de
/// metadata, um falso positivo analisável é preferível a um falso negativo definitivo.
/// </summary>
public sealed class OpportunityAgePolicy(
    IOptions<DiscoveryOptions> options,
    TimeProvider timeProvider) : IOpportunityAgePolicy
{
    public OpportunityAgeAssessment Assess(JobOpportunity opportunity)
    {
        ArgumentNullException.ThrowIfNull(opportunity);

        if (opportunity.PublishedAt is not { } publishedAt)
        {
            return new OpportunityAgeAssessment(IsWithinMaximumAge: true, AgeKnown: false, Age: null);
        }

        var now = timeProvider.GetUtcNow();
        var age = now - publishedAt;
        var maximumAge = TimeSpan.FromDays(options.Value.MaximumAgeDays);

        return new OpportunityAgeAssessment(IsWithinMaximumAge: age <= maximumAge, AgeKnown: true, Age: age);
    }
}
