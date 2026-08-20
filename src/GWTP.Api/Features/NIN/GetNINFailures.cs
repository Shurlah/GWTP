using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.NIN;

// ─── Response ─────────────────────────────────────────────────────────────────

public record NINFailureItem(
    Guid Id,
    string NINMasked,
    string Status,
    string LastError,
    int AttemptCount,
    DateTime LastAttemptAt,
    Guid? BatchId,
    DateTime CreatedAt);

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class GetNINFailuresHandler(AppDbContext db)
{
    public async Task<PaginatedResult<NINFailureItem>> Handle(
        string? status,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var query = db.NINResolutionFailures.AsQueryable();

        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse<NINFailureStatus>(status, ignoreCase: true, out var parsed))
        {
            query = query.Where(f => f.Status == parsed);
        }

        var total = await query.CountAsync(ct);

        var raw = await query
            .OrderByDescending(f => f.LastAttemptAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(f => new
            {
                f.Id, f.NIN, f.Status, f.LastError,
                f.AttemptCount, f.LastAttemptAt, f.BatchId, f.CreatedAt
            })
            .ToListAsync(ct);

        // NIN masking must happen client-side (EF can't translate index/range operators)
        var items = raw.Select(f => new NINFailureItem(
            f.Id,
            f.NIN.Length >= 5 ? f.NIN[..3] + "****" + f.NIN[^2..] : "***",
            f.Status.ToString(),
            f.LastError,
            f.AttemptCount,
            f.LastAttemptAt,
            f.BatchId,
            f.CreatedAt)).ToList();

        return new PaginatedResult<NINFailureItem>
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        };
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class GetNINFailuresEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/admin/nin-failures", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("GetNINFailures")
           .WithSummary("List NIN resolution failures for this state")
           .WithTags("NIN")
           .Produces<ApiResponse<PaginatedResult<NINFailureItem>>>(StatusCodes.Status200OK);

    private static async Task<IResult> Handle(
        GetNINFailuresHandler handler,
        CancellationToken ct,
        string? status = null,
        int page = 1,
        int pageSize = 20)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Max(1, page);
        var result = await handler.Handle(status, page, pageSize, ct);
        return Results.Ok(ApiResponse.Ok(result));
    }
}
