using System.IO;
using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace VineReviewStudio;

public static class LibraryBackup
{
    static readonly string[] RootFiles =
    {
        "preferences.json", "amazon-parser.json", "amazon-import-history.jsonl", "orders.json"
    };

    public static void Create(string root, string destination, OrderStore store, IProgress<string>? progress = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        var temporary = Path.Combine(Path.GetTempPath(), "VineBackup-" + Guid.NewGuid().ToString("N"));
        var partial = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
        Directory.CreateDirectory(temporary);
        try
        {
            progress?.Report("Taking a consistent SQLite snapshot…");
            store.Backup(Path.Combine(temporary, "vine.db"));

            foreach (var name in RootFiles)
            {
                var source = Path.Combine(root, name);
                if (File.Exists(source)) File.Copy(source, Path.Combine(temporary, name));
            }

            progress?.Report("Copying product photos and reference images…");
            foreach (var source in Directory.GetDirectories(root))
            {
                var name = Path.GetFileName(source);
                if (!Guid.TryParse(name, out _) && name is not ("photo-library" or "thumbnails")) continue;
                CopyDirectory(source, Path.Combine(temporary, name));
            }

            progress?.Report("Creating and checking the ZIP archive…");
            ZipFile.CreateFromDirectory(temporary, partial, CompressionLevel.Fastest, includeBaseDirectory: false);
            using (var archive = ZipFile.OpenRead(partial))
            {
                var database = archive.GetEntry("vine.db") ?? throw new InvalidDataException("Backup database is missing.");
                var verification = Path.Combine(temporary, "verify-vine.db");
                database.ExtractToFile(verification, overwrite: true);
                VerifyDatabase(verification);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
            File.Move(partial, destination, overwrite: true);
        }
        finally
        {
            if (Directory.Exists(temporary)) Directory.Delete(temporary, recursive: true);
            if (File.Exists(partial)) File.Delete(partial);
        }
    }

    static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        foreach (var directory in Directory.GetDirectories(source)) CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
    }

    static void VerifyDatabase(string path)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        if ((string?)command.ExecuteScalar() != "ok") throw new InvalidDataException("Backup database integrity check failed.");
        command.CommandText = "SELECT count(*) FROM orders";
        _ = command.ExecuteScalar();
    }
}
