using System.Data.Common;
using DuckDB.NET.Data;

namespace PhysBuild.Analyze.Storage.Databases;

internal sealed class ReportDatabase(Func<DbConnection> createConnection)
{
    public void InitializeSchema()
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, """
            CREATE TABLE IF NOT EXISTS build_reports (
                submission_id BIGINT PRIMARY KEY,
                success BOOLEAN NOT NULL,
                details TEXT NOT NULL
            );
            """);
        command.ExecuteNonQuery();
    }

    public DbConnection OpenConnection()
    {
        DbConnection connection = createConnection();
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public DbCommand CreateCommand(DbConnection connection, string sql)
    {
        DbCommand command = connection.CreateCommand();
        command.CommandText = connection is DuckDBConnection ? sql.Replace('@', '$') : sql;
        return command;
    }

    public bool InsertReport(DbCommand command)
    {
        try
        {
            return command.ExecuteNonQuery() > 0;
        }
        catch (DuckDBException error) when (error.Message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase))
        {
            // DuckDB can report a duplicate during a concurrent commit despite ON CONFLICT.
            return false;
        }
    }
}
