using System.Net;
using System.Text.Json;

namespace PhysBuild.Gateway.Http;

internal static class ReportEndpoints
{
    public static async Task<IResult> GetAsync(
        long submissionId, IHttpClientFactory factory, CancellationToken cancellationToken)
    {
        using var analyzeClient = factory.CreateClient("Analyze");
        try
        {
            BuildReport? report = await FindReportAsync(analyzeClient, submissionId, cancellationToken);
            return report is null
                ? Results.NotFound(new { error = "Build report not found." })
                : Results.Ok(report);
        }
        catch (Exception error) when (UpstreamHttp.IsFailure(error, cancellationToken))
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                detail: "Could not read the report from Analyze.");
        }
    }

    public static async Task<IResult> RunAsync(
        long submissionId, IHttpClientFactory factory, CancellationToken cancellationToken)
    {
        using var analyzeClient = factory.CreateClient("Analyze");
        try
        {
            using var response = await analyzeClient.PostAsync($"/reports/{submissionId}", null, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Results.NotFound(new { error = "Submission not found." });
            }

            response.EnsureSuccessStatusCode();
            BuildReport report = await response.Content.ReadFromJsonAsync<BuildReport>(cancellationToken)
                ?? throw new JsonException("Analyze returned no report.");
            return Results.Ok(report);
        }
        catch (Exception error) when (UpstreamHttp.IsFailure(error, cancellationToken))
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                detail: "Could not get the report from Analyze.");
        }
    }

    public static async Task<IResult> ListByAssignmentAsync(
        string assignmentId, IHttpClientFactory factory, CancellationToken cancellationToken)
    {
        using var storeClient = factory.CreateClient("Store");
        using var analyzeClient = factory.CreateClient("Analyze");
        try
        {
            string escapedAssignmentId = Uri.EscapeDataString(assignmentId);
            using var response = await storeClient.GetAsync(
                $"/submissions?assignmentId={escapedAssignmentId}", cancellationToken);
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                return await UpstreamHttp.ForwardErrorAsync(response, cancellationToken);
            }

            response.EnsureSuccessStatusCode();
            var submissions = await response.Content.ReadFromJsonAsync<Submission[]>(cancellationToken)
                ?? throw new JsonException("Store returned no submission list.");

            var summary = new List<AssignmentReport>(submissions.Length);
            foreach (Submission submission in submissions)
            {
                BuildReport? report = await FindReportAsync(analyzeClient, submission.SubmissionId, cancellationToken);
                summary.Add(new AssignmentReport(submission.SubmissionId, submission.StudentId,
                    report is null ? "pending" : report.Status, report?.Success, report?.Details));
            }

            return Results.Ok(summary);
        }
        catch (Exception error) when (UpstreamHttp.IsFailure(error, cancellationToken))
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                detail: "Could not load the assignment reports from Store and Analyze.");
        }
    }

    private static async Task<BuildReport?> FindReportAsync(
        HttpClient analyzeClient, long submissionId, CancellationToken cancellationToken)
    {
        using var response = await analyzeClient.GetAsync($"/reports/{submissionId}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<BuildReport>(cancellationToken)
            ?? throw new JsonException("Analyze returned no report.");
    }

    private sealed record Submission(long SubmissionId, string StudentId);
    private sealed record BuildReport(long SubmissionId, bool Success, string Details, string Status);
    private sealed record AssignmentReport(long SubmissionId, string StudentId, string Status, bool? Success, string? Details);
}
