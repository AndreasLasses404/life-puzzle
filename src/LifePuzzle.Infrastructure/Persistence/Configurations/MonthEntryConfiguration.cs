using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Members;
using LifePuzzle.Domain.Months;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifePuzzle.Infrastructure.Persistence.Configurations;

public sealed class MonthEntryConfiguration : IEntityTypeConfiguration<MonthEntry>
{
    public void Configure(EntityTypeBuilder<MonthEntry> builder)
    {
        builder.ToTable("MonthEntries");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Kind)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(e => e.Description)
            .HasMaxLength(MonthEntry.MaxDescriptionLength)
            .IsRequired();

        builder.Property(e => e.Amount)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(e => e.CreatedAtUtc)
            .IsRequired();

        builder.HasIndex(e => new { e.MonthId, e.Kind });

        builder.HasOne<Month>()
            .WithMany()
            .HasForeignKey(e => e.MonthId)
            .OnDelete(DeleteBehavior.Cascade);

        // NO ACTION rather than RESTRICT; see MonthConfiguration.
        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(e => e.MemberId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
