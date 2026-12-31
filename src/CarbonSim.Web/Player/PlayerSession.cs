using System.Globalization;
using System.Security.Claims;
using CarbonSim.Data.Accounts;
using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Run;
using CarbonSim.Web.Simulations;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Player;

/// <summary>
/// The read model behind the player screens and the front door for their actions. A page asks for
/// one <see cref="PlayerView"/>, which is built inside the run's gate from plain records, so the
/// page never holds a live engine object. Actions go through <see cref="SimulationRegistry"/>, the
/// same owner-checked path the SignalR hub uses.
/// </summary>
public sealed class PlayerSession : IPlayerSession
{
    private readonly SimulationRegistry _runs;
    private readonly IServiceScopeFactory _scopes;
    private readonly AuthenticationStateProvider _authentication;
    private PlayerAccount? _account;
    private AccountCompanyResolver? _players;

    public PlayerSession(
        SimulationRegistry runs,
        IServiceScopeFactory scopes,
        AuthenticationStateProvider authentication)
    {
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
        _authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
    }

    public async Task<IReadOnlyList<RunSummary>> RunsAsync(CancellationToken cancellationToken = default) =>
        await _runs.ReadAllAsync(SystemViews.Summarise).ConfigureAwait(false);

    public async Task<string?> CurrentActorAsync(CancellationToken cancellationToken = default)
    {
        return (await CurrentAccountAsync().ConfigureAwait(false))?.Id.ToString(CultureInfo.InvariantCulture);
    }

    public async Task<FrontDoorView> FrontDoorAsync(CancellationToken cancellationToken = default)
    {
        PlayerAccount? account = await CurrentAccountAsync().ConfigureAwait(false);

        if (account is null)
        {
            return FrontDoorView.Guest;
        }

        if (account.Role == AccountRole.Administrator)
        {
            // A trainer has no company, so their screens are the console rather than a run's.
            return new FrontDoorView(account.DisplayName, null, IsAdministrator: true, null);
        }

        return new FrontDoorView(
            account.DisplayName,
            account.CompanyName,
            IsAdministrator: false,
            await MyRunAsync(account.CompanyName).ConfigureAwait(false));
    }

    /// <summary>The run the signed-in company plays in, or null when the host holds no such run.</summary>
    private async Task<Guid?> MyRunAsync(string? company)
    {
        if (company is not { Length: > 0 })
        {
            return null;
        }

        foreach (Guid id in _runs.Ids)
        {
            if (_runs.Contains(id) && await _runs.ReadAsync(id, run => PlaysHere(run, company)).ConfigureAwait(false))
            {
                return id;
            }
        }

        return null;
    }

    private static bool PlaysHere(HostedRun run, string company) =>
        run.Simulation.Companies.Any(candidate => string.Equals(candidate.Name, company, StringComparison.Ordinal));

    public async Task<PlayerView?> ForPlayerAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        PlayerAccount? account = await CurrentAccountAsync().ConfigureAwait(false);

        if (account?.CompanyName is not { Length: > 0 } companyName || !_runs.Contains(simulationId))
        {
            return null;
        }

        PlayerView? view = await _runs.ReadAsync(simulationId, run => Build(run, account, companyName)).ConfigureAwait(false);

        if (view is null)
        {
            return null;
        }

        // The resolver was taken from the scope the account was read in; it keeps its own cache.
        IReadOnlyDictionary<string, string> players = await _players!.PlayersByCompanyAsync(cancellationToken).ConfigureAwait(false);

        // The run knows a company is played by a human; the account knows who, so the name is added here.
        return view with
        {
            Leaderboard =
            [
                .. view.Leaderboard.Select(row => players.TryGetValue(row.Company, out string? player) ? row with { Player = player } : row),
            ],
        };
    }

    public Task PlaceBidAsync(Guid simulationId, int unitId, int vintage, decimal price, decimal volume, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.BidAtAuctionAsync(simulationId, actor, unitId, vintage, price, volume));

    public async Task<OrderOutcome> PlaceOrderAsync(
        Guid simulationId,
        int unitId,
        string product,
        string side,
        string kind,
        decimal volume,
        decimal? price,
        decimal? stopPrice,
        string fillPolicy,
        CancellationToken cancellationToken = default)
    {
        string actor = await CurrentActorAsync().ConfigureAwait(false)
            ?? throw new InvalidOperationException("Sign in before acting in a simulation.");

        try
        {
            return await _runs.PlaceOrderAsync(simulationId, actor, unitId, product, side, kind, volume, price, stopPrice, fillPolicy).ConfigureAwait(false);
        }
        catch (TradeRefusedException refused)
        {
            // A shut window, named so the screen can say it in the reader's language.
            return OrderOutcome.Refused(new OrderRefusal(refused.Refusal, refused.Message));
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            // An order the book would not take, or escrow the market could not set aside, in the
            // engine's own words.
            return OrderOutcome.Refused(new OrderRefusal(null, exception.Message));
        }
    }

    public Task CancelOrderAsync(Guid simulationId, int unitId, long orderId, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.CancelOrderAsync(simulationId, actor, unitId, orderId));

    public Task SetAutoTradeAsync(Guid simulationId, int unitId, bool enabled, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.SetMyAutoTradeAsync(simulationId, actor, unitId, enabled));

    public Task SetSurrenderAsync(Guid simulationId, decimal allowances, decimal offsets, decimal? bank, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.SetMySurrenderAsync(simulationId, actor, allowances, offsets, bank));

    public Task ShutdownUnitAsync(Guid simulationId, int unitId, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.ShutdownMyUnitAsync(simulationId, actor, unitId));

    public Task CancelBidAsync(Guid simulationId, int bidId, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.CancelBidAsync(simulationId, actor, bidId));

    public Task TransferHoldingsAsync(
        Guid simulationId,
        int fromUnitId,
        int toUnitId,
        string product,
        decimal volume,
        CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.TransferHoldingsAsync(simulationId, actor, fromUnitId, toUnitId, product, volume));

    public Task ImplementAbatementAsync(Guid simulationId, int unitId, int optionIndex, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.ImplementAbatementAsync(simulationId, actor, unitId, optionIndex));

    public Task SendOtcOfferAsync(Guid simulationId, int sellerUnitId, int buyerUnitId, string product, decimal price, decimal volume, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.SendOtcOfferAsync(simulationId, actor, sellerUnitId, buyerUnitId, product, price, volume));

    public Task SendOtcOfferAsync(Guid simulationId, int sellerUnitId, IReadOnlyList<int> buyerUnitIds, string product, decimal price, decimal volume, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.SendOtcOfferAsync(simulationId, actor, sellerUnitId, buyerUnitIds, product, price, volume));

    public Task CancelOtcOfferAsync(Guid simulationId, long offerId, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.CancelOtcOfferAsync(simulationId, actor, offerId));

    public Task AnswerOtcOfferAsync(Guid simulationId, int buyerUnitId, long offerId, bool accept, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.AnswerOtcOfferAsync(simulationId, actor, buyerUnitId, offerId, accept));

    public Task PostMessageAsync(Guid simulationId, string text, CancellationToken cancellationToken = default) =>
        ActAsync(actor => _runs.PostMessageAsync(simulationId, actor, text));

    private async Task ActAsync(Func<string, Task> action)
    {
        string actor = await CurrentActorAsync().ConfigureAwait(false)
            ?? throw new InvalidOperationException("Sign in before acting in a simulation.");

        await action(actor).ConfigureAwait(false);
    }

    private async Task<PlayerAccount?> CurrentAccountAsync()
    {
        AuthenticationState state = await _authentication.GetAuthenticationStateAsync().ConfigureAwait(false);
        string? identifier = state.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!int.TryParse(identifier, NumberStyles.Integer, CultureInfo.InvariantCulture, out int accountId))
        {
            return null;
        }

        // The session lives as long as one circuit, and the account it is signed in as does not
        // change under it (the company is claimed once, at registration), so it is read once rather
        // than on every once-a-second refresh.
        if (_account?.Id == accountId)
        {
            return _account;
        }

        using IServiceScope scope = _scopes.CreateScope();
        IAccountStore store = scope.ServiceProvider.GetRequiredService<IAccountStore>();

        _account = await store.FindByIdAsync(accountId).ConfigureAwait(false);
        _players = scope.ServiceProvider.GetRequiredService<AccountCompanyResolver>();

        return _account;
    }

    private static PlayerView? Build(HostedRun run, PlayerAccount account, string companyName)
    {
        Simulation simulation = run.Simulation;
        Company? company = simulation.Companies.FirstOrDefault(candidate => string.Equals(candidate.Name, companyName, StringComparison.Ordinal));

        if (company is null)
        {
            return null;
        }

        // Rules, books and markets come from the system the company plays in.
        TradingSystemScope books = run.ScopeFor(company.System);
        Parameters parameters = books.Rules;
        int played = simulation.CurrentYear;
        int year = Math.Max(1, played);
        bool started = played >= 1;
        // A year that has been closed has nothing left to count down; the screens show the
        // settlement instead of a countdown to an auction that is not coming.
        bool yearOver = simulation.State is SimulationState.YearEnded or SimulationState.GameEnded;
        Standing standing = new(books);
        List<ProductView> tradable =
        [
            .. Enumerable.Range(1, parameters.Years).Select(ProductView.Allowance),
            ProductView.Offset,
        ];

        return new PlayerView(
            simulation.Id,
            simulation.Name,
            simulation.Seed,
            simulation.State.ToString(),
            year,
            parameters.Years,
            run.Clock.CurrentAuction,
            parameters.AuctionsPerYear,
            run.Clock.IsAuctionOpen,
            run.Clock.State == SimulationState.Running,
            yearOver ? TimeSpan.Zero : run.Clock.TimeLeftInYear,
            yearOver ? TimeSpan.Zero : run.Clock.TimeToAuctionOpen,
            yearOver ? TimeSpan.Zero : run.Clock.TimeToAuctionClose,
            account.DisplayName,
            company.Name,
            company.Sector.Name,
            company.Owner.Name,
            company.Owner.Kind == PlayerKind.Ai,
            CompanyViews.BuildFinance(books, company, year, started),
            CompanyViews.BuildCompliance(books, company, year, started),
            CompanyViews.BuildPosition(books, standing, company, year, started),
            CompanyViews.BuildUnits(books, standing, company, year, started),
            CompanyViews.BuildAbatements(books, company, year, PlayerView.PointIn(year, parameters.YearLength, yearOver ? TimeSpan.Zero : run.Clock.TimeLeftInYear)),
            MarketViews.BuildAuctions(run, company),
            started ? MarketViews.BuildAuction(run.MarketsOf(company).Auctions.ForSection(year, run.Clock.CurrentAuction), company) : null,
            started ? MarketViews.AuctionableForYear(run, company, year) : 0m,
            MarketViews.BuildBooks(books, run, company, tradable),
            tradable,
            SystemViews.BuildCounterparties(run, books, company),
            MarketViews.BuildOffersToAnswer(run, company),
            MarketViews.BuildMyOffers(run, company),
            CompanyViews.BuildHoldings(books, company, tradable),
            parameters.LeaderboardVisible ? SystemViews.BuildLeaderboard(run, books, company) : [],
            // The system report walks every company and unit, so it is built once per change and the
            // same answer is handed to every player; before the first year starts nothing is reported.
            run.Shared($"system-info:{books.TradingSystem.Id}", () => SystemViews.BuildSystemInfo(books, parameters, year, started)),
            // The room reads the room's lines; a line addressed to one company is that company's, which
            // is what keeps a sealed bid out of everybody else's feed.
            [.. run.Chat
                .Where(entry => entry.To is null || string.Equals(entry.To, company.Name, StringComparison.Ordinal))
                .TakeLast(50)
                .Select(entry => new ChatLine(entry.Year, entry.From, entry.Text))],
            run.MessagingEnabled)
        {
            TimeToHalt = run.Clock.TimeToHalt,
            MyOrders = MarketViews.BuildMyOrders(run, company),
            MissedOffers = MarketViews.BuildMissedOffers(run, company),
            CompanyReports = started ? [.. Enumerable.Range(1, year).Select(each => books.Finance.YearReport(company, each))] : [],
            LeaderboardYears = parameters.LeaderboardVisible && started
                ? [.. Enumerable.Range(1, year).Select(each => new LeaderboardYearView(each, SystemViews.BuildLeaderboard(run, books, company, each)))]
                : [],
            Surrender = started && books.Compliance.For(company, year) is null
                ? CompanyViews.BuildSurrender(books, standing, company, year)
                : null,
            UnitHoldings = CompanyViews.BuildUnitHoldings(books, standing, company, year, tradable, started),
        };
    }
}
