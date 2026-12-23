namespace PhysBuild.Gateway.Application;

internal interface ISubmissionAnalyzer
{
    Task<BuildReport?> RunAsync(long submissionId, CancellationToken cancellationToken);
}

internal sealed record BuildReport(long SubmissionId, bool Success, string Details, string Status);
