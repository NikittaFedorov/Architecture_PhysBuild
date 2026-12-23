namespace PhysBuild.Gateway.Application;

internal interface ISubmissionStore
{
    Task<SavedSubmission?> SaveAsync(SubmissionUpload upload, CancellationToken cancellationToken);
}

internal sealed record SubmissionUpload(Stream Content, string? MediaType, long? Length);
internal sealed record SavedSubmission(long SubmissionId, bool Created);
