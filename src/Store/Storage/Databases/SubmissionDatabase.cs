using System.Data.Common;

namespace PhysBuild.Store.Storage.Databases;

internal abstract class SubmissionDatabase : ISubmissionDatabase
{
    protected abstract string SchemaSql { get; }
    protected abstract DbConnection CreateConnection();

    public virtual string FormatSql(string sql) => sql;
    public virtual byte[] ReadBlob(DbDataReader reader, int ordinal) => reader.GetFieldValue<byte[]>(ordinal);
    public virtual long? InsertReturningId(DbCommand command, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return (long?)command.ExecuteScalar();
    }

    public DbConnection OpenConnection()
    {
        DbConnection connection = CreateConnection();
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

    public void InitializeSchema()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = SchemaSql;
        command.ExecuteNonQuery();
    }
}
