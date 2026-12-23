namespace PhysBuild.Analyze.Application;

internal interface IArtifactSource
{
    Task<Artifact?> FindAsync(long submissionId, CancellationToken cancellationToken);
}

internal sealed record Artifact(string? FileName, byte[] Content);

internal sealed class ArtifactSourceUnavailableException(Exception? cause = null)
    : Exception("The submission artifact source is unavailable.", cause)
{
}
