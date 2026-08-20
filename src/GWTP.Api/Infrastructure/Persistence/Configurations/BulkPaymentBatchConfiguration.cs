using GWTP.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GWTP.Api.Infrastructure.Persistence.Configurations;

public class BulkPaymentBatchConfiguration : IEntityTypeConfiguration<BulkPaymentBatch>
{
    public void Configure(EntityTypeBuilder<BulkPaymentBatch> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.OriginalFileName).HasMaxLength(500);
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz");
        builder.Property(x => x.CompletedAt).HasColumnType("timestamptz");
        builder.HasIndex(x => new { x.StateId, x.CreatedAt });

        builder.HasMany(x => x.Rows).WithOne(x => x.Batch)
            .HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Cascade);
    }
}
