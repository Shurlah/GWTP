using GWTP.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GWTP.Api.Infrastructure.Persistence.Configurations;

public class NINResolutionFailureConfiguration : IEntityTypeConfiguration<NINResolutionFailure>
{
    public void Configure(EntityTypeBuilder<NINResolutionFailure> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.NIN).HasMaxLength(11).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(2000);
        builder.Property(x => x.ReviewNotes).HasMaxLength(2000);
        builder.Property(x => x.ResolvedBy).HasMaxLength(255);
        builder.Property(x => x.LastAttemptAt).HasColumnType("timestamptz");
        builder.Property(x => x.ResolvedAt).HasColumnType("timestamptz");
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz");
        builder.HasIndex(x => new { x.StateId, x.Status });
        builder.HasIndex(x => new { x.StateId, x.CreatedAt });
    }
}
