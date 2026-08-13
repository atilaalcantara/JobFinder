using JobFinder.Application.Scoring;

namespace JobFinder.UnitTests.Scoring;

public sealed class ScoringOptionsValidatorTests
{
    private readonly ScoringOptionsValidator _validator = new();

    [Fact]
    public void Validate_Succeeds_ForDefaultOptions()
    {
        var result = _validator.Validate(null, new ScoringOptions());

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validate_Fails_WhenWeightsDoNotSumTo100()
    {
        var options = new ScoringOptions { RoleWeight = 10 }; // soma passa a ser 95

        var result = _validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains("soma dos pesos", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Validate_Fails_WhenAWeightIsNegative()
    {
        var options = new ScoringOptions { RoleWeight = -5, PrimaryStackWeight = 25 }; // soma ainda 100

        var result = _validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains(nameof(ScoringOptions.RoleWeight)));
    }

    [Fact]
    public void Validate_Fails_WhenIncompatibleStackPenaltyOutOfRange()
    {
        var result = _validator.Validate(null, new ScoringOptions { IncompatibleStackPenalty = 150 });

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains(nameof(ScoringOptions.IncompatibleStackPenalty)));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Validate_Fails_WhenAFractionIsOutOfRange(double invalidFraction)
    {
        var options = new ScoringOptions { RequiredSkillStrongFraction = (decimal)invalidFraction };

        var result = _validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains(nameof(ScoringOptions.RequiredSkillStrongFraction)));
    }
}
