using System.Data.Common;
using PhysBuild.Analyze.Application;
using PhysBuild.Analyze.Storage.Databases;

namespace PhysBuild.Analyze.Storage.Reports;

internal sealed class SqlReportRepository(ReportDatabase database) : IReportRepository
{
    public BuildReport? Find(long submissionId)
    {
        using var connection = database.OpenConnection();
        return Find(connection, submissionId);
    }

    public BuildReport Save(BuildReport report)
    {
        using var connection = database.OpenConnection();
        using var command = database.CreateCommand(connection, """
            INSERT INTO build_reports (submission_id, success, details)
            VALUES (@submissionId, @success, @details)
            ON CONFLICT(submission_id) DO NOTHING;
            """);
        AddParameter(command, "submissionId", report.SubmissionId);
        AddParameter(command, "success", report.Success);
        AddParameter(command, "details", report.Details);
        if (database.InsertReport(command))
        {
            return report;
        }

        return Find(connection, report.SubmissionId)
            ?? throw new InvalidOperationException("The build report was not found after saving.");
    }

    private BuildReport? Find(DbConnection connection, long submissionId)
    {
        using var command = database.CreateCommand(connection, """
            SELECT success, details
            FROM build_reports
            WHERE submission_id = @submissionId;
            """);
        AddParameter(command, "submissionId", submissionId);

        using var reader = command.ExecuteReader();
        return reader.Read() ? new BuildReport(submissionId, reader.GetBoolean(0), reader.GetString(1)) : null;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        DbParameter parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
