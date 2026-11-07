using System.Globalization;
using Bunit;
using CarbonSim.Engine.Run;
using CarbonSim.Web.Player;
using CarbonSim.Web.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// A player session a screen test drives: it hands back one prepared view and records every action
/// a component asked for, so a button can be asserted on what it did rather than on what it drew.
/// </summary>
public sealed class StubPlayerSession : IPlayerSession
{
    public PlayerView? View { get; set; }

    public IReadOnlyList<RunSummary> Runs { get; set; } = [];

    public FrontDoorView FrontDoor { get; set; } = FrontDoorView.Guest;

    public List<string> Actions { get; } = [];

    public Task<IReadOnlyList<RunSummary>> RunsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Runs);

    public Task<string?> CurrentActorAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>("1");

    public Task<FrontDoorView> FrontDoorAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(FrontDoor);

    /// <summary>How many times the run was read, so a test can see the shell's refresh going on.</summary>
    public int Reads { get; private set; }

    /// <summary>Set to make the next read fail, the way a run deleted under the screen would.</summary>
    public Exception? FailNextRead { get; set; }

    public Task<PlayerView?> ForPlayerAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        Reads++;

        if (FailNextRead is { } failure)
        {
            FailNextRead = null;
            throw failure;
        }

        return Task.FromResult(View);
    }

    public Task PlaceBidAsync(Guid simulationId, int unitId, int vintage, decimal price, decimal volume, CancellationToken cancellationToken = default)
    {
        // Invariant, so an assertion in this file reads the same whatever culture the test runs in.
        Actions.Add(FormattableString.Invariant($"bid:{unitId}:{vintage}:{price}:{volume}"));
        return Task.CompletedTask;
    }

    public Task<OrderOutcome> PlaceOrderAsync(Guid simulationId, int unitId, string product, string side, string kind, decimal volume, decimal? price, decimal? stopPrice, string fillPolicy, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"order:{unitId}:{product}:{side}:{kind}:{volume}:{price}:{stopPrice}:{fillPolicy}"));
        return Task.FromResult(new OrderOutcome(1, 0m, 0m, 0m, null));
    }

    public Task SetAutoTradeAsync(Guid simulationId, int unitId, bool enabled, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"autotrade:{unitId}:{enabled}"));
        return Task.CompletedTask;
    }

    public Task SetSurrenderAsync(Guid simulationId, decimal allowances, decimal offsets, decimal? bank, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"surrender:{allowances}:{offsets}:{bank}"));
        return Task.CompletedTask;
    }

    public Task ShutdownUnitAsync(Guid simulationId, int unitId, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"shutdown:{unitId}"));
        return Task.CompletedTask;
    }

    public Task CancelBidAsync(Guid simulationId, int bidId, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"cancel-bid:{bidId}"));
        return Task.CompletedTask;
    }

    public Task TransferHoldingsAsync(Guid simulationId, int fromUnitId, int toUnitId, string product, decimal volume, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"transfer:{fromUnitId}:{toUnitId}:{product}:{volume}"));
        return Task.CompletedTask;
    }

    public Task CancelOrderAsync(Guid simulationId, int unitId, long orderId, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"cancel:{unitId}:{orderId}"));
        return Task.CompletedTask;
    }

    public Task ImplementAbatementAsync(Guid simulationId, int unitId, int optionIndex, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"implement:{unitId}:{optionIndex}"));
        return Task.CompletedTask;
    }

    public Task SendOtcOfferAsync(Guid simulationId, int sellerUnitId, int buyerUnitId, string product, decimal price, decimal volume, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"otc-offer:{sellerUnitId}:{buyerUnitId}:{product}:{price}:{volume}"));
        return Task.CompletedTask;
    }

    public Task SendOtcOfferAsync(Guid simulationId, int sellerUnitId, IReadOnlyList<int> buyerUnitIds, string product, decimal price, decimal volume, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"otc-offer:{sellerUnitId}:{string.Join(",", buyerUnitIds)}:{product}:{price}:{volume}"));
        return Task.CompletedTask;
    }

    public Task CancelOtcOfferAsync(Guid simulationId, long offerId, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"otc-cancel:{offerId}"));
        return Task.CompletedTask;
    }

    public Task AnswerOtcOfferAsync(Guid simulationId, int buyerUnitId, long offerId, bool accept, CancellationToken cancellationToken = default)
    {
        Actions.Add(FormattableString.Invariant($"otc-answer:{buyerUnitId}:{offerId}:{accept}"));
        return Task.CompletedTask;
    }

    public Task PostMessageAsync(Guid simulationId, string text, CancellationToken cancellationToken = default)
    {
        Actions.Add($"message:{text}");
        return Task.CompletedTask;
    }
}

/// <summary>Remembers what each chart was asked to draw, so a chart test can read the option back.</summary>
public sealed class RecordingCharts : ICharts
{
    public List<string> Options { get; } = [];

    public Task RenderAsync(ElementReference element, string optionJson)
    {
        Options.Add(optionJson);
        return Task.CompletedTask;
    }

    /// <summary>How many charts were taken down, so a test can see a chart cleaned up after itself.</summary>
    public int Disposed { get; private set; }

    public Task DisposeAsync(ElementReference element)
    {
        Disposed++;
        return Task.CompletedTask;
    }
}

/// <summary>
/// The base for a screen test: a stub session holding one prepared view, a recording chart surface,
/// and the real string localiser so a missing or miswritten resource key fails the test.
/// </summary>
public abstract class ScreenTestContext : TestContext
{
    protected ScreenTestContext()
    {
        // QuickGrid imports its own browser module when it renders; a screen test does not need the
        // module's answer, so any JavaScript a component asks for is allowed to return nothing.
        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddLocalization();
        Services.AddSingleton<IPlayerSession>(Session);
        Services.AddSingleton<ICharts>(Charts);
        Services.AddSingleton(new PlayerViewOptions { RefreshInterval = RefreshInterval });
        Services.AddSingleton(provider =>
        {
            PlayerContext context = new(
                provider.GetRequiredService<IPlayerSession>(),
                provider.GetRequiredService<IStringLocalizer<SharedStrings>>());

            // The shell attaches to a run before its pages render; the test does the same, so an
            // action a page sends has a run to go to.
            context.AttachAsync(SimulationId).GetAwaiter().GetResult();

            return context;
        });

        // Last, because touching the Renderer seals the service collection: the layouts read
        // RendererInfo.IsInteractive for their interactive marker, so a screen test renders the way
        // the connected circuit does.
        Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    /// <summary>The shell's refresh; off, so a screen renders once, unless a test is about the refresh.</summary>
    protected virtual TimeSpan? RefreshInterval => null;

    protected StubPlayerSession Session { get; } = new();

    protected RecordingCharts Charts { get; } = new();

    protected Guid SimulationId { get; } = Guid.Parse("4f8b1c2e-9a3d-4f6b-8c1e-2b5a7d9f0e31");

    /// <summary>The view the screens render; keeping the stub session in step is what a shell refresh would do.</summary>
    protected PlayerView View
    {
        get => _view;
        set
        {
            _view = value;
            Session.View = value;
        }
    }

    private PlayerView _view = null!;

    protected PlayerScreenSnapshot Snapshot => new(SimulationId, View, null, null);

    protected static IStringLocalizer<SharedStrings> Localizer(IServiceProvider services) =>
        services.GetRequiredService<IStringLocalizer<SharedStrings>>();
}
