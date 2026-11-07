using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarbonSim.Data.Persistence;

/// <summary>A sector of the trading system: its share of the cap and the projects its units may buy.</summary>
public sealed class SectorRecord
{
    public Guid SimulationId { get; set; }

    /// <summary>The trading system the sector belongs to; two systems may cover a sector of the same name.</summary>
    public int TradingSystemId { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal EmissionShare { get; set; }

    /// <summary>The sector's own free allocation share, or null for the system's.</summary>
    public decimal? FreeAllocationShare { get; set; }

    /// <summary>The sector's own emission variation range, or null for the system's.</summary>
    public decimal? EmissionVariationRange { get; set; }

    /// <summary>An optional intensity target in tCO2e per unit of output; null allocates by emission share.</summary>
    public decimal? IntensityBenchmark { get; set; }

    /// <summary>The share of the sector's companies run by bots, or null where the draft was arranged by hand.</summary>
    public decimal? AiShare { get; set; }

    /// <summary>How sharp the sector's bots are, or null for the exercise-wide difficulty.</summary>
    public CarbonSim.Engine.Bots.BotDifficulty? AiDifficulty { get; set; }
}

/// <summary>One abatement project on a sector's menu, with its cost and effect per tonne.</summary>
public sealed class AbatementMenuRecord
{
    public Guid SimulationId { get; set; }

    /// <summary>The trading system whose sector menu this is.</summary>
    public int TradingSystemId { get; set; }

    public string Sector { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    /// <summary>Position on the sector's menu; the order is what a unit's own menu is built from.</summary>
    public int Ordinal { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Share of the unit's baseline emissions the project removes each year.</summary>
    public decimal AnnualReductionShare { get; set; }

    public decimal UpfrontCostPerTonne { get; set; }

    public decimal AnnualNetRevenuePerTonne { get; set; }

    public decimal ImplementationYears { get; set; }

    public int LifetimeYears { get; set; }
}

internal sealed class SectorRecordConfiguration : IEntityTypeConfiguration<SectorRecord>
{
    public void Configure(EntityTypeBuilder<SectorRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Sectors");
        builder.HasKey(sector => new { sector.SimulationId, sector.TradingSystemId, sector.Name });
        builder.Property(sector => sector.Name).HasMaxLength(120);

        builder
            .HasOne<SimulationRecord>()
            .WithMany()
            .HasForeignKey(sector => sector.SimulationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AbatementMenuRecordConfiguration : IEntityTypeConfiguration<AbatementMenuRecord>
{
    public void Configure(EntityTypeBuilder<AbatementMenuRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("AbatementMenu");
        builder.HasKey(menu => new { menu.SimulationId, menu.TradingSystemId, menu.Sector, menu.Code });
        builder.Property(menu => menu.Sector).HasMaxLength(120);
        builder.Property(menu => menu.Code).HasMaxLength(60);
        builder.Property(menu => menu.Name).IsRequired().HasMaxLength(200);

        // No foreign key to the sector row: a sector's key now carries the system, and SQLite's table
        // rebuild for that key change cannot carry a dependent foreign key across it. The menu is tied
        // to its sector by name and system, which the mapper writes together, and to the run by the
        // cascade below.
        builder
            .HasOne<SimulationRecord>()
            .WithMany()
            .HasForeignKey(menu => menu.SimulationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
