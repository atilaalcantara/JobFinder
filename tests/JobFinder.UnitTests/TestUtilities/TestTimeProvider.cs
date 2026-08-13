namespace JobFinder.UnitTests.TestUtilities;

/// <summary>
/// <see cref="TimeProvider"/> controlável manualmente, para testar regras dependentes
/// de tempo (idade máxima, FirstSeenAt/LastSeenAt) de forma determinística.
/// </summary>
internal sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    private DateTimeOffset _utcNow = utcNow;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Set(DateTimeOffset utcNow) => _utcNow = utcNow;

    public void Advance(TimeSpan by) => _utcNow += by;
}
