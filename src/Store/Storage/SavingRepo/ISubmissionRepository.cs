namespace PhysBuild.Store.Storage.SavingRepo;

internal interface ISubmissionRepository
{
    SavedSubmission SaveSubmission(SubmissionUpload submission, CancellationToken cancellationToken);

    IReadOnlyList<SubmissionMetadata> ListByAssignment(string assignmentId);

    StoredArtifact? FindArtifact(long submissionId);

    IReadOnlyList<string> ListAssignments();
}

internal sealed record SubmissionUpload(string StudentId, string AssignmentId, string FileName, byte[] Content);

internal sealed record SavedSubmission(long SubmissionId, bool Created);

internal sealed record SubmissionMetadata(
    long SubmissionId, string StudentId, string AssignmentId, string FileName, DateTimeOffset SubmittedAt);

internal sealed record StoredArtifact(string FileName, byte[] Content);
