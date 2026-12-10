using System.IO;
using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace VineReviewStudio;

public static class LibraryRecovery
{
    const long MaxArchiveBytes = 20L * 1024 * 1024 * 1024;
    static readonly HashSet<string> DataDirectories = new(StringComparer.OrdinalIgnoreCase) { "photo-library", "thumbnails" };
    static readonly HashSet<string> EphemeralDirectories = new(StringComparer.OrdinalIgnoreCase) { "photo-cache" };
    static readonly HashSet<string> DataFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "vine.db", "preferences.json", "amazon-parser.json", "amazon-import-history.jsonl", "orders.json"
    };

    public static void Restore(string root, string archive) => RestoreCore(root, archive, null);

    internal static void RestoreCore(string root, string archive, Action<string>? checkpoint)
    {
        var fullRoot = Path.GetFullPath(root);
        var parent = Path.GetDirectoryName(fullRoot) ?? throw new InvalidOperationException("Library root has no parent directory.");
        var stage = Path.Combine(parent, "VineRestore-" + Guid.NewGuid().ToString("N"));
        var recovery = Path.Combine(parent, "VineRecovery-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fullRoot);
        Directory.CreateDirectory(stage);
        Directory.CreateDirectory(recovery);
        var moved = new List<string>();
        var installed = new List<string>();

        try
        {
            using (var zip = ZipFile.OpenRead(archive))
            {
                long total = 0;
                foreach (var entry in zip.Entries)
                {
                    var name = entry.FullName.Replace('\\', '/');
                    var isDirectory = name.EndsWith("/", StringComparison.Ordinal);
                    var parts = name.Split('/', StringSplitOptions.RemoveEmptyEntries);
                    ValidateEntry(parts, isDirectory);
                    total = checked(total + entry.Length);
                    if (total > MaxArchiveBytes) throw new InvalidDataException("Backup exceeds 20 GB.");
                    var destination = Path.Combine(stage, Path.Combine(parts));
                    if (isDirectory) { Directory.CreateDirectory(destination); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    entry.ExtractToFile(destination);
                }
            }

            var database = Path.Combine(stage, "vine.db");
            if (!File.Exists(database)) throw new InvalidDataException("Backup database missing.");
            VerifyDatabase(database);
            SqliteConnection.ClearAllPools();

            foreach (var path in Directory.GetFileSystemEntries(fullRoot))
            {
                var name = Path.GetFileName(path);
                if (!IsManagedRootEntry(name, Directory.Exists(path))) continue;
                Move(path, Path.Combine(recovery, name));
                moved.Add(name);
            }

            foreach (var path in Directory.GetFileSystemEntries(stage))
            {
                var name = Path.GetFileName(path);
                Move(path, Path.Combine(fullRoot, name));
                installed.Add(name);
                checkpoint?.Invoke("installed:" + name);
            }
        }
        catch
        {
            foreach (var name in installed.AsEnumerable().Reverse())
                Move(Path.Combine(fullRoot, name), Path.Combine(stage, name));
            foreach (var name in moved.AsEnumerable().Reverse())
                Move(Path.Combine(recovery, name), Path.Combine(fullRoot, name));
            throw;
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
            if (Directory.Exists(recovery) && !Directory.EnumerateFileSystemEntries(recovery).Any()) Directory.Delete(recovery);
        }
    }

    static void ValidateEntry(string[] parts, bool isDirectory)
    {
        if (parts.Length == 0 || parts.Any(IsUnsafePart)) throw new InvalidDataException("Unsafe archive path.");
        var first = parts[0];
        if (parts.Length == 1)
        {
            if (DataDirectories.Contains(first) || Guid.TryParse(first, out _))
            {
                if (!isDirectory) throw new InvalidDataException("Backup folder entry is not a directory.");
                return;
            }
            if (isDirectory || !DataFiles.Contains(first)) throw new InvalidDataException("Unexpected backup entry.");
            return;
        }

        if (!DataDirectories.Contains(first) && !Guid.TryParse(first, out _))
            throw new InvalidDataException("Unexpected backup folder.");
    }

    static bool IsUnsafePart(string part)
    {
        if (part is ".." or "." || part.Contains(':') || part.EndsWith('.') || part.EndsWith(' ') ||
            part.Any(character => character < 32 || "<>\"|?*".Contains(character))) return true;
        var baseName = part.Split('.')[0];
        return baseName.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
               baseName.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
               baseName.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
               baseName.Equals("NUL", StringComparison.OrdinalIgnoreCase) ||
               System.Text.RegularExpressions.Regex.IsMatch(baseName, "^(COM|LPT)[1-9]$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    static bool IsManagedRootEntry(string name, bool isDirectory) =>
        DataFiles.Contains(name) || DataDirectories.Contains(name) || EphemeralDirectories.Contains(name) ||
        name is "vine.db-wal" or "vine.db-shm" || name.StartsWith("google-import-", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) ||
        isDirectory && Guid.TryParse(name, out _);

    static void VerifyDatabase(string database)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = database,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        if ((string?)command.ExecuteScalar() != "ok") throw new InvalidDataException("Database integrity check failed.");
        command.CommandText = "SELECT count(*) FROM orders";
        _ = command.ExecuteScalar();
    }

    static void Move(string source, string destination)
    {
        if (Directory.Exists(source)) Directory.Move(source, destination);
        else File.Move(source, destination);
    }
}
