using System.Data.Common;
using DuckDB.NET.Data;

namespace PhysBuild.Store.Storage.Databases.DuckDb;

internal sealed class DuckDbSubmissionDatabase(string databasePath) : SubmissionDatabase
{
    private readonly string _connectionString =
        new DbConnectionStringBuilder { ["Data Source"] = databasePath }.ToString();

    protected override DbConnection CreateConnection() => new DuckDBConnection(_connectionString);

    // Repository SQL uses @name; DuckDB uses $name for named parameters.
    public override string FormatSql(string sql) => sql.Replace('@', '$');

    public override long? InsertReturningId(DbCommand command, CancellationToken cancellationToken)
    {
        try
        {
            return base.InsertReturningId(command, cancellationToken);
        }
        catch (DuckDBException error) when (error.Message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
    }

    public override byte[] ReadBlob(DbDataReader reader, int ordinal)
    {
        using var stream = (Stream)reader.GetValue(ordinal);
        var content = new byte[checked((int)stream.Length)];
        stream.ReadExactly(content);
        return content;
    }

    protected override string SchemaSql => """
        CREATE SEQUENCE IF NOT EXISTS submission_ids;
        CREATE TABLE IF NOT EXISTS submissions (
            submission_id BIGINT DEFAULT nextval('submission_ids') PRIMARY KEY,
            student_id TEXT NOT NULL,
            assignment_id TEXT NOT NULL,
            file_hash TEXT NOT NULL,
            file_name TEXT NOT NULL,
            content BLOB NOT NULL,
            submitted_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
            UNIQUE (student_id, assignment_id, file_name, file_hash)
        );
        """;
}
