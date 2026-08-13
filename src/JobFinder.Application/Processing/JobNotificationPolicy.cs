using JobFinder.Domain;

namespace JobFinder.Application.Processing;

public interface IJobNotificationPolicy { bool ShouldNotify(JobOpportunityScore score); }

public sealed class JobNotificationPolicy(ProcessingOptions options) : IJobNotificationPolicy
{
    public bool ShouldNotify(JobOpportunityScore score) => score.IsEligible && score.Score >= options.MinimumScore;
}
