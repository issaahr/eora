using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using HouseholdExpenseManager.Api.Controllers;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace HouseholdExpenseManager.Api.Middlewares;

internal sealed class ApiRequestLimits
{
    public const string Policy = "ApiRequests";

    public int MaxBodyBytes { get; init; } = 64 * 1024;
    public int ReadsPerWindow { get; init; } = 120;
    public int WritesPerWindow { get; init; } = 60;
    public int WindowSeconds { get; init; } = 60;
    public int LoginAttemptsPerWindow { get; init; } = 5;

    public enum Group { Read, Write, Login }

    public static ApiRequestLimits ReadOptions(IConfiguration configuration)
    {
        ApiRequestLimits limits = configuration.GetSection("Security:RequestLimits").Get<ApiRequestLimits>() ?? new();
        if (limits.MaxBodyBytes <= 0 || limits.ReadsPerWindow <= 0 || limits.WritesPerWindow <= 0
            || limits.WindowSeconds <= 0 || limits.LoginAttemptsPerWindow <= 0)
        {
            throw new InvalidOperationException("Security:RequestLimits deve conter valores positivos.");
        }

        return limits;
    }

    public RateLimitPartition<(IPAddress? Client, Group Kind)> Partition(HttpContext context)
    {
        IPAddress? client = context.Connection.RemoteIpAddress;
        if (client is { IsIPv4MappedToIPv6: true })
        {
            client = client.MapToIPv4();
        }

        ControllerActionDescriptor? endpoint = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        Group kind = endpoint?.ControllerTypeInfo.AsType() == typeof(SessionController)
            && endpoint.ActionName == nameof(SessionController.Login)
            ? Group.Login
            : HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) ? Group.Read : Group.Write;

        return RateLimitPartition.GetFixedWindowLimiter((Client: client, Kind: kind), key => new FixedWindowRateLimiterOptions
        {
            PermitLimit = key.Kind switch
            {
                Group.Login => LoginAttemptsPerWindow,
                Group.Read => ReadsPerWindow,
                _ => WritesPerWindow
            },
            Window = TimeSpan.FromSeconds(WindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    }

    public static Task RejectOversizedBodyAsync(HttpContext context) => Results.Problem(
        statusCode: StatusCodes.Status413PayloadTooLarge,
        title: "O corpo da requisição excede o limite.",
        extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier }
    ).ExecuteAsync(context);

    public static ValueTask RejectRateLimitAsync(Microsoft.AspNetCore.RateLimiting.OnRejectedContext rejection, CancellationToken _)
    {
        if (rejection.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
        {
            rejection.HttpContext.Response.Headers.RetryAfter =
                Math.Max(1, Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        return new(Results.Problem(
            statusCode: StatusCodes.Status429TooManyRequests,
            title: "Limite de requisições atingido.",
            extensions: new Dictionary<string, object?> { ["traceId"] = rejection.HttpContext.TraceIdentifier }
        ).ExecuteAsync(rejection.HttpContext));
    }
}
