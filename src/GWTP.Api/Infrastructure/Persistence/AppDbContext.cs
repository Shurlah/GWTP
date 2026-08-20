using GWTP.Api.Domain.Entities;
using GWTP.Api.Infrastructure.MultiTenancy;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant)
    : DbContext(options)
{
    public DbSet<State> States => Set<State>();
    public DbSet<StateBankingConfig> StateBankingConfigs => Set<StateBankingConfig>();
    public DbSet<StateIdentityConfig> StateIdentityConfigs => Set<StateIdentityConfig>();
    public DbSet<Operator> Operators => Set<Operator>();
    public DbSet<PlayerIdentity> PlayerIdentities => Set<PlayerIdentity>();
    public DbSet<PaymentRequest> PaymentRequests => Set<PaymentRequest>();
    public DbSet<BulkPaymentBatch> BulkPaymentBatches => Set<BulkPaymentBatch>();
    public DbSet<BulkPaymentRow> BulkPaymentRows => Set<BulkPaymentRow>();
    public DbSet<NINResolutionFailure> NINResolutionFailures => Set<NINResolutionFailure>();
    public DbSet<TaxReceipt> TaxReceipts => Set<TaxReceipt>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Referencing these as instance properties lets EF Core re-evaluate them
    // per query against the current DbContext instance (not baked in at model-build time)
    private bool IsTenantFiltered => tenant.Role != "SuperAdmin" && tenant.StateId != Guid.Empty;
    private Guid CurrentStateId => tenant.StateId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Filters always registered; IsTenantFiltered gates whether StateId check applies.
        // Using DbContext instance properties so values are resolved per-query, not at model-build time.
        modelBuilder.Entity<StateBankingConfig>()
            .HasQueryFilter(x => !IsTenantFiltered || x.StateId == CurrentStateId);
        modelBuilder.Entity<StateIdentityConfig>()
            .HasQueryFilter(x => !IsTenantFiltered || x.StateId == CurrentStateId);
        modelBuilder.Entity<Operator>()
            .HasQueryFilter(x => !IsTenantFiltered || x.StateId == CurrentStateId);
        modelBuilder.Entity<PaymentRequest>()
            .HasQueryFilter(x => !IsTenantFiltered || x.StateId == CurrentStateId);
        modelBuilder.Entity<BulkPaymentBatch>()
            .HasQueryFilter(x => !IsTenantFiltered || x.StateId == CurrentStateId);
        modelBuilder.Entity<BulkPaymentRow>()
            .HasQueryFilter(x => !IsTenantFiltered || x.StateId == CurrentStateId);
        modelBuilder.Entity<NINResolutionFailure>()
            .HasQueryFilter(x => !IsTenantFiltered || x.StateId == CurrentStateId);
        modelBuilder.Entity<TaxReceipt>()
            .HasQueryFilter(x => !IsTenantFiltered || x.StateId == CurrentStateId);
    }
}
