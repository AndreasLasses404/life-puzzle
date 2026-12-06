using LifePuzzle.Domain.Households;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifePuzzle.Infrastructure.Persistence.Configurations;

public sealed class HouseholdConfiguration : IEntityTypeConfiguration<Household>
{
    public void Configure(EntityTypeBuilder<Household> builder)
    {
        builder.ToTable("Households");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.Name)
            .HasMaxLength(Household.MaxNameLength)
            .IsRequired();

        builder.Property(h => h.Currency)
            .HasMaxLength(Household.CurrencyLength)
            .IsRequired();

        builder.Property(h => h.CreatedAtUtc)
            .IsRequired();
    }
}
