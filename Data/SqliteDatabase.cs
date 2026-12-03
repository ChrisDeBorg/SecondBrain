using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.Sqlite;

namespace SecondBrain.Data;

public sealed class SqliteDatabase
{
    private readonly string _connectionString;

    public SqliteDatabase(string dbFilePath)
    {
        var dir = Path.GetDirectoryName(dbFilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = dbFilePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        };
        _connectionString = builder.ToString();
    }

    public async Task<SqliteConnection> OpenConnectionAsync()
    {
        var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();
        // Foreign Keys müssen in SQLite pro Verbindung aktiviert werden
        await conn.ExecuteAsync("PRAGMA foreign_keys = ON;");
        return conn;
    }

    public async Task InitializeSchemaAsync(string schemaSql)
    {
        await using var conn = await OpenConnectionAsync();
        await conn.ExecuteAsync(schemaSql);
    }

    public async Task InitializeSchemaAsync()
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        string? resourceName = Array.Find(
            assembly.GetManifestResourceNames(),
            name => name.EndsWith("schema.sql", StringComparison.OrdinalIgnoreCase)
        ) ?? throw new FileNotFoundException("Eingebettete Ressource 'schema.sql' nicht gefunden.");

        await using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        string schemaSql = await reader.ReadToEndAsync();

        await using var conn = await OpenConnectionAsync();
        await conn.ExecuteAsync(schemaSql);
    }
}