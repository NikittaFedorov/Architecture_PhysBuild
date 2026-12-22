using Microsoft.AspNetCore.Http.Features;
using PhysBuild.Store.Http;
using PhysBuild.Store.Storage;
using PhysBuild.Store.Storage.SavingRepo;

var builder = WebApplication.CreateBuilder(args);
var storeConfig = builder.Configuration.GetSection("Store");

const int bytesPerKiB = 1024;
long maxRequestBodySizeKiB = storeConfig.GetValue<long>("MaxRequestBodySizeKiB");
long maxFileSizeKiB = storeConfig.GetValue<long>("MaxFileSizeKiB");

if (maxRequestBodySizeKiB <= 0 || maxRequestBodySizeKiB > long.MaxValue / bytesPerKiB ||
    maxFileSizeKiB <= 0 || maxFileSizeKiB > Array.MaxLength / bytesPerKiB)
{
    throw new InvalidOperationException("Store:MaxRequestBodySizeKiB or Store:MaxFileSizeKiB is outside the supported range.");
}

long maxRequestBodySize = maxRequestBodySizeKiB * bytesPerKiB;
long maxFileSize = maxFileSizeKiB * bytesPerKiB;

builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxRequestBodySize);
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = maxRequestBodySize);

ISubmissionRepository repository = SubmissionStorage.Open(storeConfig, builder.Environment.ContentRootPath);

builder.Services.AddSingleton<ISubmissionRepository>(repository);

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { service = "Store", status = "ok" }));
app.MapPost("/submissions", (HttpRequest request, ISubmissionRepository submissions, CancellationToken cancellationToken) =>
    SubmissionEndpoints.UploadAsync(request, submissions, maxFileSize, maxRequestBodySize, cancellationToken));
app.MapGet("/submissions", SubmissionEndpoints.List);
app.MapGet("/submissions/{submissionId:long}/artifact", SubmissionEndpoints.Download);
app.MapGet("/assignments", SubmissionEndpoints.ListAssignments);

app.Run();
