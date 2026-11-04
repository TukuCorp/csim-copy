using CarbonSim.Engine.Bots;
using CarbonSim.Engine.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarbonSim.Data.Persistence;

/// <summary>
/// A saved run: one row per simulation, with everything else hanging off it under a cascading
/// delete. Saving is therefore "replace the graph", which is what a trainer's save does anyway.
/// </summary>
public sealed class SimulationRecord
{
    public Guid SimulationId { get; set; }

    public string Name { get; set; } = string.Empty;

    public ulong Seed { get; set; }

    /// <summary>
    /// Where the single random stream had got to. Restoring it is what makes a reloaded run
    /// continue with the same draws the original would have made.
    /// </summary>
    public ulong RandomState { get; set; }

    public SimulationState State { get; set; }

    public int CurrentYear { get; set; }

    public TradingSystemRecord? TradingSystem { get; set; }
}

/// <summary>One emissions trading system inside a saved run, with the parameters it ran under.</summary>
public sealed class TradingSystemRecord
{
    public Guid SimulationId { get; set; }

    public int TradingSystemId { get; set; }

    public string Name { get; set; } = string.Empty;

    public ParametersRecord? Parameters { get; set; }
}

/// <summary>The rules an administrator ran the trading system under; one row per trading system.</summary>
public sealed class ParametersRecord
{
    public Guid SimulationId { get; set; }

    public int TradingSystemId { get; set; }

    public decimal Cap { get; set; }

    public decimal AnnualCapReductionRate { get; set; }

    public decimal FreeAllocationShare { get; set; }

    public int Years { get; set; }

    public decimal OffsetUsageLimit { get; set; }

    public decimal BankingLimit { get; set; }

    public decimal PenaltyPerTonne { get; set; }

    public decimal PenaltyAllowanceDebit { get; set; }

    public decimal AuctionFloorPrice { get; set; }

    public decimal AuctionCeilingPrice { get; set; }

    public int AuctionsPerYear { get; set; }

    public TimeSpan YearLength { get; set; }

    public TimeSpan AuctionDuration { get; set; }

    public decimal VolatilityBand { get; set; }

    public decimal GovernmentReserveToAuctionPercent { get; set; }

    /// <summary>Share of the next year's volume a year's last auction sold forward.</summary>
    public decimal ForwardVintageShare { get; set; }

    /// <summary>Whether players may use the exchange.</summary>
    public bool ExchangeAccess { get; set; } = true;

    /// <summary>Whether players may use the OTC market.</summary>
    public bool OtcAccess { get; set; } = true;

    /// <summary>Whether players see the leaderboard.</summary>
    public bool LeaderboardVisible { get; set; } = true;

    /// <summary>Whether players may put their own units on AutoTrade.</summary>
    public bool AiTradeAssistance { get; set; }

    /// <summary>How sharp the exercise's bots are; a bot added mid-run plays at it.</summary>
    public BotDifficulty AiDifficulty { get; set; } = BotDifficulty.Normal;

    /// <summary>Whether the year end surrenders for every company; off, humans surrender what they set.</summary>
    public bool AutomaticSurrender { get; set; } = true;

    /// <summary>Whether every unused allowance is banked whatever the banking limit.</summary>
    public bool UnlimitedBanking { get; set; }

    /// <summary>Multiple of the year's average allowance price a tonne short costs; 0 leaves the fixed rate.</summary>
    public decimal CarbonPenaltyMultiplier { get; set; }

    /// <summary>How far an order without a price may move from the last trade; null is the volatility band.</summary>
    public decimal? MarketOrderVariationLimit { get; set; }

    /// <summary>The free share for each year, first year first; null or empty is the one share every year.</summary>
    public List<decimal>? FreeAllocationShareByYear { get; set; }

    /// <summary>How far a year's emissions may land from the forecast, either way; 0 draws nothing.</summary>
    public decimal EmissionVariationRange { get; set; }

    /// <summary>Whether the cap comes down in a straight line rather than by a share of what is left.</summary>
    public bool LinearCapReduction { get; set; }

    /// <summary>The share of each later vintage a year's auctions sell; null or empty is the one forward share.</summary>
    public List<decimal>? ForwardVintageShares { get; set; }

    /// <summary>Whether the year end banks what is left for a company surrendering by hand.</summary>
    public bool AutomaticBanking { get; set; } = true;

    /// <summary>Whether no credit limit binds and borrowing is free.</summary>
    public bool UnlimitedBudget { get; set; }

    /// <summary>The most offsets carried into the next year, as a share of the obligation; null is no limit.</summary>
    public decimal? OffsetCarryOverLimit { get; set; }

    /// <summary>Share of each vintage withheld from the auction schedule into the reserve.</summary>
    public decimal GovernmentReservePercent { get; set; }

    /// <summary>The three-letter code the exercise is shown in; null leaves it to the host.</summary>
    public string? CurrencyCode { get; set; }

    /// <summary>The sign written before an amount in the exercise's currency; null writes none.</summary>
    public string? CurrencySymbol { get; set; }

    /// <summary>How many of the exercise's currency one engine unit is worth; a run saved before this was 1.</summary>
    public decimal ExchangeRate { get; set; } = 1m;

    public decimal OverdraftInterestRate { get; set; }
}

/// <summary>The business-as-usual growth band a sector's units are drawn from.</summary>
public sealed class BausGrowthRecord
{
    public Guid SimulationId { get; set; }

    public int TradingSystemId { get; set; }

    public int BausGrowthId { get; set; }

    public string Sector { get; set; } = string.Empty;

    public decimal MinAnnualRate { get; set; }

    public decimal MaxAnnualRate { get; set; }
}

internal sealed class SimulationRecordConfiguration : IEntityTypeConfiguration<SimulationRecord>
{
    public void Configure(EntityTypeBuilder<SimulationRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Simulations");
        builder.HasKey(simulation => simulation.SimulationId);
        builder.Property(simulation => simulation.Name).IsRequired().HasMaxLength(200);

        // SQLite has no unsigned integers, so the seed and the stream position are stored as the
        // signed 64 bits of the same value rather than losing the top half of the range.
        builder.Property(simulation => simulation.Seed).HasConversion(value => ToSigned(value), value => ToUnsigned(value));
        builder.Property(simulation => simulation.RandomState).HasConversion(value => ToSigned(value), value => ToUnsigned(value));
        builder.Property(simulation => simulation.State).HasConversion<int>();

        builder
            .HasOne(simulation => simulation.TradingSystem)
            .WithOne()
            .HasForeignKey<TradingSystemRecord>(system => system.SimulationId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static long ToSigned(ulong value) => unchecked((long)value);

    private static ulong ToUnsigned(long value) => unchecked((ulong)value);
}

internal sealed class TradingSystemRecordConfiguration : IEntityTypeConfiguration<TradingSystemRecord>
{
    public void Configure(EntityTypeBuilder<TradingSystemRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("TradingSystems");
        builder.HasKey(system => new { system.SimulationId, system.TradingSystemId });
        builder.Property(system => system.Name).IsRequired().HasMaxLength(200);

        builder
            .HasOne(system => system.Parameters)
            .WithOne()
            .HasForeignKey<ParametersRecord>(parameters => new { parameters.SimulationId, parameters.TradingSystemId })
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ParametersRecordConfiguration : IEntityTypeConfiguration<ParametersRecord>
{
    public void Configure(EntityTypeBuilder<ParametersRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Property(parameters => parameters.CurrencyCode).HasMaxLength(3);
        builder.Property(parameters => parameters.CurrencySymbol).HasMaxLength(4);

        builder.ToTable("Parameters");
        builder.HasKey(parameters => new { parameters.SimulationId, parameters.TradingSystemId });
    }
}

internal sealed class BausGrowthRecordConfiguration : IEntityTypeConfiguration<BausGrowthRecord>
{
    public void Configure(EntityTypeBuilder<BausGrowthRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("BausGrowthBands");
        builder.HasKey(growth => new { growth.SimulationId, growth.BausGrowthId });
        builder.Property(growth => growth.Sector).IsRequired().HasMaxLength(120);

        builder
            .HasOne<ParametersRecord>()
            .WithMany()
            .HasForeignKey(growth => new { growth.SimulationId, growth.TradingSystemId })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
