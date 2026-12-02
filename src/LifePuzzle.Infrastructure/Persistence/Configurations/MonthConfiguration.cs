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

        builder.Property(m => m.CreatedAtUtc)
            .IsRequired();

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

            // NO ACTION (checked at end of statement) rather than RESTRICT, so deleting a household
            // can cascade through months and members in a single statement.
            participant.HasOne<Member>()
                .WithMany()
                .HasForeignKey(p => p.MemberId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        builder.Navigation(m => m.Participants)
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasField("_participants");
    }
}
