using GWTP.Api.Common.Models;
using GWTP.Api.Infrastructure.Payments;

namespace GWTP.Api.Features.Admin;

// ─── Response ─────────────────────────────────────────────────────────────────

public record GatewayHealthStatus(string Name, bool IsHealthy, string State);

public record GetGatewayStatusResponse(
    GatewayHealthStatus Paystack,
    GatewayHealthStatus Flutterwave,
    DateTime CheckedAt);

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class GetGatewayStatusHandler(PaymentGatewayOrchestrator orchestrator)
{
    public GetGatewayStatusResponse Handle()
    {
        var (paystackDown, flutterwaveDown) = orchestrator.GetCircuitStatus();

        return new GetGatewayStatusResponse(
            Paystack: new GatewayHealthStatus(
                "Paystack",
                IsHealthy: !paystackDown,
                State: paystackDown ? "Degraded (circuit open)" : "Healthy"),
            Flutterwave: new GatewayHealthStatus(
                "Flutterwave",
                IsHealthy: !flutterwaveDown,
                State: flutterwaveDown ? "Degraded (circuit open)" : "Healthy"),
            CheckedAt: DateTime.UtcNow);
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class GetGatewayStatusEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/admin/gateways/status", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("GetGatewayStatus")
           .WithSummary("Check the live health of Paystack and Flutterwave payment gateways")
           .WithTags("Admin")
           .Produces<ApiResponse<GetGatewayStatusResponse>>(StatusCodes.Status200OK);

    private static IResult Handle(GetGatewayStatusHandler handler)
    {
        var result = handler.Handle();
        return Results.Ok(ApiResponse.Ok(result));
    }
}
