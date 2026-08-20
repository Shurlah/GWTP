namespace GWTP.Api.Common.Models;

public record ApiResponse<T>
{
    public bool Success { get; init; }
    public T? Data { get; init; }
    public string? Message { get; init; }
    public string? ErrorCode { get; init; }
    public Dictionary<string, string[]>? ValidationErrors { get; init; }
}

public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data, string? message = null) =>
        new() { Success = true, Data = data, Message = message };

    public static ApiResponse<T> Fail<T>(string errorCode, string message, T? data = default) =>
        new() { Success = false, ErrorCode = errorCode, Message = message, Data = data };

    public static ApiResponse<T> ValidationFail<T>(IDictionary<string, string[]> errors) =>
        new()
        {
            Success = false,
            ErrorCode = "VALIDATION_FAILED",
            Message = "One or more validation errors occurred.",
            ValidationErrors = new Dictionary<string, string[]>(errors)
        };
}
