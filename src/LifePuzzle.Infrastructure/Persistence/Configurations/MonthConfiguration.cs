using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Members;
using LifePuzzle.Domain.Months;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifePuzzle.Infrastructure.Persistence.Configurations;

public sealed class MonthConfiguration : IEntityTypeConfiguration<Month>
{
    public void Configure(EntityTypeBuilder<Month> builder)
    {
        builder.ToTable("Months");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.FoodBudget)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(m => m.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(m => m.CreatedAtUtc)
            .IsRequired();

        // Deleting the source month must neither cascade to nor be blocked by the months copied from it.
        builder.HasOne<Month>()
            .WithMany()
            .HasForeignKey(m => m.CopiedFromMonthId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(m => new { m.HouseholdId, m.Year, m.MonthNumber })
            .IsUnique();

        builder.HasOne<Household>()
            .WithMany()
            .HasForeignKey(m => m.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Ignore(m => m.ParticipantIds);

        builder.OwnsMany(m => m.Participants, participant =>
        {
            participant.ToTable("MonthParticipants");
            participant.WithOwner().HasForeignKey("MonthId");
            participant.HasKey("MonthId", nameof(MonthParticipant.MemberId));

            // Cascade, not NO ACTION: Postgres checks a non-deferrable NO ACTION key at the end of each cascaded
            // delete, so deleting a household would fail on Members before Months has cascaded its rows away.
            // Deleting a member who is in a month is blocked by the application (Member.InUse).
            participant.HasOne<Member>()
                .WithMany()
                .HasForeignKey(p => p.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Navigation(m => m.Participants)
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasField("_participants");
    }
}
