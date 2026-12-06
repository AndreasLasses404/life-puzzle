using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Invitations;
using LifePuzzle.Domain.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifePuzzle.Infrastructure.Persistence.Configurations;

public sealed class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> builder)
    {
        builder.ToTable("Members");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.Name)
            .HasMaxLength(Member.MaxNameLength)
            .IsRequired();

        builder.Property(m => m.CreatedAtUtc)
            .IsRequired();

        builder.Property(m => m.Role)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(MemberRole.Member)
            .HasSentinel((MemberRole)0)
            .IsRequired();

        builder.Property(m => m.Kind)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(MemberKind.Adult)
            .HasSentinel((MemberKind)0)
            .IsRequired();

        builder.Property(m => m.UserId)
            .HasMaxLength(Member.MaxUserIdLength);

        builder.Property(m => m.UserEmail)
            .HasMaxLength(Invitation.MaxEmailLength);

        builder.Ignore(m => m.IsLinked);

        // A user is at most one member per household.
        builder.HasIndex(m => new { m.HouseholdId, m.UserId })
            .IsUnique()
            .HasFilter("\"UserId\" IS NOT NULL");

        builder.HasIndex(m => m.UserId);

        builder.HasOne<Household>()
            .WithMany()
            .HasForeignKey(m => m.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
