using Microsoft.Extensions.Options;

namespace JobFinder.Application.Processing;

public sealed class ProcessingOptionsValidator : IValidateOptions<ProcessingOptions>
{
    public ValidateOptionsResult Validate(string? name, ProcessingOptions options)
    {
        if (options.MinimumScore is < 0 or > 100) return ValidateOptionsResult.Fail("Processing:MinimumScore deve estar entre 0 e 100.");
        return options.MaxNotificationsPerRun <= 0
            ? ValidateOptionsResult.Fail("Processing:MaxNotificationsPerRun deve ser maior que zero.")
            : ValidateOptionsResult.Success;
    }
}
