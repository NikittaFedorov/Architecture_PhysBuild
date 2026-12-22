using PhysBuild.Store.Storage.Databases;
using PhysBuild.Store.Storage.Databases.DuckDb;
using PhysBuild.Store.Storage.Databases.Postgres;
using PhysBuild.Store.Storage.Databases.Sqlite;
using PhysBuild.Store.Storage.SavingRepo;

namespace PhysBuild.Store.Storage;

internal static class SubmissionStorage
{
    public static ISubmissionRepository Open(IConfigurationSection configuration, string contentRoot)
    {
        string? provider = configuration["Provider"]?.Trim().ToLowerInvariant();
        string? database = configuration["DatabasePathOrConnection"];

        ISubmissionDatabase storage = provider switch
        {
            "sqlite" => new SqliteSubmissionDatabase(Path.GetFullPath(database ?? "store.db", contentRoot)),
            "duckdb" => new DuckDbSubmissionDatabase(Path.GetFullPath(database ?? "store.duckdb", contentRoot)),
            "postgres" when !string.IsNullOrWhiteSpace(database) => new PostgresSubmissionDatabase(database),
            "postgres" => throw new InvalidOperationException("Set Store:DatabasePathOrConnection to the PostgreSQL connection string."),
            _ => throw new InvalidOperationException("Store:Provider must be Sqlite, DuckDb, or Postgres.")
        };

        storage.InitializeSchema();
        return new SqlSubmissionRepository(storage);
    }
}
