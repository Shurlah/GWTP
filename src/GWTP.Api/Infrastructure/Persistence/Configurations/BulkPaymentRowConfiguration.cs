using GWTP.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GWTP.Api.Infrastructure.Persistence.Configurations;

public class BulkPaymentRowConfiguration : IEntityTypeConfiguration<BulkPaymentRow>
{
    public void Configure(EntityTypeBuilder<BulkPaymentRow> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.NIN).HasMaxLength(11).IsRequired();
        builder.Property(x => x.OperatorRef).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(255).IsRequired();
        builder.Property(x => x.GrossWinnings).HasColumnType("decimal(18,2)");
        builder.Property(x => x.DeductibleStake).HasColumnType("decimal(18,2)");
        builder.Property(x => x.LossesIncurred).HasColumnType("decimal(18,2)");
        builder.Property(x => x.AccountNumber).HasMaxLength(20).IsRequired();
        builder.Property(x => x.BankCode).HasMaxLength(10).IsRequired();
        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz");
        builder.HasIndex(x => new { x.BatchId, x.Status });
    }
}
