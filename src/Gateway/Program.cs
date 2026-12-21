var builder = WebApplication.CreateBuilder(args);
string[] dependencies = ["Store", "Analyze"];

// take it from appsetting.json
foreach (string service in dependencies)
{
    string configurationKey = $"Services:{service}:BaseUrl";
    var baseAddress = new Uri(builder.Configuration[configurationKey]
        ?? throw new InvalidOperationException($"Missing configuration: {configurationKey}"));

    // here IHttpClientFactory is registered
    builder.Services.AddHttpClient(service, client =>
    {
        client.BaseAddress = baseAddress;
        client.Timeout = TimeSpan.FromSeconds(2);
    });
}

var app = builder.Build();

// cancellationToken is taken from HttpContext.RequestAborted, incoming connection
app.MapGet("/health", async (IHttpClientFactory factory, CancellationToken cancellationToken) =>
{
    var checks = await Task.WhenAll(dependencies.Select(
        service => CheckHealthAsync(factory, service, cancellationToken)));

    bool healthy = checks.All(check => check.Status == "ok");

    return Results.Json(
        new { service = "Gateway", status = healthy ? "ok" : "unhealthy", dependencies = checks },
        statusCode: healthy ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
});

app.Run();

static async Task<DependencyHealth> CheckHealthAsync(
    IHttpClientFactory factory, string service, CancellationToken cancellationToken)
{
    using var client = factory.CreateClient(service);
    try
    {
        using var response = await client.GetAsync(
            "/health", HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        return new DependencyHealth(service, response.IsSuccessStatusCode ? "ok" : "unhealthy",
            (int)response.StatusCode);
    }

    catch (HttpRequestException)
    {
        return new DependencyHealth(service, "unreachable");
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
        return new DependencyHealth(service, "timeout");
    }
}

sealed record DependencyHealth(string Service, string Status, int? HttpStatus = null);
