using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Invitations;
using LifePuzzle.Domain.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifePuzzle.Infrastructure.Persistence.Configurations;

public sealed class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
{
    public void Configure(EntityTypeBuilder<Invitation> builder)
    {
        builder.ToTable("Invitations");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Email)
            .HasMaxLength(Invitation.MaxEmailLength)
            .IsRequired();

        builder.Property(i => i.NormalizedEmail)
            .HasMaxLength(Invitation.MaxEmailLength)
            .IsRequired();

        builder.Property(i => i.InvitedByUserId)
            .HasMaxLength(Member.MaxUserIdLength)
            .IsRequired();

        builder.Property(i => i.CreatedAtUtc)
            .IsRequired();

        builder.HasIndex(i => new { i.HouseholdId, i.NormalizedEmail })
            .IsUnique();

        builder.HasIndex(i => i.NormalizedEmail);

        builder.HasOne<Household>()
            .WithMany()
            .HasForeignKey(i => i.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(i => i.MemberId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
