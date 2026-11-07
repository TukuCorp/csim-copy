using CarbonSim.Engine.Market;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarbonSim.Data.Persistence;

/// <summary>
/// One unit's share of what its company holds of one product (I6). The company's own balance is in
/// <see cref="LedgerAvailableRecord"/>; this says which unit's share each tonne of it is, so a run
/// reloaded with a transfer in it keeps the split.
/// </summary>
public sealed class UnitAllotmentRecord
{
    public Guid SimulationId { get; set; }

    public int UnitId { get; set; }

    public ProductKind ProductKind { get; set; }

    /// <summary>Zero for offsets, which carry no vintage.</summary>
    public int Vintage { get; set; }

    public decimal Volume { get; set; }
}

internal sealed class UnitAllotmentRecordConfiguration : IEntityTypeConfiguration<UnitAllotmentRecord>
{
    public void Configure(EntityTypeBuilder<UnitAllotmentRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("UnitAllotments");
        builder.HasKey(allotment => new { allotment.SimulationId, allotment.UnitId, allotment.ProductKind, allotment.Vintage });
        builder.Property(allotment => allotment.ProductKind).HasConversion<int>();

        builder
            .HasOne<UnitRecord>()
            .WithMany()
            .HasForeignKey(allotment => new { allotment.SimulationId, allotment.UnitId })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
