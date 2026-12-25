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

    /// <summary>
    /// The further trading systems of a multi-system exercise. The top-level parameters, sectors and
    /// companies are the first system, so a single-system draft reads and writes exactly as it always
    /// did and only a trainer who adds a system ever meets this list.
    /// </summary>
    public List<DraftSystem> Systems { get; set; } = [];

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

        ScenarioDraft draft = JsonSerializer.Deserialize<ScenarioDraft>(json, ReadOptions)
            ?? throw new InvalidOperationException("That scenario document is empty.");

        // A multi-system file is read with its first system in the draft's own fields, so the setup
        // screen keeps editing one system the way it always did, and the rest sit beside it.
        if (draft.Systems is { Count: > 0 })
        {
            DraftSystem first = draft.Systems[0];

            draft.Name ??= first.Name;
            draft.Parameters = first.Parameters ?? new DraftParameters();
            draft.Sectors = first.Sectors ?? [];
            draft.Companies = first.Companies ?? [];
            draft.Systems.RemoveAt(0);
        }

        return draft;
    }

    /// <summary>
    /// The draft as a scenario file. With one system it is the file it always was; with more, every
    /// system is written into a systems array, in the order the console lists them.
    /// </summary>
    public string ToJson()
    {
        if (Systems.Count == 0)
        {
            return JsonSerializer.Serialize(this, WriteOptions);
        }

        DraftFile file = new()
        {
            Name = Name,
            Seed = Seed,
            Systems = [System(), .. Systems.Select(system => system.ToFile())],
        };

        return JsonSerializer.Serialize(file, WriteOptions);
    }

    /// <summary>The first system, the one the setup screen's own fields edit.</summary>
    public DraftSystem System() => new()
    {
        Id = 1,
        Name = Name,
        Parameters = Parameters,
        Sectors = Sectors,
        Companies = Companies,
    };

    /// <summary>Every system, the first one first, as the console's picker and assignment table list them.</summary>
    public IReadOnlyList<DraftSystem> AllSystems => [System(), .. Systems];

    /// <summary>Adds a system from the first one's rules and sectors, with no companies of its own yet.</summary>
    public DraftSystem AddSystem(string name)
    {
        DraftSystem system = new()
        {
            Id = NextSystemId(),
            Name = name,
            Parameters = Copy(Parameters),
            Sectors = [.. Sectors.Select(Copy)],
        };

        Systems.Add(system);

        return system;
    }

    /// <summary>Copies a system, its rules, sectors and companies, under a new name and number.</summary>
    public DraftSystem DuplicateSystem(int systemId, string name)
    {
        DraftSystem source = FindSystem(systemId);
        DraftSystem copy = JsonSerializer.Deserialize<DraftSystem>(JsonSerializer.Serialize(source.ToFile(), WriteOptions), ReadOptions)
            ?? throw new InvalidOperationException("The system could not be copied.");

        copy.Id = NextSystemId();
        copy.Name = name;
        Systems.Add(copy);

        return copy;
    }

    /// <summary>Renames a system. The first system's name is the exercise name, so it renames that.</summary>
    public void RenameSystem(int systemId, string name)
    {
        if (systemId == 1)
        {
            Name = name;

            return;
        }

        FindSystem(systemId).Name = name;
    }

    /// <summary>Takes a system out, refusing the last one and one that still has companies.</summary>
    public void DeleteSystem(int systemId)
    {
        if (systemId == 1 && Systems.Count == 0)
        {
            throw new InvalidOperationException("An exercise needs at least one trading system.");
        }

        if (systemId == 1)
        {
            throw new InvalidOperationException("The first system cannot be removed; rename it or move its companies first.");
        }

        DraftSystem system = FindSystem(systemId);

        if (system.Companies.Count > 0)
        {
            throw new InvalidOperationException("Move this system's companies to another system before removing it.");
        }

        Systems.Remove(system);
    }

    /// <summary>Puts a company into another system, taking it out of the one it was in.</summary>
    public void AssignCompany(DraftCompany company, int toSystemId)
    {
        ArgumentNullException.ThrowIfNull(company);

        DraftSystem target = FindSystem(toSystemId);

        if (Companies.Remove(company))
        {
            target.Companies.Add(company);

            return;
        }

        foreach (DraftSystem system in Systems)
        {
            if (system.Companies.Remove(company))
            {
                target.Companies.Add(company);

                return;
            }
        }

        throw new InvalidOperationException($"Company '{company.Name}' is not part of this exercise.");
    }

    private DraftSystem FindSystem(int systemId)
    {
        if (systemId == 1)
        {
            return System();
        }

        return Systems.FirstOrDefault(system => system.Id == systemId)
            ?? throw new InvalidOperationException($"This exercise has no trading system {systemId}.");
    }

    private int NextSystemId() => (Systems.Count == 0 ? 1 : Systems.Max(system => system.Id ?? 1)) + 1;

    /// <summary>A deep copy of one part of the draft, so an edit of a copy never reaches the original.</summary>
    private static T Copy<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, WriteOptions), ReadOptions)
        ?? throw new InvalidOperationException("That part of the draft could not be copied.");

    /// <summary>A scenario file's shape for writing: the run's name and seed, and its systems.</summary>
    private sealed class DraftFile
    {
        public string? Name { get; set; }

        public ulong? Seed { get; set; }

        public List<DraftSystem> Systems { get; set; } = [];
    }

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

/// <summary>One trading system of a multi-system draft: its rules, sectors and companies.</summary>
public sealed class DraftSystem
{
    public int? Id { get; set; }

    public string? Name { get; set; }

    public DraftParameters? Parameters { get; set; }

    public List<DraftSector> Sectors { get; set; } = [];

    public List<DraftCompany> Companies { get; set; } = [];

    /// <summary>The system as a scenario file writes it, with every list present.</summary>
    public DraftSystem ToFile() => new()
    {
        Id = Id,
        Name = Name,
        Parameters = Parameters,
        Sectors = Sectors ?? [],
        Companies = Companies ?? [],
    };

    public override string ToString() => Name ?? $"System {Id}";
}


public sealed class DraftParameters
{
    public decimal? Cap { get; set; }

    public decimal? AnnualCapReductionRate { get; set; }

    public decimal? FreeAllocationShare { get; set; }

    public int? Years { get; set; }

    public decimal? OffsetUsageLimit { get; set; }

    public decimal? BankingLimit { get; set; }

    /// <summary>The most offsets a company may carry out of a year (absent means no limit).</summary>
    public decimal? OffsetCarryOverLimit { get; set; }

    public decimal? OffsetsFromOtherSystemsLimit { get; set; }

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

    /// <summary>Share of each year's auctionable volume withheld from the schedule (absent means zero).</summary>
    public decimal? GovernmentReservePercent { get; set; }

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

    /// <summary>The ISO code of the money the exercise is played in (absent means dollars).</summary>
    public string? CurrencyCode { get; set; }

    /// <summary>The sign the screens put beside the code (absent means the dollar sign).</summary>
    public string? CurrencySymbol { get; set; }

    /// <summary>Multiple of the year's average allowance price a tonne short costs (absent or 0 means the fixed rate only).</summary>
    public decimal? CarbonPenaltyMultiplier { get; set; }

    /// <summary>How far an order without a price may move from the last trade (absent means the volatility band).</summary>
    public decimal? MarketOrderVariationLimit { get; set; }

    /// <summary>The free share for each year, first year first (absent means the one share every year).</summary>
    public List<decimal>? FreeAllocationShareByYear { get; set; }

    /// <summary>How far a year's emissions may land from the forecast, either way (absent means not at all).</summary>
    public decimal? EmissionVariationRange { get; set; }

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

    /// <summary>An optional intensity target in tCO2e per unit of output (absent allocates by emission share).</summary>
    public decimal? IntensityBenchmark { get; set; }

    /// <summary>The share of the sector's companies run by bots (absent leaves owners as arranged).</summary>
    public decimal? AiShare { get; set; }

    /// <summary>Easy, Normal or Hard for the sector's bots (absent plays at the exercise difficulty).</summary>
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
    /// <remarks>Assumption (B3, reversible): the factor is scenario fiction like baseline emissions, not an
    /// administrator control, so the console offers no editor for it (see AllocationMethodPinTests).</remarks>
    public decimal? AllocationFactor { get; set; }

    /// <summary>The unit's yearly offset supply, carried through the setup screen untouched.</summary>
    public decimal? OffsetSupplyShare { get; set; }

    /// <summary>The most of its emissions the unit's abatement may remove (absent means all of them).</summary>
    public decimal? MaximumAbatementShare { get; set; }

    /// <summary>Whether a project that has run its life may be bought again (absent means no).</summary>
    public bool? AllowReimplement { get; set; }

    /// <summary>What the unit produces in a year, in the units the sector benchmark is quoted in.</summary>
    public decimal? AnnualOutput { get; set; }

    /// <summary>The unit's own projects beside its sector's menu (absent means none).</summary>
    public List<DraftAbatementOption>? AbatementOptions { get; set; }
}
