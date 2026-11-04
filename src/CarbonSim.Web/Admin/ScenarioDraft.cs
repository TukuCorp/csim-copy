using System.Text.Json;
using System.Text.Json.Serialization;
using CarbonSim.Engine.Scenarios;

namespace CarbonSim.Web.Admin;

/// <summary>
/// A scenario the administrator is composing, in the same shape as the scenario file the loader
/// reads. The console loads the configured scenario into one of these, the administrator changes
/// the parameters, sectors and abatement menus, and the draft is written back out as JSON for the
/// engine's own loader, so the console never builds engine objects itself and the same validation
/// the engine applies to a file applies to a form.
/// </summary>
public sealed class ScenarioDraft
{
    public string? Name { get; set; }

    public ulong? Seed { get; set; }

    public DraftParameters Parameters { get; set; } = new();

    public List<DraftSector> Sectors { get; set; } = [];

    public List<DraftCompany> Companies { get; set; } = [];

    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    public static ScenarioDraft Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        return JsonSerializer.Deserialize<ScenarioDraft>(json, ReadOptions)
            ?? throw new InvalidOperationException("That scenario document is empty.");
    }

    public string ToJson() => JsonSerializer.Serialize(this, WriteOptions);

    /// <summary>
    /// A scenario file brought in from outside, as a draft. The file is untrusted, so the engine's own
    /// loader reads it first and every problem it finds is thrown at once; only a file that would build
    /// a run becomes the draft.
    /// </summary>
    public static ScenarioDraft Import(string json, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(json);

        ScenarioLoader.LoadJson(json, sourceName);

        return Parse(json);
    }

    /// <summary>A copy, so an editor never mutates the draft the loader handed it.</summary>
    public ScenarioDraft Clone() => Parse(ToJson());
}

public sealed class DraftParameters
{
    public decimal? Cap { get; set; }

    public decimal? AnnualCapReductionRate { get; set; }

    public decimal? FreeAllocationShare { get; set; }

    public int? Years { get; set; }

    public decimal? OffsetUsageLimit { get; set; }

    /// <summary>The most offsets carried into the next year, as a share of the obligation (absent means no limit).</summary>
    public decimal? OffsetCarryOverLimit { get; set; }

    /// <summary>Share of each vintage withheld from the auction schedule (absent means none).</summary>
    public decimal? GovernmentReservePercent { get; set; }

    public decimal? BankingLimit { get; set; }

    public decimal? PenaltyPerTonne { get; set; }

    public decimal? PenaltyAllowanceDebit { get; set; }

    public decimal? AuctionFloorPrice { get; set; }

    public decimal? AuctionCeilingPrice { get; set; }

    public int? AuctionsPerYear { get; set; }

    public decimal? YearLengthMinutes { get; set; }

    public decimal? AuctionDurationMinutes { get; set; }

    public decimal? VolatilityBand { get; set; }

    public decimal? OverdraftInterestRate { get; set; }

    public decimal? GovernmentReserveToAuctionPercent { get; set; }

    /// <summary>Share of the next year's volume a year's last auction sells forward (absent means the engine's default).</summary>
    public decimal? ForwardVintageShare { get; set; }

    /// <summary>Exchange access for players (absent means open).</summary>
    public bool? ExchangeAccess { get; set; }

    /// <summary>OTC access for players (absent means open).</summary>
    public bool? OtcAccess { get; set; }

    /// <summary>Whether players see the leaderboard (absent means visible).</summary>
    public bool? LeaderboardVisible { get; set; }

    /// <summary>Whether players may put their own units on AutoTrade (absent means no).</summary>
    public bool? AiTradeAssistance { get; set; }

    /// <summary>Whether the clock stops after every auction (absent means no).</summary>
    public bool? PauseAfterAuction { get; set; }

    /// <summary>Seconds a pause after an auction waits before resuming itself (absent or 0 means the trainer resumes).</summary>
    public decimal? AutoResumeAfterAuctionSeconds { get; set; }

    /// <summary>Easy, Normal or Hard (absent means Normal).</summary>
    public string? AiDifficulty { get; set; }

    /// <summary>Whether the year end surrenders for every company (absent means yes).</summary>
    public bool? AutomaticSurrender { get; set; }

    /// <summary>Whether every unused allowance is banked whatever the banking limit (absent means no).</summary>
    public bool? UnlimitedBanking { get; set; }

    /// <summary>Whether the cap comes down in a straight line (absent means by a share of what is left).</summary>
    public bool? LinearCapReduction { get; set; }

    /// <summary>The share of each later vintage a year's auctions sell, next year's first (absent means the one forward share).</summary>
    public List<decimal>? ForwardVintageShares { get; set; }

    /// <summary>Whether the year end banks what a manual company has left (absent means yes).</summary>
    public bool? AutomaticBanking { get; set; }

    /// <summary>Whether no credit limit binds and borrowing is free (absent means no).</summary>
    public bool? UnlimitedBudget { get; set; }

    /// <summary>Multiple of the year's average allowance price a tonne short costs (absent or 0 means the fixed rate only).</summary>
    public decimal? CarbonPenaltyMultiplier { get; set; }

    /// <summary>How far an order without a price may move from the last trade (absent means the volatility band).</summary>
    public decimal? MarketOrderVariationLimit { get; set; }

    /// <summary>The free share for each year, first year first (absent means the one share every year).</summary>
    public List<decimal>? FreeAllocationShareByYear { get; set; }

    /// <summary>How far a year's emissions may land from the forecast, either way (absent means not at all).</summary>
    public decimal? EmissionVariationRange { get; set; }

    /// <summary>The three-letter code the exercise's money is shown in (absent leaves it to the host).</summary>
    public string? CurrencyCode { get; set; }

    /// <summary>The sign written before an amount (absent writes none).</summary>
    public string? CurrencySymbol { get; set; }

    /// <summary>How many of the exercise's currency one unit of the scenario's amounts is worth (absent means 1).</summary>
    public decimal? ExchangeRate { get; set; }

    public List<DraftGrowth> BausGrowthBySector { get; set; } = [];
}

public sealed class DraftGrowth
{
    public string? Sector { get; set; }

    public decimal? MinAnnualRate { get; set; }

    public decimal? MaxAnnualRate { get; set; }
}

public sealed class DraftSector
{
    public string? Name { get; set; }

    public decimal? EmissionShare { get; set; }

    /// <summary>The sector's own free allocation share (absent takes the system's).</summary>
    public decimal? FreeAllocationShare { get; set; }

    /// <summary>The sector's own emission variation range (absent takes the system's).</summary>
    public decimal? EmissionVariationRange { get; set; }

    /// <summary>Tonnes per unit of normal operating profit each unit is allocated in year 1 (absent allocates by share).</summary>
    public decimal? CarbonIntensityTarget { get; set; }

    /// <summary>How the intensity target moves each year (absent means it stays).</summary>
    public decimal? CarbonIntensityGrowth { get; set; }

    /// <summary>The share of the sector's companies the bots run, the last ones first (absent keeps each company's owner).</summary>
    public decimal? AiShare { get; set; }

    /// <summary>Easy, Normal or Hard for this sector's bots (absent takes the exercise's).</summary>
    public string? AiDifficulty { get; set; }

    public List<DraftAbatementOption> AbatementOptions { get; set; } = [];
}

public sealed class DraftAbatementOption
{
    public string? Code { get; set; }

    public string? Name { get; set; }

    public decimal? AnnualReductionShare { get; set; }

    public decimal? UpfrontCostPerTonne { get; set; }

    public decimal? AnnualNetRevenuePerTonne { get; set; }

    public decimal? ImplementationYears { get; set; }

    public int? LifetimeYears { get; set; }
}

public sealed class DraftCompany
{
    public string? Name { get; set; }

    public string? Sector { get; set; }

    public string? OwnerKind { get; set; }

    public decimal? Capital { get; set; }

    public decimal? OverdraftLimit { get; set; }

    public List<DraftUnit> Units { get; set; } = [];
}

public sealed class DraftUnit
{
    public string? Name { get; set; }

    public decimal? BaselineEmissions { get; set; }

    public decimal? NormalOperatingProfit { get; set; }

    /// <summary>How generously the unit was allocated, carried through the setup screen untouched.</summary>
    public decimal? AllocationFactor { get; set; }

    /// <summary>The unit's yearly offset supply, carried through the setup screen untouched.</summary>
    public decimal? OffsetSupplyShare { get; set; }

    /// <summary>The most of its emissions the unit's abatement may remove (absent means all of them).</summary>
    public decimal? MaximumAbatementShare { get; set; }

    /// <summary>Whether a project that has run its life may be bought again (absent means no).</summary>
    public bool? AllowReimplement { get; set; }

    /// <summary>The unit's own projects beside its sector's menu (absent means none).</summary>
    public List<DraftAbatementOption>? AbatementOptions { get; set; }
}
