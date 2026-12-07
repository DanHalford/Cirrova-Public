using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Cirrova.Api.Extensions;

internal static class RateLimitingExtensions
{
    internal const string PublicApiPolicy = "PublicApiRateLimit";
    internal const string AnonymousAuthPolicy = "AnonymousAuthRateLimit";

    internal static IServiceCollection AddPublicApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = async (ctx, ct) =>
            {
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    ctx.HttpContext.Response.Headers.RetryAfter =
                        ((int)retryAfter.TotalSeconds).ToString();

                ctx.HttpContext.Response.ContentType = "application/json";
                await ctx.HttpContext.Response.WriteAsync(
                    "{\"error\":\"Too many requests. Please slow down.\"}", ct);
            };

            // Sliding window: 600 requests per minute per org, in 6 segments of 10 s each.
            // Partitioned by org_id so one org cannot affect another.
            options.AddPolicy(PublicApiPolicy, httpCtx =>
            {
                var orgId = httpCtx.User.FindFirst("org_id")?.Value ?? "anonymous";

                return RateLimitPartition.GetSlidingWindowLimiter(orgId, _ =>
                    new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit          = 600,
                        Window               = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow    = 6,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit           = 0,
                    });
            });

            // Anonymous sign-in endpoints: 30 requests per minute per client IP.
            options.AddPolicy(AnonymousAuthPolicy, httpCtx =>
            {
                var ip = httpCtx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(ip, _ =>
                    new FixedWindowRateLimiterOptions
                    {
                        PermitLimit          = 30,
                        Window               = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit           = 0,
                    });
            });
        });

        return services;
    }
}
