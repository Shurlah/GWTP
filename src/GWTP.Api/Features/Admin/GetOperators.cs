using GWTP.Api.Common.Models;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Admin;

// ─── Response ─────────────────────────────────────────────────────────────────

public record OperatorListItem(
    Guid OperatorId,
    string OperatorName,
    string Tin,
    string ContactEmail,
    string Status,
    bool MustChangePassword,
    string? WebhookCallbackUrl,
    DateTime CreatedAt);

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class GetOperatorsHandler(AppDbContext db)
{
    public async Task<PaginatedResult<OperatorListItem>> Handle(
        int page,
        int pageSize,
        string? status,
        CancellationToken ct)
    {
        var query = db.Operators
            .Where(o => !o.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(o => o.Status.ToString() == status);

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderBy(o => o.OperatorName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new OperatorListItem(
                o.Id,
                o.OperatorName,
                o.Tin,
                o.ContactEmail,
                o.Status.ToString(),
                o.MustChangePassword,
                o.WebhookCallbackUrl,
                o.CreatedAt))
            .ToListAsync(ct);

        return new PaginatedResult<OperatorListItem>
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        };
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class GetOperatorsEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/admin/operators", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("GetOperators")
           .WithSummary("List operators for this state")
           .WithTags("Admin")
           .Produces<ApiResponse<PaginatedResult<OperatorListItem>>>(StatusCodes.Status200OK);

    private static async Task<IResult> Handle(
        GetOperatorsHandler handler,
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
