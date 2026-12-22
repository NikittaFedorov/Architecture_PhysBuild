using System.Data.Common;

namespace PhysBuild.Store.Storage.Databases;

internal interface ISubmissionDatabase
{
    DbConnection OpenConnection();
    void InitializeSchema();
    string FormatSql(string sql);
    byte[] ReadBlob(DbDataReader reader, int ordinal);
    long? InsertReturningId(DbCommand command, CancellationToken cancellationToken);
}
