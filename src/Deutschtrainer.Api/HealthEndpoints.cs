namespace Deutschtrainer.Api;

public sealed record HealthResponse(string Status, string Version);

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        var version = typeof(HealthEndpoints).Assembly.GetName().Version?.ToString() ?? "unknown";
        routes.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok", version)));
        return routes;
    }
}
