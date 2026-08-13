namespace JobFinder.Application.Processing;

public interface IOpportunityProcessingPipeline { Task<ProcessingRunResult> RunAsync(CancellationToken cancellationToken = default); }
