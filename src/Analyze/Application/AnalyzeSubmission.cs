using System.IO.Compression;

namespace PhysBuild.Analyze.Application;

internal sealed class AnalyzeSubmission(IArtifactSource artifacts, IReportRepository reports)
{
    public async Task<BuildReport?> ExecuteAsync(long submissionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        BuildReport? savedReport = reports.Find(submissionId);
        if (savedReport is not null)
        {
            return savedReport;
        }

        Artifact? artifact = await artifacts.FindAsync(submissionId, cancellationToken);
        if (artifact is null)
        {
            return null;
        }

        BuildReport report = CheckArtifact(submissionId, artifact);
        cancellationToken.ThrowIfCancellationRequested();
        return reports.Save(report);
    }

    private static BuildReport CheckArtifact(long submissionId, Artifact artifact)
    {
        if (artifact.FileName?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) != true)
        {
            return artifact.Content.Length > 0
                ? new BuildReport(submissionId, true, "The file is not empty.")
                : new BuildReport(submissionId, false, "The file is empty.");
        }

        try
        {
            using var stream = new MemoryStream(artifact.Content, writable: false);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            return archive.Entries.Any(entry => entry.Name.Length > 0 && entry.Length > 0)
                ? new BuildReport(submissionId, true, "The ZIP contains a non-empty file.")
                : new BuildReport(submissionId, false, "The ZIP contains no non-empty files.");
        }
        catch (InvalidDataException)
        {
            return new BuildReport(submissionId, false, "The file is not a readable ZIP archive.");
        }
    }
}
