using GWTP.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GWTP.Api.Infrastructure.Persistence.Configurations;

public class StateBankingConfigConfiguration : IEntityTypeConfiguration<StateBankingConfig>
{
    public void Configure(EntityTypeBuilder<StateBankingConfig> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.IrsName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.BankAccountNumber).HasMaxLength(20).IsRequired();
        builder.Property(x => x.BankCode).HasMaxLength(10).IsRequired();
        builder.Property(x => x.AccountName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.GovernmentSplitPercent).HasColumnType("decimal(5,2)");
        builder.Property(x => x.PlatformSplitPercent).HasColumnType("decimal(5,2)");
        builder.Property(x => x.PaystackSubAccountCode).HasMaxLength(100);
        builder.Property(x => x.ValidFrom).HasColumnType("timestamptz");
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz");
        builder.HasIndex(x => new { x.StateId, x.IsActive });
    }
}
