using GWTP.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GWTP.Api.Infrastructure.Persistence.Configurations;

public class PaymentRequestConfiguration : IEntityTypeConfiguration<PaymentRequest>
{
    public void Configure(EntityTypeBuilder<PaymentRequest> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.OperatorRef).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NIN).HasMaxLength(11).IsRequired();
        builder.Property(x => x.WinnerEmail).HasMaxLength(255).IsRequired();
        builder.Property(x => x.WinnerAccountNumber).HasMaxLength(20).IsRequired();
        builder.Property(x => x.WinnerBankCode).HasMaxLength(10).IsRequired();
        builder.Property(x => x.GrossWinnings).HasColumnType("decimal(18,2)");
        builder.Property(x => x.DeductibleStake).HasColumnType("decimal(18,2)");
        builder.Property(x => x.LossesIncurred).HasColumnType("decimal(18,2)");
        builder.Property(x => x.NetWinnings).HasColumnType("decimal(18,2)");
        builder.Property(x => x.TaxRate).HasColumnType("decimal(5,4)");
        builder.Property(x => x.WithholdingTaxAmount).HasColumnType("decimal(18,2)");
        builder.Property(x => x.WinnerNetPayout).HasColumnType("decimal(18,2)");
        builder.Property(x => x.GovernmentShare).HasColumnType("decimal(18,2)");
        builder.Property(x => x.PlatformShare).HasColumnType("decimal(18,2)");
        builder.Property(x => x.GameType).HasMaxLength(100);
        builder.Property(x => x.GatewayReference).HasMaxLength(200);
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz");
        builder.Property(x => x.CompletedAt).HasColumnType("timestamptz");

        // Idempotency: unique per operator
        builder.HasIndex(x => new { x.OperatorId, x.OperatorRef }).IsUnique();
        builder.HasIndex(x => new { x.StateId, x.CreatedAt });
        builder.HasIndex(x => x.Status);

        builder.HasOne(x => x.Receipt).WithOne(x => x.Request)
            .HasForeignKey<TaxReceipt>(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
    }
}
