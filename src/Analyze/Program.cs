using PhysBuild.Analyze.Application;
using PhysBuild.Analyze.Http;
using PhysBuild.Analyze.Storage;
using PhysBuild.Analyze.Store;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration.GetSection("Analyze");

var storeAddress = new Uri(config["StoreBaseUrl"]
    ?? throw new InvalidOperationException("Set Analyze:StoreBaseUrl."));
int storeTimeoutSeconds = config.GetValue<int>("StoreTimeoutSeconds");
if (storeTimeoutSeconds <= 0 || storeTimeoutSeconds > int.MaxValue / 1000)
{
    throw new InvalidOperationException("Analyze:StoreTimeoutSeconds is outside the supported range.");
}

builder.Services.AddHttpClient("Store", client =>
{
    client.BaseAddress = storeAddress;
    client.Timeout = TimeSpan.FromSeconds(storeTimeoutSeconds);
});

IReportRepository reports = ReportStorage.Open(config, builder.Environment.ContentRootPath);
builder.Services.AddSingleton(reports);
builder.Services.AddSingleton<IArtifactSource, StoreArtifactSource>();
builder.Services.AddSingleton<AnalyzeSubmission>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { service = "Analyze", status = "ok" }));
app.MapPost("/reports/{submissionId:long}", ReportEndpoints.AnalyzeAsync);
app.MapGet("/reports/{submissionId:long}", ReportEndpoints.Get);

app.Run();
