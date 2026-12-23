using System.Text.Json;

namespace PhysBuild.Gateway.Http;

internal static class UpstreamHttp
{
    public static bool IsFailure(Exception error, CancellationToken cancellationToken) =>
        error is HttpRequestException or JsonException
        || (error is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    public static async Task<IResult> ForwardErrorAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        return Results.Text(body, response.Content.Headers.ContentType?.ToString(),
            statusCode: (int)response.StatusCode);
    }
}
