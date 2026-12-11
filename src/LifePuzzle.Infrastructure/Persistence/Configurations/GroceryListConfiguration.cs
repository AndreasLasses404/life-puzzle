using LifePuzzle.Domain.GroceryLists;
using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Members;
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

        builder.Property(l => l.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(l => l.CreatedAtUtc)
            .IsRequired();

        builder.HasIndex(l => new { l.HouseholdId, l.Status, l.CreatedAtUtc });

        builder.HasOne<Household>()
            .WithMany()
            .HasForeignKey(l => l.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);

        // The shopper may leave the household; the list stays and simply has nobody shopping.
        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(l => l.ShopperMemberId)
            .OnDelete(DeleteBehavior.SetNull);

        // Likewise for the member who completed the list.
        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(l => l.CompletedByMemberId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
