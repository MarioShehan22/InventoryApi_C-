using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace InventoryApi.Services;

/// <summary>A business rule was violated. Turned into a ProblemDetails response with the given status code.</summary>
public class BusinessException : Exception
{
    public int StatusCode { get; }
    public string? Detail { get; }

    public BusinessException(string message, int statusCode = 409, string? detail = null) : base(message)
    {
        StatusCode = statusCode;
        Detail = detail;
    }
}

public class BusinessExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not BusinessException be) return false;

        httpContext.Response.StatusCode = be.StatusCode;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Title = be.Message,
            Detail = be.Detail,
            Status = be.StatusCode
        }, cancellationToken);
        return true;
    }
}

public static class Money
{
    public static decimal Tax(decimal subTotal, decimal discount, decimal ratePercent) =>
        Math.Round(Math.Max(subTotal - discount, 0m) * ratePercent / 100m, 2, MidpointRounding.AwayFromZero);

    public static decimal Total(decimal subTotal, decimal discount, decimal ratePercent) =>
        Math.Max(subTotal - discount, 0m) + Tax(subTotal, discount, ratePercent);
}

public static class DocNumber
{
    /// <summary>Temporary unique value used until the row id is known.</summary>
    public static string Temp() => "TMP-" + Guid.NewGuid().ToString("N")[..16];

    public static string Final(string prefix, int id) => $"{prefix}-{DateTime.UtcNow:yyyy}-{id:D6}";
}
