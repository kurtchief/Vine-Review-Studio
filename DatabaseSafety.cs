using System.IO;
using Microsoft.Data.Sqlite;

namespace VineReviewStudio;

internal static class DatabaseSafety
{
    internal static bool TableExists(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type='table' AND name=$table)";
        command.Parameters.AddWithValue("$table", table);
        return Convert.ToInt64(command.ExecuteScalar()) != 0;
    }

    internal static HashSet<string> Columns(SqliteConnection connection, string table)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA table_info(" + table + ")";
        using var reader = command.ExecuteReader();
        while (reader.Read()) columns.Add(reader.GetString(1));
        return columns;
    }

    internal static string Snapshot(SqliteConnection source, string root)
    {
        var path = Path.Combine(root, $"vine.db.pre-migration-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.backup");
        try
        {
            using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
            target.Open();
            source.BackupDatabase(target);
            using var verify = target.CreateCommand();
            verify.CommandText = "PRAGMA integrity_check";
            if ((string?)verify.ExecuteScalar() != "ok") throw new InvalidDataException("Pre-migration database backup failed integrity check.");
            return path;
        }
        catch
        {
            if (File.Exists(path)) File.Delete(path);
            throw;
        }
    }
}
