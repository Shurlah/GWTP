using GWTP.Api.Common.Models;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Admin;

// ─── Response ─────────────────────────────────────────────────────────────────

public record StateListItem(
    Guid StateId,
    string StateName,
    string StateCode,
    string Status,
    string ContactName,
    string ContactEmail,
    DateTime CreatedAt);

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class GetStatesHandler(AppDbContext db)
{
    public async Task<PaginatedResult<StateListItem>> Handle(
        int page,
        int pageSize,
        string? status,
        CancellationToken ct)
    {
        var query = db.States
            .IgnoreQueryFilters()
            .Where(s => !s.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(s => s.Status.ToString() == status);

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderBy(s => s.StateName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new StateListItem(
                s.Id,
                s.StateName,
                s.StateCode,
                s.Status.ToString(),
                s.ContactName,
                s.ContactEmail,
                s.CreatedAt))
            .ToListAsync(ct);

        return new PaginatedResult<StateListItem>
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        };
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class GetStatesEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/admin/states", Handle)
           .RequireAuthorization("SuperAdminPolicy")
           .WithName("GetStates")
           .WithSummary("List all onboarded states (super-admin only)")
           .WithTags("Admin")
           .Produces<ApiResponse<PaginatedResult<StateListItem>>>(StatusCodes.Status200OK);

    private static async Task<IResult> Handle(
        GetStatesHandler handler,
        CancellationToken ct,
        string? status = null,
        int page = 1,
        int pageSize = 20)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Max(1, page);
        var result = await handler.Handle(page, pageSize, status, ct);
        return Results.Ok(ApiResponse.Ok(result));
    }
}
