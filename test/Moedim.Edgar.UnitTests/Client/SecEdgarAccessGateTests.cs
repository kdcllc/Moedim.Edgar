using Microsoft.Extensions.Time.Testing;
using Moedim.Edgar.Client;

namespace Moedim.Edgar.UnitTests.Client;

public class SecEdgarAccessGateTests
{
    private const string Url = "https://data.sec.gov/submissions/CIK0000320193.json";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly SecEdgarAccessGate _gate;

    public SecEdgarAccessGateTests() => _gate = new SecEdgarAccessGate(_time);

    [Fact]
    public void Constructor_NullTimeProvider_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new SecEdgarAccessGate(null!));

        exception.ParamName.Should().Be("timeProvider");
    }

    [Fact]
    public void ThrowIfBlocked_NewGate_DoesNotThrow()
    {
        _gate.Invoking(g => g.ThrowIfBlocked(Url)).Should().NotThrow();
    }

    [Fact]
    public void ThrowIfBlocked_DuringCooldown_ThrowsWithBlockedUntilUntilExactExpiry()
    {
        var expected = _time.GetUtcNow() + TimeSpan.FromMinutes(10);

        _gate.Block(TimeSpan.FromMinutes(10)).Should().Be(expected);
        _time.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromTicks(1));

        var exception = Assert.Throws<SecEdgarAccessDeniedException>(() => _gate.ThrowIfBlocked(Url));
        exception.BlockedUntil.Should().Be(expected);
        exception.RequestUrl.Should().Be(Url);
        exception.IsUndeclaredAutomatedTool.Should().BeFalse();

        _time.Advance(TimeSpan.FromTicks(1));
        _gate.Invoking(g => g.ThrowIfBlocked(Url)).Should().NotThrow();
    }

    [Fact]
    public void Block_LongerSecondCooldown_ExtendsBlock()
    {
        var start = _time.GetUtcNow();
        _gate.Block(TimeSpan.FromMinutes(1));

        _gate.Block(TimeSpan.FromMinutes(10)).Should().Be(start + TimeSpan.FromMinutes(10));

        _time.Advance(TimeSpan.FromMinutes(5));
        Assert.Throws<SecEdgarAccessDeniedException>(() => _gate.ThrowIfBlocked(Url));
    }

    [Fact]
    public void Block_ShorterSecondCooldown_DoesNotShortenBlock()
    {
        var start = _time.GetUtcNow();
        _gate.Block(TimeSpan.FromMinutes(10));

        _gate.Block(TimeSpan.FromMinutes(1)).Should().Be(start + TimeSpan.FromMinutes(10));

        _time.Advance(TimeSpan.FromMinutes(5));
        Assert.Throws<SecEdgarAccessDeniedException>(() => _gate.ThrowIfBlocked(Url));
    }

    [Fact]
    public void Block_ParallelBlockAndCheck_KeepsLongestCooldownWithoutUnexpectedErrors()
    {
        var start = _time.GetUtcNow();

        var act = () => Parallel.For(1, 2001, i =>
        {
            _gate.Block(TimeSpan.FromSeconds(i));
            try
            {
                _gate.ThrowIfBlocked(Url);
                throw new InvalidOperationException("The gate was open right after Block.");
            }
            catch (SecEdgarAccessDeniedException)
            {
                // expected while blocked
            }
        });

        act.Should().NotThrow();
        _gate.Block(TimeSpan.Zero).Should().Be(start + TimeSpan.FromSeconds(2000));
    }
}
