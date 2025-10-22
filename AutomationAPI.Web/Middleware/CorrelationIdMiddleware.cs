using System.Diagnostics;

namespace AutomationAPI.Middleware
{
    public class CorrelationIdMiddleware
    {
        private readonly RequestDelegate _next;
        private const string CorrelationIdHeaderName = "X-Correlation-ID";

        public CorrelationIdMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var correlationId = GetOrGenerateCorrelationId(context);
            
            // Add to response headers
            context.Response.Headers[CorrelationIdHeaderName] = correlationId;
            
            // Add to trace context
            using var activity = ActivitySource.StartActivity("Request");
            activity?.SetTag("correlation.id", correlationId);
            
            // Add to log context
            using (Serilog.Context.LogContext.PushProperty("CorrelationId", correlationId))
            {
                await _next(context);
            }
        }

        private static string GetOrGenerateCorrelationId(HttpContext context)
        {
            // Try to get from request headers first
            if (context.Request.Headers.TryGetValue(CorrelationIdHeaderName, out var correlationId))
            {
                return correlationId.ToString();
            }

            // Generate new correlation ID
            return Guid.NewGuid().ToString("N")[..8];
        }

        private static readonly ActivitySource ActivitySource = new("AutomationAPI");
    }
}
