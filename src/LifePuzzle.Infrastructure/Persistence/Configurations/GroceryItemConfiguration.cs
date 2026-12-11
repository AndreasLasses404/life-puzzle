using LifePuzzle.Domain.GroceryLists;
using LifePuzzle.Domain.Pantry;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifePuzzle.Infrastructure.Persistence.Configurations;

public sealed class GroceryItemConfiguration : IEntityTypeConfiguration<GroceryItem>
{
    public void Configure(EntityTypeBuilder<GroceryItem> builder)
    {
        builder.ToTable("GroceryItems");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Name)
            .HasMaxLength(GroceryItem.MaxNameLength)
            .IsRequired();

        builder.Property(i => i.Quantity)
            .HasMaxLength(GroceryItem.MaxQuantityLength);

        builder.Property(i => i.PantryQuantity)
            .HasPrecision(12, PantryItem.QuantityDecimals);

        builder.Property(i => i.CreatedAtUtc)
            .IsRequired();

        builder.Property(i => i.Position)
            .IsRequired();

        builder.HasIndex(i => new { i.GroceryListId, i.CreatedAtUtc });

        builder.HasIndex(i => new { i.GroceryListId, i.CategoryId, i.Position });

        builder.HasOne<GroceryList>()
            .WithMany()
            .HasForeignKey(i => i.GroceryListId)
            .OnDelete(DeleteBehavior.Cascade);

        // A category that still has items cannot be deleted; the service checks first, the database settles races.
        builder.HasOne(i => i.Category)
            .WithMany()
            .HasForeignKey(i => i.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => i.CategoryId);

        // Deleting a pantry item only unlinks the grocery items that restock it.
        builder.HasOne<PantryItem>()
            .WithMany()
            .HasForeignKey(i => i.PantryItemId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
