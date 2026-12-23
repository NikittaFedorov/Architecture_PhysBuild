using System.Net;
using PhysBuild.Gateway.Application;

namespace PhysBuild.Gateway.Http.Clients;

internal sealed class AnalyzeSubmissionClient(IHttpClientFactory factory) : ISubmissionAnalyzer
{
    public async Task<BuildReport?> RunAsync(long submissionId, CancellationToken cancellationToken)
    {
        using var analyzeClient = factory.CreateClient("Analyze");
        try
        {
            using var response = await analyzeClient.PostAsync($"/reports/{submissionId}", null, cancellationToken);
            return response.StatusCode == HttpStatusCode.OK
                ? await response.Content.ReadFromJsonAsync<BuildReport>(cancellationToken)
                : null;
        }
        catch (Exception error) when (UpstreamHttp.IsFailure(error, cancellationToken))
        {
            return null;
        }
    }
}
