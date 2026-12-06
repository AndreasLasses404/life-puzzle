using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Members;
using LifePuzzle.Domain.Schedule;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifePuzzle.Infrastructure.Persistence.Configurations;

public sealed class ScheduleEventConfiguration : IEntityTypeConfiguration<ScheduleEvent>
{
    public void Configure(EntityTypeBuilder<ScheduleEvent> builder)
    {
        builder.ToTable("ScheduleEvents");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Title)
            .HasMaxLength(ScheduleEvent.MaxTitleLength)
            .IsRequired();

        // Floating wall-clock times: no time zone is stored and nothing is converted to UTC.
        builder.Property(e => e.Start)
            .HasColumnType("timestamp without time zone")
            .IsRequired();

        builder.Property(e => e.End)
            .HasColumnType("timestamp without time zone")
            .IsRequired();

        builder.Property(e => e.RepeatDaysMask)
            .IsRequired();

        builder.Property(e => e.RepeatUntil)
            .HasColumnType("date");

        builder.Property(e => e.CreatedAtUtc)
            .IsRequired();

        builder.Ignore(e => e.RepeatDays);
        builder.Ignore(e => e.IsRecurring);

        // Supports the range query: one household's events by start.
        builder.HasIndex(e => new { e.HouseholdId, e.Start });

        builder.HasOne<Household>()
            .WithMany()
            .HasForeignKey(e => e.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);

        // Cascade like MonthEntries.MemberId: deleting a member deletes the events that are for them.
        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(e => e.MemberId)
            .OnDelete(DeleteBehavior.Cascade);

        // The creator may leave; the event stays.
        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(e => e.CreatedByMemberId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
