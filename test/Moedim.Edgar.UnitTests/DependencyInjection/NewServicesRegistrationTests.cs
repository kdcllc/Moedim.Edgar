using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moedim.Edgar.Services;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.DependencyInjection;

public class NewServicesRegistrationTests
{
    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        return services;
    }

    private static void AddEdgar(ServiceCollection services) =>
        services.AddSecEdgar(o => { o.AppName = "Test"; o.AppVersion = "1.0"; o.Email = "test@example.com"; });

    [Fact(DisplayName = "AddSecEdgar resolves the new services to their concrete types")]
    public void AddSecEdgar_NewServices_ResolveToConcreteTypes()
    {
        var services = CreateServices();
        AddEdgar(services);
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IFilingIndexService>().Should().BeOfType<FilingIndexService>();
        provider.GetRequiredService<IOwnershipService>().Should().BeOfType<OwnershipService>();
        provider.GetRequiredService<IThirteenFService>().Should().BeOfType<ThirteenFService>();
        provider.GetRequiredService<IFullTextSearchService>().Should().BeOfType<FullTextSearchService>();
    }

    [Fact(DisplayName = "AddSecEdgar called twice adds no duplicate registrations for the new services")]
    public void AddSecEdgar_CalledTwice_NoDuplicateRegistrations()
    {
        var services = CreateServices();
        AddEdgar(services);
        AddEdgar(services);

        foreach (var type in new[] { typeof(IFilingIndexService), typeof(IOwnershipService), typeof(IThirteenFService), typeof(IFullTextSearchService) })
        {
            services.Count(d => d.ServiceType == type).Should().Be(1, type.Name);
        }
    }

    [Fact(DisplayName = "AddSecEdgar keeps a pre-registered IFullTextSearchService")]
    public void AddSecEdgar_PreRegisteredFullTextSearch_IsKept()
    {
        var custom = new CustomFullText();
        var services = CreateServices();
        services.AddSingleton<IFullTextSearchService>(custom);
        AddEdgar(services);
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IFullTextSearchService>().Should().BeSameAs(custom);
    }

    private sealed class CustomFullText : IFullTextSearchService
    {
        public Task<Moedim.Edgar.Models.Search.FullTextSearchResult> SearchAsync(
            Moedim.Edgar.Models.Search.FullTextSearchQuery query, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
