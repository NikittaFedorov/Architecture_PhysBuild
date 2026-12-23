using System.Data.Common;
using DuckDB.NET.Data;
using Microsoft.Data.Sqlite;
using Npgsql;
using PhysBuild.Analyze.Application;
using PhysBuild.Analyze.Storage.Databases;
using PhysBuild.Analyze.Storage.Reports;

namespace PhysBuild.Analyze.Storage;

internal static class ReportStorage
{
    public static IReportRepository Open(IConfigurationSection configuration, string contentRoot)
    {
        string? provider = configuration["Provider"]?.Trim().ToLowerInvariant();
        string? database = configuration["DatabasePathOrConnection"];

        ReportDatabase storage = provider switch
        {
            "sqlite" => CreateSqlite(Path.GetFullPath(database ?? "reports.db", contentRoot)),
            "duckdb" => CreateDuckDb(Path.GetFullPath(database ?? "reports.duckdb", contentRoot)),
            "postgres" when !string.IsNullOrWhiteSpace(database) =>
                new ReportDatabase(() => new NpgsqlConnection(database)),
            "postgres" => throw new InvalidOperationException(
                "Set Analyze:DatabasePathOrConnection to the PostgreSQL connection string."),
            _ => throw new InvalidOperationException("Analyze:Provider must be Sqlite, DuckDb, or Postgres.")
        };

        storage.InitializeSchema();
        return new SqlReportRepository(storage);
    }

    private static ReportDatabase CreateSqlite(string path)
    {
        string connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
        return new ReportDatabase(() => new SqliteConnection(connectionString));
    }

    private static ReportDatabase CreateDuckDb(string path)
    {
        string connectionString = new DbConnectionStringBuilder { ["Data Source"] = path }.ToString();
        return new ReportDatabase(() => new DuckDBConnection(connectionString));
    }
}
