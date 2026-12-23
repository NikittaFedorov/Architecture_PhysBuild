using System.Net;
using PhysBuild.Analyze.Application;

namespace PhysBuild.Analyze.Store;

internal sealed class StoreArtifactSource(IHttpClientFactory factory) : IArtifactSource
{
    public async Task<Artifact?> FindAsync(long submissionId, CancellationToken cancellationToken)
    {
        using var storeClient = factory.CreateClient("Store");
        try
        {
            using var response = await storeClient.GetAsync($"/submissions/{submissionId}/artifact", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw new ArtifactSourceUnavailableException();
            }

            var disposition = response.Content.Headers.ContentDisposition;
            string? fileName = disposition?.FileNameStar ?? disposition?.FileName?.Trim('"');
            byte[] content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return new Artifact(fileName, content);
        }
        catch (HttpRequestException error)
        {
            throw new ArtifactSourceUnavailableException(error);
        }
        catch (OperationCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ArtifactSourceUnavailableException(error);
        }
    }
}
