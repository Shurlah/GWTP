using GWTP.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GWTP.Api.Infrastructure.Persistence.Configurations;

public class StateIdentityConfigConfiguration : IEntityTypeConfiguration<StateIdentityConfig>
{
    public void Configure(EntityTypeBuilder<StateIdentityConfig> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.Provider).HasMaxLength(50).IsRequired();
        builder.Property(x => x.ClientId).HasMaxLength(255).IsRequired();
        builder.Property(x => x.ClientSecret).HasMaxLength(1024).IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz");
        builder.HasIndex(x => new { x.StateId, x.IsActive });
    }
}
