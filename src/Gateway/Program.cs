using PhysBuild.Gateway.Application;
using PhysBuild.Gateway.Http;
using PhysBuild.Gateway.Http.Clients;

var builder = WebApplication.CreateBuilder(args);
string[] dependencies = ["Store", "Analyze"];

foreach (string service in dependencies)
{
    var config = builder.Configuration.GetSection($"Services:{service}");
    var baseAddress = new Uri(config["BaseUrl"]
        ?? throw new InvalidOperationException($"Missing configuration: {config.Path}:BaseUrl"));

    int timeoutSeconds = config.GetValue<int>("TimeoutSeconds");
    if (timeoutSeconds <= 0 || timeoutSeconds > int.MaxValue / 1000)
    {
        throw new InvalidOperationException($"{config.Path}:TimeoutSeconds is outside the supported range.");
    }

    builder.Services.AddHttpClient(service, client =>
    {
        client.BaseAddress = baseAddress;
        client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
    });
}

builder.Services.AddSingleton<ISubmissionStore, StoreSubmissionClient>();
builder.Services.AddSingleton<ISubmissionAnalyzer, AnalyzeSubmissionClient>();
builder.Services.AddSingleton<SubmitWork>();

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

app.MapPost("/submissions", SubmissionEndpoints.UploadAsync);
app.MapPost("/reports/{submissionId:long}", ReportEndpoints.RunAsync);
app.MapGet("/reports/{submissionId:long}", ReportEndpoints.GetAsync);
app.MapGet("/assignments", SubmissionEndpoints.ListAssignmentsAsync);
app.MapGet("/assignments/{assignmentId}/reports", ReportEndpoints.ListByAssignmentAsync);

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
