using System.Net;
using PhysBuild.Gateway.Application;

namespace PhysBuild.Gateway.Http.Clients;

internal sealed class StoreSubmissionClient(IHttpClientFactory factory) : ISubmissionStore
{
    public async Task<SavedSubmission?> SaveAsync(SubmissionUpload upload, CancellationToken cancellationToken)
    {
        using var storeClient = factory.CreateClient("Store");
        using var form = new StreamContent(upload.Content);
        if (upload.MediaType is { } mediaType)
        {
            form.Headers.TryAddWithoutValidation("Content-Type", mediaType);
        }

        form.Headers.ContentLength = upload.Length;
        try
        {
            using var response = await storeClient.PostAsync("/submissions", form, cancellationToken);
            int statusCode = (int)response.StatusCode;
            if (statusCode is >= 400 and < 500)
            {
                string body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new SubmissionRejectedException(statusCode, body, response.Content.Headers.ContentType?.ToString());
            }

            if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Created))
            {
                return null;
            }

            StoredSubmission? submission = await response.Content.ReadFromJsonAsync<StoredSubmission>(cancellationToken);
            return submission is { SubmissionId: > 0 }
                ? new SavedSubmission(submission.SubmissionId, response.StatusCode == HttpStatusCode.Created)
                : null;
        }
        catch (Exception error) when (UpstreamHttp.IsFailure(error, cancellationToken))
        {
            return null;
        }
    }

    private sealed record StoredSubmission(long SubmissionId);
}

internal sealed class SubmissionRejectedException(int statusCode, string body, string? contentType)
    : Exception("Store rejected the submission.")
{
    public int StatusCode { get; } = statusCode;
    public string Body { get; } = body;
    public string? ContentType { get; } = contentType;
}
