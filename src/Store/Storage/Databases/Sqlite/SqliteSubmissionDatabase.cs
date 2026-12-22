using System.Data.Common;
using Microsoft.Data.Sqlite;

namespace PhysBuild.Store.Storage.Databases.Sqlite;

internal sealed class SqliteSubmissionDatabase(string databasePath) : SubmissionDatabase
{
    private readonly string _connectionString =
        new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString();

    protected override DbConnection CreateConnection() => new SqliteConnection(_connectionString);

    public override long? InsertReturningId(DbCommand command, CancellationToken cancellationToken)
    {
        var sqliteCommand = (SqliteCommand)command;
        using var transaction = sqliteCommand.Connection!.BeginTransaction();
        sqliteCommand.Transaction = transaction;
        try
        {
            long? submissionId = base.InsertReturningId(command, cancellationToken);
            transaction.Commit();
            return submissionId;
        }
        finally
        {
            sqliteCommand.Transaction = null;
        }
    }

    protected override string SchemaSql => """
        CREATE TABLE IF NOT EXISTS submissions (
            submission_id INTEGER PRIMARY KEY,
            student_id TEXT NOT NULL,
            assignment_id TEXT NOT NULL,
            file_hash TEXT NOT NULL,
            file_name TEXT NOT NULL,
            content BLOB NOT NULL,
            submitted_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
            UNIQUE (student_id, assignment_id, file_name, file_hash)
        );
        """;
}
