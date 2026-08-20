using GWTP.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GWTP.Api.Infrastructure.Persistence.Configurations;

public class PlayerIdentityConfiguration : IEntityTypeConfiguration<PlayerIdentity>
{
    public void Configure(EntityTypeBuilder<PlayerIdentity> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.NIN).HasMaxLength(11).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(300).IsRequired();
        builder.Property(x => x.StateOfResidence).HasMaxLength(100);
        builder.Property(x => x.DateOfBirth).HasMaxLength(20);
        builder.Property(x => x.PhoneNumber).HasMaxLength(20);
        builder.Property(x => x.VerificationSource).HasMaxLength(50);
        builder.Property(x => x.LastVerifiedAt).HasColumnType("timestamptz");
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz");
        builder.HasIndex(x => x.NIN).IsUnique();
    }
}
