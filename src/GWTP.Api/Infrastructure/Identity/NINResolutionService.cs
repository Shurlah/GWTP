using GWTP.Api.Common.Extensions;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace GWTP.Api.Infrastructure.Identity;

public class NINResolutionService(
    AppDbContext db,
    YouverifyClient youverify,
    IMemoryCache cache,
    IConfiguration config,
    ILogger<NINResolutionService> logger)
{
    private static string CacheKey(string nin) => $"nin_identity:{nin}";

    public async Task<PlayerIdentity> ResolveAsync(
        string nin,
        Guid stateId,
        Guid? requestId,
        Guid? batchId,
        CancellationToken ct)
    {
        var masked = YouverifyClient.Mask(nin);

        // 1. Memory cache
        if (cache.TryGetValue<PlayerIdentity>(CacheKey(nin), out var cached))
        {
            logger.LogInformation("NIN {MaskedNin} resolved from cache", masked);
            return cached!;
        }

        // 2. DB lookup
        var fromDb = await db.PlayerIdentities
            .FirstOrDefaultAsync(p => p.NIN == nin, ct);

        if (fromDb is not null)
        {
            cache.Set(CacheKey(nin), fromDb, TimeSpan.FromHours(24));
            logger.LogInformation("NIN {MaskedNin} resolved from DB", masked);
            return fromDb;
        }

        // 3. Youverify API
        try
        {
            var token = await GetApiTokenAsync(stateId, ct);
            var verification = await youverify.VerifyNINAsync(nin, token, ct);

            var identity = new PlayerIdentity
            {
                Id = Guid.NewGuid(),
                NIN = nin,
                FullName = verification.FullName,
                DateOfBirth = verification.DateOfBirth,
                StateOfResidence = verification.StateOfResidence,
                PhoneNumber = verification.PhoneNumber,
                ResidencyStatus = verification.IsResident
                    ? ResidencyStatus.Resident
                    : ResidencyStatus.NonResident,
                VerificationSource = "Youverify",
                LastVerifiedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow
            };

            db.PlayerIdentities.Add(identity);
            await db.SaveChangesAsync(ct);

            cache.Set(CacheKey(nin), identity, TimeSpan.FromHours(24));
            return identity;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("NIN resolution failed for {MaskedNin} StateId={StateId}: {Error}",
                masked, stateId, ex.Message);

            var failureId = await RecordFailureAsync(nin, stateId, requestId, batchId, ex.Message, ct);
            throw new NINResolutionFailedException(masked, ex.Message, failureId);
        }
    }

    private async Task<string> GetApiTokenAsync(Guid stateId, CancellationToken ct)
    {
        var identityConfig = await db.StateIdentityConfigs
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.StateId == stateId && c.IsActive, ct);

        if (identityConfig is not null)
        {
            var jwtSecret = config["Jwt:Secret"]!;
            return EncryptionHelper.Decrypt(identityConfig.ClientSecret, jwtSecret);
        }

        return config["Youverify:DefaultToken"]
            ?? throw new InvalidOperationException("No Youverify credentials configured for this state.");
    }

    private async Task<Guid> RecordFailureAsync(
        string nin,
        Guid stateId,
        Guid? requestId,
        Guid? batchId,
        string error,
        CancellationToken ct)
    {
        try
        {
            var existing = await db.NINResolutionFailures
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(f => f.NIN == nin
                    && f.StateId == stateId
                    && f.Status == NINFailureStatus.Failed, ct);

            if (existing is not null)
            {
                existing.AttemptCount++;
                existing.LastError = error;
                existing.LastAttemptAt = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return existing.Id;
            }

            var failure = new NINResolutionFailure
            {
                Id = Guid.NewGuid(),
                StateId = stateId,
                NIN = nin,
                RequestId = requestId,
                BatchId = batchId,
                LastError = error,
                AttemptCount = 1,
                LastAttemptAt = DateTime.UtcNow,
                Status = NINFailureStatus.Failed,
                CreatedAt = DateTime.UtcNow
            };

            db.NINResolutionFailures.Add(failure);
            await db.SaveChangesAsync(ct);
            return failure.Id;
        }
        catch (Exception dbEx)
        {
            logger.LogError("Failed to record NIN failure for {StateId}: {Error}", stateId, dbEx.Message);
            return Guid.Empty;
        }
    }
}

public sealed class NINResolutionFailedException(string maskedNin, string detail, Guid failureId)
    : Exception($"NIN resolution failed for {maskedNin}: {detail}")
{
    public string MaskedNin { get; } = maskedNin;
    public Guid FailureId { get; } = failureId;
}
