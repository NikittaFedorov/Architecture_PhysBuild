namespace PhysBuild.Analyze.Storage.Reports;

internal interface IReportRepository
{
    BuildReport? Find(long submissionId);
    BuildReport Save(BuildReport report);
}

internal sealed record BuildReport(long SubmissionId, bool Success, string Details)
{
    public string Status => Success ? "passed" : "failed";
}
