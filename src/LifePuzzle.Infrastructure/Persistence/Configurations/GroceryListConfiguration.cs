using LifePuzzle.Domain.GroceryLists;
using LifePuzzle.Domain.Households;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifePuzzle.Infrastructure.Persistence.Configurations;

public sealed class GroceryListConfiguration : IEntityTypeConfiguration<GroceryList>
{
    public void Configure(EntityTypeBuilder<GroceryList> builder)
    {
        builder.ToTable("GroceryLists");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Name)
            .HasMaxLength(GroceryList.MaxNameLength)
            .IsRequired();

        builder.Property(l => l.CreatedAtUtc)
            .IsRequired();

        builder.HasIndex(l => new { l.HouseholdId, l.CreatedAtUtc });

        builder.HasOne<Household>()
            .WithMany()
            .HasForeignKey(l => l.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
