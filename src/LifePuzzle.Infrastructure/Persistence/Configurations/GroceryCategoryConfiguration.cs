using LifePuzzle.Domain.GroceryLists;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifePuzzle.Infrastructure.Persistence.Configurations;

public sealed class GroceryCategoryConfiguration : IEntityTypeConfiguration<GroceryCategory>
{
    public void Configure(EntityTypeBuilder<GroceryCategory> builder)
    {
        builder.ToTable("GroceryCategories");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name)
            .HasMaxLength(GroceryCategory.MaxNameLength)
            .IsRequired();

        builder.Property(c => c.NormalizedName)
            .HasMaxLength(GroceryCategory.MaxNameLength)
            .IsRequired();

        builder.Property(c => c.Position)
            .IsRequired();

        builder.Property(c => c.CreatedAtUtc)
            .IsRequired();

        // Names are unique within a list ignoring case; the position index serves the ordered reads.
        builder.HasIndex(c => new { c.GroceryListId, c.NormalizedName })
            .IsUnique();

        builder.HasIndex(c => new { c.GroceryListId, c.Position });

        builder.HasOne<GroceryList>()
            .WithMany()
            .HasForeignKey(c => c.GroceryListId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
