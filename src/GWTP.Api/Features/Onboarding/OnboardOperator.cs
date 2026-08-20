using FluentValidation;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Onboarding;

// ─── Request ──────────────────────────────────────────────────────────────────

public record OnboardOperatorRequest(
    Guid StateId,
    string OperatorName,
    string Tin,
    string ContactEmail,
    string? WebhookCallbackUrl);

// ─── Response ─────────────────────────────────────────────────────────────────

public record OnboardOperatorResponse(
    Guid OperatorId,
    string OperatorName,
    string LoginEmail,
    string TemporaryPassword,
    string Note);

// ─── Validator ────────────────────────────────────────────────────────────────

public sealed class OnboardOperatorValidator : AbstractValidator<OnboardOperatorRequest>
{
    public OnboardOperatorValidator()
    {
        RuleFor(x => x.StateId).NotEmpty();
        RuleFor(x => x.OperatorName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Tin).NotEmpty().MaximumLength(20);
        RuleFor(x => x.ContactEmail).NotEmpty().EmailAddress().MaximumLength(255);
        RuleFor(x => x.WebhookCallbackUrl)
            .Must(u => u == null || Uri.TryCreate(u, UriKind.Absolute, out _))
            .WithMessage("WebhookCallbackUrl must be a valid URL.");
    }
}

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class OnboardOperatorHandler(
    AppDbContext db,
    ILogger<OnboardOperatorHandler> logger)
{
    public async Task<OnboardOperatorResponse> Handle(
        OnboardOperatorRequest request,
        CancellationToken ct)
    {
        var stateExists = await db.States
            .IgnoreQueryFilters()
            .AnyAsync(s => s.Id == request.StateId && !s.IsDeleted, ct);

        if (!stateExists)
            throw new KeyNotFoundException($"State {request.StateId} not found.");

        var emailTaken = await db.Operators
            .IgnoreQueryFilters()
            .AnyAsync(o => o.StateId == request.StateId
                        && o.ContactEmail == request.ContactEmail
                        && !o.IsDeleted, ct);

        if (emailTaken)
            throw new InvalidOperationException(
                $"An operator with email '{request.ContactEmail}' already exists in this state.");

        var tempPassword = GenerateTempPassword();

        var op = new Operator
        {
            Id = Guid.NewGuid(),
            StateId = request.StateId,
            OperatorName = request.OperatorName,
            Tin = request.Tin,
            ContactEmail = request.ContactEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword),
            WebhookCallbackUrl = request.WebhookCallbackUrl,
            Status = OperatorStatus.Active,
            MustChangePassword = true,
            CreatedAt = DateTime.UtcNow
        };

        db.Operators.Add(op);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Operator onboarded: {OperatorName} Id={OperatorId} StateId={StateId}",
            op.OperatorName, op.Id, op.StateId);

        return new OnboardOperatorResponse(
            OperatorId: op.Id,
            OperatorName: op.OperatorName,
            LoginEmail: op.ContactEmail,
            TemporaryPassword: tempPassword,
            Note: "A temporary password has been issued. The operator must change it on first login.");
    }

    private static string GenerateTempPassword() =>
        $"tmp_{Convert.ToBase64String(Guid.NewGuid().ToByteArray())[..10]}";
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class OnboardOperatorEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/onboarding/operators", Handle)
           .RequireAuthorization("SuperAdminPolicy")
           .WithName("OnboardOperator")
           .WithSummary("Register a new operator under a state")
           .WithTags("Onboarding")
           .Produces<ApiResponse<OnboardOperatorResponse>>(StatusCodes.Status201Created)
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
           .Produces<ApiResponse<object>>(StatusCodes.Status409Conflict);

    private static async Task<IResult> Handle(
        OnboardOperatorRequest request,
        OnboardOperatorHandler handler,
        OnboardOperatorValidator validator,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Results.BadRequest(ApiResponse.ValidationFail<OnboardOperatorResponse>(
                validation.ToDictionary()));

        try
        {
            var result = await handler.Handle(request, ct);
            return Results.Created($"/api/v1/admin/operators/{result.OperatorId}",
                ApiResponse.Ok(result));
        }
        catch (KeyNotFoundException ex)
        {
            return Results.NotFound(ApiResponse.Fail<OnboardOperatorResponse>("NOT_FOUND", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.Conflict(ApiResponse.Fail<OnboardOperatorResponse>("DUPLICATE_EMAIL", ex.Message));
        }
    }
}
