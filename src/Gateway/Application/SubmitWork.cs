namespace PhysBuild.Gateway.Application;

internal sealed class SubmitWork(ISubmissionStore store, ISubmissionAnalyzer analyzer)
{
    public async Task<SubmissionResult?> ExecuteAsync(SubmissionUpload upload, CancellationToken cancellationToken)
    {
        SavedSubmission? saved = await store.SaveAsync(upload, cancellationToken);
        if (saved is null)
        {
            return null;
        }

        BuildReport? report = await analyzer.RunAsync(saved.SubmissionId, cancellationToken);
        return new SubmissionResult(saved.SubmissionId, saved.Created, report);
    }
}

internal sealed record SubmissionResult(long SubmissionId, bool Created, BuildReport? Report);
