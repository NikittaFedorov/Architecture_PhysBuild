using System.Text.Json;
using PhysBuild.Gateway.Application;
using PhysBuild.Gateway.Http.Clients;

namespace PhysBuild.Gateway.Http;

internal static class SubmissionEndpoints
{
    public static async Task<IResult> UploadAsync(
        HttpRequest request, SubmitWork useCase, CancellationToken cancellationToken)
    {
        SubmissionResult? result;
        try
        {
            var upload = new SubmissionUpload(request.Body, request.ContentType, request.ContentLength);
            result = await useCase.ExecuteAsync(upload, cancellationToken);
        }
        catch (SubmissionRejectedException error)
        {
            return Results.Text(error.Body, error.ContentType, statusCode: error.StatusCode);
        }

        if (result is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                detail: "Store did not confirm the submission. The same upload can be retried.");
        }

        long submissionId = result.SubmissionId;
        if (result.Report is null)
        {
            return Results.Json(
                new { submissionId, saved = true, error = "Report is unavailable. The submission was saved." },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        int statusCode = result.Created ? StatusCodes.Status201Created : StatusCodes.Status200OK;
        return Results.Json(new { submissionId, report = result.Report }, statusCode: statusCode);
    }

    public static async Task<IResult> ListAssignmentsAsync(
        IHttpClientFactory factory, CancellationToken cancellationToken)
    {
        using var storeClient = factory.CreateClient("Store");
        try
        {
            string[] assignments = await storeClient.GetFromJsonAsync<string[]>("/assignments", cancellationToken)
                ?? throw new JsonException("Store returned no assignment list.");
            return Results.Ok(assignments);
        }
        catch (Exception error) when (UpstreamHttp.IsFailure(error, cancellationToken))
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                detail: "Could not read the assignments from Store.");
        }
    }
}
