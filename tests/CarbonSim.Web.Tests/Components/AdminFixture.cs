using Bunit;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Run;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Player;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CarbonSim.Web.Tests.Components;

/// <summary>A console session a screen test drives: one prepared snapshot, and every control recorded.</summary>
public sealed class StubAdminSession : IAdminSession
{
    public AdminSnapshot Snapshot { get; set; } = AdminSnapshot.Denied("Stub");

    public ScenarioDraft? Draft { get; set; }

    public bool Administrator { get; set; } = true;

    public List<string> Actions { get; } = [];

    public Task<bool> IsAdministratorAsync(CancellationToken cancellationToken = default) => Task.FromResult(Administrator);

    public Task<AdminSnapshot> SnapshotAsync(Guid? runId, CancellationToken cancellationToken = default) => Task.FromResult(Snapshot);

    public Task<AdminSnapshot> SnapshotAsync(Guid? runId, int? systemId, CancellationToken cancellationToken = default) => Task.FromResult(Snapshot);

    public Task<ScenarioDraft?> SetupDraftAsync(CancellationToken cancellationToken = default) => Task.FromResult(Draft);

    public Task<Guid> CreateRunAsync(ScenarioDraft draft, CancellationToken cancellationToken = default)
    {
        Actions.Add("create");
        return Task.FromResult(Guid.Empty);
    }

    public Task LoadRunAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        Actions.Add($"load:{simulationId}");
        return Task.CompletedTask;
    }

    public Task DeleteRunAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        Actions.Add($"delete:{simulationId}");
        return Task.CompletedTask;
    }

    public Task BeginYearAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        Actions.Add("begin");
        return Task.CompletedTask;
    }

    public Task PauseAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        Actions.Add("pause");
        return Task.CompletedTask;
    }

    public Task ResumeAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        Actions.Add("resume");
        return Task.CompletedTask;
    }

    public Task HaltAsync(Guid simulationId, TimeSpan? warnLead, CancellationToken cancellationToken = default)
    {
        Actions.Add($"halt:{warnLead?.TotalSeconds}");
        return Task.CompletedTask;
    }

    public Task EndYearAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        Actions.Add("end-year");
        return Task.CompletedTask;
    }

    public Task EndSimulationAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        Actions.Add("end-simulation");
        return Task.CompletedTask;
    }

    public Task ChangeRulesAsync(Guid simulationId, decimal? floor, decimal? ceiling, CancellationToken cancellationToken = default)
    {
        Actions.Add($"rules:{floor}:{ceiling}");
        return Task.CompletedTask;
    }

    public Task SetMessagingAsync(Guid simulationId, bool enabled, CancellationToken cancellationToken = default)
    {
        Actions.Add($"messaging:{enabled}");
        return Task.CompletedTask;
    }

    public Task IssueFineAsync(Guid simulationId, int unitId, decimal amount, string description, CancellationToken cancellationToken = default)
    {
        Actions.Add($"fine:{unitId}:{amount}:{description}");
        return Task.CompletedTask;
    }

    public Task DisburseOffsetsAsync(Guid simulationId, int companyId, decimal volume, int? fromSystemId = null, CancellationToken cancellationToken = default)
    {
        Actions.Add($"offsets:{companyId}:{volume}");
        return Task.CompletedTask;
    }

    public Task AddAbatementAsync(Guid simulationId, int unitId, int optionIndex, CancellationToken cancellationToken = default)
    {
        Actions.Add($"abatement:{unitId}:{optionIndex}");
        return Task.CompletedTask;
    }

    public Task SetAbatementOptionAsync(Guid simulationId, string sector, AbatementMenu option, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"set-abatement:{sector}:{option.Code}:{option.Name}:{option.AnnualReductionShare}:{option.UpfrontCostPerTonne}:{option.AnnualNetRevenuePerTonne}:{option.ImplementationYears}:{option.LifetimeYears}"));
        return Task.CompletedTask;
    }

    public Task ApplyShockAsync(Guid simulationId, int unitId, int year, decimal deltaTonnes, CancellationToken cancellationToken = default)
    {
        Actions.Add($"shock:{unitId}:{year}:{deltaTonnes}");
        return Task.CompletedTask;
    }

    public Task SetAutoTradeAsync(Guid simulationId, int unitId, bool enabled, CancellationToken cancellationToken = default)
    {
        Actions.Add($"autotrade:{unitId}:{enabled}");
        return Task.CompletedTask;
    }

    public Task AnnounceAsync(Guid simulationId, string text, string? toCompany, CancellationToken cancellationToken = default)
    {
        Actions.Add($"announce:{toCompany}:{text}");
        return Task.CompletedTask;
    }

    public Task ChangeComplianceRulesAsync(Guid simulationId, decimal? offsetUsageLimit, decimal? bankingLimit, decimal? penaltyPerTonne, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"compliance:{offsetUsageLimit}:{bankingLimit}:{penaltyPerTonne}"));
        return Task.CompletedTask;
    }

    public Task ChangeFutureYearsAsync(Guid simulationId, FutureYearChange change, CancellationToken cancellationToken = default)
    {
        string growth = string.Join(";", change.Growth.Select(band => FormattableString.Invariant($"{band.Sector} {band.MinAnnualRate}..{band.MaxAnnualRate}")));
        Actions.Add(FormattableString.Invariant($"future:{change.Cap}:{change.AnnualCapReductionRate}:{change.FreeAllocationShare}:{change.OffsetSupplyFactor}:{growth}"));
        return Task.CompletedTask;
    }

    public Task SetClockAsync(Guid simulationId, TimeSpan elapsed, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"clock:{elapsed.TotalSeconds}"));
        return Task.CompletedTask;
    }

    public Task CancelAutoResumeAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        Actions.Add("cancel-auto-resume");
        return Task.CompletedTask;
    }

    public Task SetMarketAccessAsync(Guid simulationId, bool? exchange, bool? otc, bool? leaderboard, CancellationToken cancellationToken = default)
    {
        Actions.Add($"access:{exchange}:{otc}:{leaderboard}");
        return Task.CompletedTask;
    }

    public Task SetRegistrationAsync(bool open, string pin, CancellationToken cancellationToken = default)
    {
        Actions.Add($"registration:{open}:{pin}");
        return Task.CompletedTask;
    }

    public Task<string?> CsvAsync(Guid simulationId, string report, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>("metric,value\r\n");
    public ServerStatusView? ServerStatus { get; set; }

    public Task<ServerStatusView?> ServerStatusAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Administrator ? ServerStatus : null);

    /// <summary>The console's currency list, kept in step by the stub so a page sees what it changed.</summary>
    public IReadOnlyList<AdminCurrencyView>? Currencies { get; set; } =
    [
        new AdminCurrencyView("USD", "$", 2, true),
        new AdminCurrencyView("VND", "\u20AB", 0, false),
    ];

    public Task<IReadOnlyList<AdminCurrencyView>?> CurrenciesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Administrator ? Currencies : null);

    public Task AddCurrencyAsync(string code, string symbol, int decimals, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"add-currency:{code}:{symbol}:{decimals}"));
        Currencies = [.. Currencies ?? [], new AdminCurrencyView(code, symbol, decimals, false)];
        return Task.CompletedTask;
    }

    public Task UpdateCurrencyAsync(string code, string symbol, int decimals, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"update-currency:{code}:{symbol}:{decimals}"));
        Currencies =
        [
            .. (Currencies ?? []).Select(currency => currency.Code == code
                ? currency with { Symbol = symbol, Decimals = decimals }
                : currency),
        ];
        return Task.CompletedTask;
    }

    public Task RemoveCurrencyAsync(string code, CancellationToken cancellationToken = default)
    {
        AdminCurrencyView currency = (Currencies ?? []).Single(candidate => candidate.Code == code);

        if (currency.InUse)
        {
            throw new InvalidOperationException($"{code} is in use by a saved or live run, so it cannot be removed.");
        }

        Actions.Add($"remove-currency:{code}");
        Currencies = [.. (Currencies ?? []).Where(candidate => candidate.Code != code)];
        return Task.CompletedTask;
    }

    /// <summary>The reset result the stub hands back, or the failure it throws instead.</summary>
    public ResetDatabaseResult ResetResult { get; set; } = new("carbonsim-backup-test.sqlite", "/tmp/carbonsim-backup-test.sqlite", 0);

    public Exception? ResetFailure { get; set; }

    public Exception? RestartFailure { get; set; }

    public Task<ResetDatabaseResult> ResetDatabaseAsync(string confirmWord, CancellationToken cancellationToken = default)
    {
        Actions.Add($"reset:{confirmWord}");

        if (ResetFailure is not null)
        {
            throw ResetFailure;
        }

        return Task.FromResult(ResetResult);
    }

    public Task RequestRestartAsync(string confirmWord, IHostApplicationLifetime lifetime, CancellationToken cancellationToken = default)
    {
        _ = lifetime;
        Actions.Add($"restart:{confirmWord}");

        if (RestartFailure is not null)
        {
            throw RestartFailure;
        }

        return Task.CompletedTask;
    }
}

/// <summary>A host lifetime a page test stops without stopping anything.</summary>
internal sealed class StubHostLifetime : IHostApplicationLifetime
{
    public int StopCalls { get; private set; }

    public CancellationToken ApplicationStarted => CancellationToken.None;

    public CancellationToken ApplicationStopping => CancellationToken.None;

    public CancellationToken ApplicationStopped => CancellationToken.None;

    public void StopApplication() => StopCalls++;
}

/// <summary>
/// The base for a console screen test: a stub session holding one prepared snapshot, and a real
/// context pointed at the run, so a page's control has somewhere to go.
/// </summary>
public abstract class AdminScreenTestContext : TestContext
{
    protected AdminScreenTestContext()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddLocalization();
        Services.AddSingleton<IAdminSession>(Session);
        Services.AddSingleton<IHostApplicationLifetime>(new StubHostLifetime());
        // The setup screen offers the console's currencies, and the translations page reads and
        // writes the glossary, so a console screen test has both, each on its own scratch file.
        Services.AddSingleton(new CarbonSim.Web.Currency.ExerciseCurrencyCatalog(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions
            {
                CurrenciesFile = Path.Combine(Path.GetTempPath(), "carbonsim-console-tests", $"currencies-{Guid.NewGuid():N}.json"),
            }));
        // The console's reports carry a price chart, as the player's screens do.
        Services.AddSingleton<ICharts>(new RecordingCharts());
        Services.AddSingleton(new AdminContextOptions { RefreshInterval = null });
        Services.AddSingleton(provider =>
        {
            AdminContext context = new(provider.GetRequiredService<IAdminSession>());
            context.AttachAsync(SimulationId).GetAwaiter().GetResult();

            return context;
        });

        // Last, because touching the Renderer seals the service collection: the console layout reads
        // RendererInfo.IsInteractive for its interactive marker, so a screen test renders the way
        // the connected circuit does.
        Renderer.SetRendererInfo(
            new Microsoft.AspNetCore.Components.RendererInfo("Server", isInteractive: true));
    }

    protected StubAdminSession Session { get; } = new();

    protected Guid SimulationId { get; } = Guid.Parse("5c1d2e3f-4a5b-4c6d-8e7f-9a0b1c2d3e4f");

    protected AdminSnapshot Snapshot
    {
        get => Session.Snapshot;
        set => Session.Snapshot = value;
    }
}

/// <summary>A prepared console snapshot with one of everything, so a screen renders real content.</summary>
internal static class AdminViewFixture
{
    public static AdminSnapshot Sample(Guid simulationId, string state = "Running", string detailState = "Running")
    {
        AdminRunDetail detail = Detail(simulationId, detailState);

        return new AdminSnapshot(
            true,
            "Tung",
            null,
            null,
            [new AdminRunSummary(simulationId, "Vietnam pilot", detailState, 1, 3, 2, 2, 2, true)],
            [new AdminSavedRun(simulationId, "Vietnam pilot", detailState, 1, true)],
            simulationId,
            detail,
            new AdminRegistrationView(true, "pin-123"));
    }

    public static AdminRunDetail Detail(Guid simulationId, string state) => new(
        simulationId,
        1,
        "Vietnam pilot",
        state,
        1,
        3,
        2,
        4,
        false,
        state == "Running",
        true,
        TimeSpan.FromMinutes(11),
        TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(3),
        Parameters(),
        [new AdminSectorView("Power", 1m, 2, 900_000m)],
        Companies(),
        Units(),
        [new AdminLeaderView(1, "Delta Power", "Delta Unit 1", "Delta Power", 2.5m, 81_000m, false)],
        [new AdminPriceView(1, 250_000m, 110m, 1_000m, 90m, 105m, 100m, 120m, 4)],
        Surrender(),
        Totals(1_000_000m, 900_000m),
        Totals(1_000_000m, 900_000m),
        500_000m,
        [new HoldingView(ProductView.Allowance(1), 100_000m, 100_000m)],
        state == "YearEnded");

    private static AdminParametersView Parameters() => new(
        1_000_000m,
        0.03m,
        0.9m,
        3,
        0.1m,
        1m,
        300m,
        1m,
        100m,
        300m,
        4,
        TimeSpan.FromMinutes(20),
        TimeSpan.FromMinutes(3),
        0.6m,
        0.1m,
        0.07m,
        0.0m,
        0.20m,
        [new AdminGrowthView("Power", 0.02m, 0.06m)]);

    private static List<AdminCompanyView> Companies() =>
    [
        new AdminCompanyView(1, "Delta Power", "Power", "Delta Power", false, 1_000_000m, 100_000m, 100_000m, 90_000m, 10_000m, 250_000m, 2.5m, 81_000m, true, 0m),
        new AdminCompanyView(2, "Red River Power", "Power", "Red River Power", false, 1_000_000m, 100_000m, 100_000m, 90_000m, 10_000m, 400_000m, 4.0m, -1_000m, false, 0m),
    ];

    private static List<AdminUnitView> Units() =>
    [
        new AdminUnitView(1, "Delta Unit 1", "Delta Power", "Power", 100_000m, 90_000m, 100_000m, 5_000m, false, false, false, 1, 1, Opportunities()),
        new AdminUnitView(2, "Red River Unit 1", "Red River Power", "Power", 100_000m, 90_000m, 100_000m, 0m, false, false, false, 0, 2, []),
    ];

    private static List<AdminAbatementOptionView> Opportunities() =>
    [
        new AdminAbatementOptionView(0, "P1", "Boiler efficiency", 5_000m, 500_000m, 1, 10, -2m, false),
        new AdminAbatementOptionView(1, "P2", "Waste heat recovery", 4_000m, 800_000m, 1, 10, 200m, false),
    ];

    private static List<AdminSurrenderView> Surrender() =>
    [
        new AdminSurrenderView(1, "Delta Power", "Delta Unit 1", 100_000m, 100_000m, 100_000m, 90_000m, 10_000m, 0m, 0m, 0m, 0m, true),
        new AdminSurrenderView(2, "Red River Power", "Red River Unit 1", 100_000m, 100_000m, 90_000m, 90_000m, 0m, 0m, 0m, 10_000m, 3_000_000m, false),
    ];

    private static SystemTotals Totals(decimal cap, decimal free) => new(
        100_000m,
        90_000m,
        10_000m,
        0m,
        0m,
        30_000m,
        30_000m,
        1_000m,
        1_000m,
        5_000m,
        550_000m,
        110m,
        87m,
        0m,
        2,
        200_000m,
        200_000m,
        0,
        0m,
        0m,
        cap,
        free);
}
