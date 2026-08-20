using System.Security.Claims;

namespace GWTP.Api.Infrastructure.MultiTenancy;

public class TenantMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var tc = (TenantContext)tenantContext;

            var stateIdClaim = context.User.FindFirst("state_id")?.Value;
            if (Guid.TryParse(stateIdClaim, out var stateId))
                tc.StateId = stateId;

            var operatorIdClaim = context.User.FindFirst("operator_id")?.Value;
            if (Guid.TryParse(operatorIdClaim, out var operatorId))
                tc.OperatorId = operatorId;

            tc.Role = context.User.FindFirst(ClaimTypes.Role)?.Value ?? "";
            tc.UserId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        }

        await next(context);
    }
}
