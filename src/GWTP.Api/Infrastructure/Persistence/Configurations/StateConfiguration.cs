using GWTP.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GWTP.Api.Infrastructure.Persistence.Configurations;

public class StateConfiguration : IEntityTypeConfiguration<State>
{
    public void Configure(EntityTypeBuilder<State> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.StateName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.StateCode).HasMaxLength(3).IsRequired();
        builder.Property(x => x.ContactEmail).HasMaxLength(255).IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz");
        builder.Property(x => x.UpdatedAt).HasColumnType("timestamptz");
        builder.Property(x => x.DeletedAt).HasColumnType("timestamptz");
        builder.HasIndex(x => x.StateCode).IsUnique();
        builder.HasIndex(x => x.ContactEmail).IsUnique();
        builder.HasQueryFilter(x => !x.IsDeleted);

        builder.HasMany(x => x.BankingConfigs).WithOne(x => x.State)
            .HasForeignKey(x => x.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.IdentityConfigs).WithOne(x => x.State)
            .HasForeignKey(x => x.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Operators).WithOne(x => x.State)
            .HasForeignKey(x => x.StateId).OnDelete(DeleteBehavior.Restrict);
    }
}
