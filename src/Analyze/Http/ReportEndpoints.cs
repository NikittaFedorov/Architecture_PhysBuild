using System.IO.Compression;
using System.Net;
using PhysBuild.Analyze.Storage.Reports;

namespace PhysBuild.Analyze.Http;

internal static class ReportEndpoints
{
    public static IResult Get(long submissionId, IReportRepository reports)
    {
        BuildReport? report = reports.Find(submissionId);
        return report is null
            ? Results.NotFound(new { error = "Build report not found." })
            : Results.Ok(report);
    }

    public static async Task<IResult> AnalyzeAsync(
        long submissionId, IReportRepository reports, IHttpClientFactory factory, CancellationToken cancellationToken)
    {
        BuildReport? report = reports.Find(submissionId);
        if (report is not null)
        {
            return Results.Ok(report);
        }

        using var store = factory.CreateClient("Store");
        try
        {
            using var response = await store.GetAsync($"/submissions/{submissionId}/artifact", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Results.NotFound(new { error = "Submission not found in Store." });
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                return StoreUnavailable();
            }

            var disposition = response.Content.Headers.ContentDisposition;
            string? fileName = disposition?.FileNameStar ?? disposition?.FileName?.Trim('"');
            byte[] content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            report = CheckArtifact(submissionId, fileName, content);
        }
        catch (HttpRequestException)
        {
            return StoreUnavailable();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return StoreUnavailable();
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Results.Ok(reports.Save(report));
    }

    private static BuildReport CheckArtifact(long submissionId, string? fileName, byte[] content)
    {
        if (fileName?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) != true)
        {
            return content.Length > 0
                ? new BuildReport(submissionId, true, "The file is not empty.")
                : new BuildReport(submissionId, false, "The file is empty.");
        }

        try
        {
            using var stream = new MemoryStream(content, writable: false);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            return archive.Entries.Any(entry => entry.Name.Length > 0 && entry.Length > 0)
                ? new BuildReport(submissionId, true, "The ZIP contains a non-empty file.")
                : new BuildReport(submissionId, false, "The ZIP contains no non-empty files.");
        }
        catch (InvalidDataException)
        {
            return new BuildReport(submissionId, false, "The file is not a readable ZIP archive.");
        }
    }

    private static IResult StoreUnavailable() =>
        Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
            detail: "Analyze could not download the submission from Store.");
}
