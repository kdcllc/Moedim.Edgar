using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moedim.Edgar.Options;

namespace Moedim.Edgar.UnitTests.DependencyInjection;

public class OptionsValidationFailuresTests
{
    private static OptionsValidationException Validate(Action<SecEdgarOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddSecEdgar(configure);
        using var provider = services.BuildServiceProvider();

        return Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<SecEdgarOptions>>().Value);
    }

    [Fact]
    public void InvalidEmailWithDerivedUserAgent_YieldsExactlyOneFailure()
    {
        var ex = Validate(o => { o.AppName = "App"; o.AppVersion = "1.0"; o.Email = "no-at-sign"; });

        ex.Failures.Should().ContainSingle().Which.Should().Contain("Email is required");
    }

    [Fact]
    public void InvalidEmailWithExplicitInvalidUserAgent_YieldsBothFailures()
    {
        var ex = Validate(o =>
        {
            o.AppName = "App"; o.AppVersion = "1.0"; o.Email = "no-at-sign";
            o.UserAgent = "App/1.0 https://example.com";
        });

        var failures = ex.Failures.ToList();
        failures.Should().HaveCount(2);
        failures.Should().Contain(f => f.Contains("Email is required"));
        failures.Should().Contain(f => f.Contains("UserAgent must contain a contact email"));
    }
}
