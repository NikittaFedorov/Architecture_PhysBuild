using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using PhysBuild.Store.Storage.Databases;

namespace PhysBuild.Store.Storage.SavingRepo;

internal sealed class SqlSubmissionRepository(ISubmissionDatabase database) : ISubmissionRepository
{
    public SavedSubmission SaveSubmission(SubmissionUpload submission, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string fileHash = Convert.ToHexStringLower(SHA256.HashData(submission.Content));

        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = database.FormatSql("""
            INSERT INTO submissions (student_id, assignment_id, file_hash, file_name, content)
            VALUES (@studentId, @assignmentId, @fileHash, @fileName, @content)
            ON CONFLICT(student_id, assignment_id, file_name, file_hash) DO NOTHING
            RETURNING submission_id;
            """);
        AddParameter(command, "studentId", submission.StudentId);
        AddParameter(command, "assignmentId", submission.AssignmentId);
        AddParameter(command, "fileHash", fileHash);
        AddParameter(command, "fileName", submission.FileName);
        AddParameter(command, "content", submission.Content);

        long? submissionId = database.InsertReturningId(command, cancellationToken);
        if (submissionId.HasValue)
        {
            return new SavedSubmission(submissionId.Value, Created: true);
        }

        command.Parameters.RemoveAt("content");
        command.CommandText = database.FormatSql("""
            SELECT submission_id
            FROM submissions
            WHERE student_id = @studentId AND assignment_id = @assignmentId
              AND file_name = @fileName AND file_hash = @fileHash;
            """);

        long existingId = (long?)command.ExecuteScalar()
            ?? throw new InvalidOperationException("The insert returned no submission ID and no matching submission was found.");
        return new SavedSubmission(existingId, Created: false);
    }

    public IReadOnlyList<SubmissionMetadata> ListByAssignment(string assignmentId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = database.FormatSql("""
            SELECT submission_id, student_id, assignment_id, file_name, CAST(submitted_at AS TEXT)
            FROM submissions
            WHERE assignment_id = @assignmentId
            ORDER BY submission_id;
            """);
        AddParameter(command, "assignmentId", assignmentId);

        var submissions = new List<SubmissionMetadata>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var submittedAt = DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
            submissions.Add(new SubmissionMetadata(
                reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), submittedAt));
        }

        return submissions;
    }

    public StoredArtifact? FindArtifact(long submissionId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = database.FormatSql("""
            SELECT file_name, content
            FROM submissions
            WHERE submission_id = @submissionId;
            """);
        AddParameter(command, "submissionId", submissionId);

        using var reader = command.ExecuteReader();
        return reader.Read() ? new StoredArtifact(reader.GetString(0), database.ReadBlob(reader, 1)) : null;
    }

    public IReadOnlyList<string> ListAssignments()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT assignment_id
            FROM submissions
            ORDER BY assignment_id;
            """;

        var assignmentIds = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            assignmentIds.Add(reader.GetString(0));
        }

        return assignmentIds;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        DbParameter parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
