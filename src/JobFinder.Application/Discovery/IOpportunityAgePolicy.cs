using JobFinder.Domain;

namespace JobFinder.Application.Discovery;

/// <summary>
/// Decide se uma <see cref="JobOpportunity"/> ainda é relevante pela idade máxima
/// configurada em <see cref="DiscoveryOptions.MaximumAgeDays"/>.
/// </summary>
public interface IOpportunityAgePolicy
{
    OpportunityAgeAssessment Assess(JobOpportunity opportunity);
}
