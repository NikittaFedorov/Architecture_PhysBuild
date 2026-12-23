using PhysBuild.Analyze.Application;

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
        long submissionId, AnalyzeSubmission useCase, CancellationToken cancellationToken)
    {
        try
        {
            BuildReport? report = await useCase.ExecuteAsync(submissionId, cancellationToken);
            return report is null
                ? Results.NotFound(new { error = "Submission not found in Store." })
                : Results.Ok(report);
        }
        catch (ArtifactSourceUnavailableException)
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                detail: "Analyze could not download the submission from Store.");
        }
    }
}
