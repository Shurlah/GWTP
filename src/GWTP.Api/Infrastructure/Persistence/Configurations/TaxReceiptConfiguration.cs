using GWTP.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GWTP.Api.Infrastructure.Persistence.Configurations;

public class TaxReceiptConfiguration : IEntityTypeConfiguration<TaxReceipt>
{
    public void Configure(EntityTypeBuilder<TaxReceipt> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.ReceiptNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.WinnerName).HasMaxLength(300);
        builder.Property(x => x.NINMasked).HasMaxLength(20).IsRequired();
        builder.Property(x => x.WinnerEmail).HasMaxLength(255).IsRequired();
        builder.Property(x => x.GrossWinnings).HasColumnType("decimal(18,2)");
        builder.Property(x => x.WithholdingTax).HasColumnType("decimal(18,2)");
        builder.Property(x => x.NetPayout).HasColumnType("decimal(18,2)");
        builder.Property(x => x.TaxAuthorityName).HasMaxLength(300).IsRequired();
        builder.Property(x => x.OperatorName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ReceiptFileUrl).HasMaxLength(1000);
        builder.Property(x => x.IssuedAt).HasColumnType("timestamptz");
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz");
        builder.HasIndex(x => x.ReceiptNumber).IsUnique();
        builder.HasIndex(x => new { x.StateId, x.IssuedAt });
    }
}
