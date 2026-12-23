using System.Net;
using System.Text.Json;

namespace PhysBuild.Gateway.Http;

internal static class SubmissionEndpoints
{
    public static async Task<IResult> UploadAsync(
        HttpRequest request, IHttpClientFactory factory, CancellationToken cancellationToken)
    {
        int statusCode;
        long submissionId;

        using var storeClient = factory.CreateClient("Store");
        using var form = new StreamContent(request.Body);

        if (request.ContentType is { } contentType)
        {
            form.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        form.Headers.ContentLength = request.ContentLength;
        try
        {
            using var response = await storeClient.PostAsync("/submissions", form, cancellationToken);
            statusCode = (int)response.StatusCode;

            if (statusCode is >= 400 and < 500)
            {
                return await UpstreamHttp.ForwardErrorAsync(response, cancellationToken);
            }

            if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Created))
            {
                return StoreUnavailable();
            }

            StoredSubmission? submission = await response.Content.ReadFromJsonAsync<StoredSubmission>(cancellationToken);
            if (submission is null || submission.SubmissionId <= 0)
            {
                return StoreUnavailable();
            }

            submissionId = submission.SubmissionId;
        }
        catch (Exception error) when (UpstreamHttp.IsFailure(error, cancellationToken))
        {
            return StoreUnavailable();
        }

        using var analyzeClient = factory.CreateClient("Analyze");
        try
        {
            using var response = await analyzeClient.PostAsync($"/reports/{submissionId}", null, cancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var report = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                if (report.ValueKind == JsonValueKind.Object)
                {
                    return Results.Json(new { submissionId, report }, statusCode: statusCode);
                }
            }
        }
        catch (Exception error) when (UpstreamHttp.IsFailure(error, cancellationToken))
        {
            // Store already confirmed the submission, so the response below includes its ID.
        }

        return Results.Json(
            new { submissionId, saved = true, error = "Report is unavailable. The submission was saved." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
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

    private static IResult StoreUnavailable() =>
        Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
            detail: "Store did not confirm the submission. The same upload can be retried.");

    private sealed record StoredSubmission(long SubmissionId);
}
