using System.Diagnostics;
using System.Security.Claims;

namespace TeacherHiring.Api.Services;

public sealed class RequestLoggingMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        // ASP.NET Core may skip creating an Activity if diagnostic providers are disabled.
        using var trace = Activity.Current == null ? StartTrace(context.Request) : null;
        var started = Stopwatch.GetTimestamp();
        Exception? failure = null;
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            failure = ex;
            throw;
        }
        finally
        {
            var status = failure == null ? context.Response.StatusCode :
                context.RequestAborted.IsCancellationRequested ? 499 : 500;
            var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
            var subject = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            OperationLog.Api.Write("request", route, context.Request.Method, status,
                (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds, failure,
                ulong.TryParse(subject, out var id) ? id : null);
        }
    }

    private static Activity StartTrace(HttpRequest request)
    {
        var activity = new Activity("TeacherHiring.Request").SetIdFormat(ActivityIdFormat.W3C);
        if (ActivityContext.TryParse(request.Headers["traceparent"], null, out var parent))
            activity.SetParentId(parent.TraceId, parent.SpanId, parent.TraceFlags);
        return activity.Start();
    }
}
