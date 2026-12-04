using LifePuzzle.Domain.GroceryLists;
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

        builder.Property(i => i.CreatedAtUtc)
            .IsRequired();

        builder.HasIndex(i => new { i.GroceryListId, i.CreatedAtUtc });

        builder.HasOne<GroceryList>()
            .WithMany()
            .HasForeignKey(i => i.GroceryListId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
