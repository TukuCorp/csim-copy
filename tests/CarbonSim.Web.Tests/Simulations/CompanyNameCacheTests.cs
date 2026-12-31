using System.Reflection;
using CarbonSim.Data.Accounts;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>The host keeps who plays each company, and a registration has to make it read them again.</summary>
public sealed class CompanyNameCacheTests : IClassFixture<HeldAccountListHost>
{
    private readonly HeldAccountListHost _host;

    public CompanyNameCacheTests(HeldAccountListHost host) => _host = host;

    [Fact]
    public async Task A_player_who_registers_while_the_names_are_being_read_is_not_left_out()
    {
        AccountCompanyResolver players = _host.Server.Services.GetRequiredService<AccountCompanyResolver>();

        // A screen asks for the names, and somebody registers before the list it read is kept.
        Task<IReadOnlyDictionary<string, string>> early = players.PlayersByCompanyAsync();
        await _host.Gate.ListWasRead.Task.WaitAsync(TimeSpan.FromSeconds(30));

        using (HttpClient client = _host.CreateClient())
        {
            using HttpResponseMessage registered = await client.RegisterAsync(
                "alpha-late@example.com",
                TestRunFactory.DeltaCompany,
                _host.RegistrationPin,
                displayName: "Alpha");
            registered.IsSuccessStatusCode.Should().BeTrue();
        }

        _host.Gate.Release.SetResult();
        await early;

        (await players.PlayersByCompanyAsync()).Should().Contain(TestRunFactory.DeltaCompany, "Alpha");
    }
}

/// <summary>The two ends of the pause: the first list has been read, and it may now be handed over.</summary>
public sealed class AccountListGate
{
    public TaskCompletionSource ListWasRead { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}

/// <summary>The simulation host over its real account table, where the first list of accounts is held after it is read.</summary>
public sealed class HeldAccountListHost : SimulationTestHost
{
    public AccountListGate Gate { get; } = new();

    protected override void ConfigureHostServices(IServiceCollection services)
    {
        base.ConfigureHostServices(services);

        services.RemoveAll<IAccountStore>();
        services.AddScoped<EfAccountStore>();
        services.AddScoped<IAccountStore>(provider =>
        {
            IAccountStore store = DispatchProxy.Create<IAccountStore, HeldAccountList>();
            HeldAccountList held = (HeldAccountList)store;
            held.Inner = provider.GetRequiredService<EfAccountStore>();
            held.Gate = Gate;

            return store;
        });
    }
}

/// <summary>Passes every call on to the real store; only the list waits at the gate.</summary>
public class HeldAccountList : DispatchProxy
{
    public IAccountStore Inner { get; set; } = null!;

    public AccountListGate Gate { get; set; } = null!;

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);

        object? result = targetMethod.Invoke(Inner, args);

        return targetMethod.Name == nameof(IAccountStore.ListAsync) ? HoldAsync((Task<IReadOnlyList<PlayerAccount>>)result!) : result;
    }

    private async Task<IReadOnlyList<PlayerAccount>> HoldAsync(Task<IReadOnlyList<PlayerAccount>> read)
    {
        IReadOnlyList<PlayerAccount> accounts = await read;
        Gate.ListWasRead.TrySetResult();
        await Gate.Release.Task;

        return accounts;
    }
}
