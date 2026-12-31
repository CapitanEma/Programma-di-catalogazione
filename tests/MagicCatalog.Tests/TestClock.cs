namespace MagicCatalog.Tests;

/// <summary>L'ora vera, che un test può spostare in avanti.</summary>
public sealed class TestClock : TimeProvider
{
    public TimeSpan Offset { get; set; }

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
}
