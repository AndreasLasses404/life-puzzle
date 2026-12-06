using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Pantry;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifePuzzle.Infrastructure.Persistence.Configurations;

public sealed class PantryItemConfiguration : IEntityTypeConfiguration<PantryItem>
{
    public void Configure(EntityTypeBuilder<PantryItem> builder)
    {
        builder.ToTable("PantryItems");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Name)
            .HasMaxLength(PantryItem.MaxNameLength)
            .IsRequired();

        builder.Property(i => i.Quantity)
            .HasPrecision(12, PantryItem.QuantityDecimals)
            .IsRequired();

        builder.Property(i => i.LowStockThreshold)
            .HasPrecision(12, PantryItem.QuantityDecimals);

        builder.Property(i => i.Unit)
            .HasMaxLength(PantryItem.MaxUnitLength);

        builder.Property(i => i.StoragePlace)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(i => i.FrozenOn);

        builder.Property(i => i.CreatedAtUtc)
            .IsRequired();

        builder.Ignore(i => i.IsLowStock);

        // Postgres' xmin system column as an optimistic concurrency token: two members counting the same
        // item at once get a conflict instead of one change silently overwriting the other.
        builder.Property<uint>("Version")
            .IsRowVersion();

        builder.HasIndex(i => new { i.HouseholdId, i.Name });

        builder.HasOne<Household>()
            .WithMany()
            .HasForeignKey(i => i.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
