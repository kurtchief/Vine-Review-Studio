using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace VineReviewStudio;

public sealed class PhotoLibrary
{
    readonly string root;
    readonly string folder;

    public PhotoLibrary(string root)
    {
        this.root = root;
        folder = Path.Combine(root, "photo-library");
        Directory.CreateDirectory(folder);
        Initialize();
    }

    SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(root, "vine.db"),
            DefaultTimeout = 10,
            ForeignKeys = true
        }.ToString());
        connection.Open();
        return connection;
    }

    void Initialize()
    {
        var databaseExisted = File.Exists(Path.Combine(root, "vine.db"));
        using var connection = Open();
        var requiredTables = new[] { "library_photos", "library_photo_assignments", "library_photo_bytes", "library_photo_edits", "library_google_media", "library_photo_migrations", "smart_match_cache" };
        var migrationNeeded = requiredTables.Any(table => !DatabaseSafety.TableExists(connection, table)) ||
            !new[] { "hash", "name", "source", "imported", "original", "preview" }.All(DatabaseSafety.Columns(connection, "library_photos").Contains) ||
            !new[] { "hash", "original", "enhanced" }.All(DatabaseSafety.Columns(connection, "library_photo_bytes").Contains);
        if (databaseExisted && migrationNeeded) DatabaseSafety.Snapshot(connection, root);
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS library_photos(
                hash TEXT PRIMARY KEY,name TEXT NOT NULL,source TEXT NOT NULL,imported TEXT NOT NULL,
                original TEXT NOT NULL,preview TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS library_photo_assignments(
                hash TEXT NOT NULL,order_id TEXT NOT NULL,PRIMARY KEY(hash,order_id),
                FOREIGN KEY(hash) REFERENCES library_photos(hash) ON DELETE CASCADE);
            CREATE TABLE IF NOT EXISTS library_photo_bytes(
                hash TEXT PRIMARY KEY REFERENCES library_photos(hash) ON DELETE CASCADE,
                original BLOB NOT NULL,enhanced BLOB NOT NULL);
            CREATE TABLE IF NOT EXISTS library_photo_edits(
                id TEXT PRIMARY KEY,hash TEXT NOT NULL REFERENCES library_photos(hash) ON DELETE CASCADE,
                order_id TEXT NOT NULL,jpeg BLOB NOT NULL);
            CREATE TABLE IF NOT EXISTS library_google_media(
                client TEXT NOT NULL,media_id TEXT NOT NULL,
                hash TEXT NOT NULL REFERENCES library_photos(hash) ON DELETE CASCADE,
                PRIMARY KEY(client,media_id));
            CREATE TABLE IF NOT EXISTS library_photo_migrations(name TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS smart_match_cache(key TEXT PRIMARY KEY,value BLOB NOT NULL);
            """;
        command.ExecuteNonQuery();

        // Legacy metadata and photo files remain in place. Import into SQLite idempotently,
        // without renaming or deleting user files if a row cannot be read.
        foreach (var path in Directory.GetFiles(folder, "*.json"))
        {
            Photo? photo;
            try { photo = JsonSerializer.Deserialize<Photo>(File.ReadAllText(path)); }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { continue; }
            if (photo is null || !IsSafeLeaf(photo.Original) || !IsSafeLeaf(photo.Preview) ||
                !IsSha256(photo.Hash)) continue;

            var original = Path.Combine(folder, photo.Original);
            var preview = Path.Combine(folder, photo.Preview);
            if (!File.Exists(original) || !File.Exists(preview)) continue;
            Insert(connection, transaction, photo);
            if (!HasBytes(connection, transaction, photo.Hash))
                StoreBytes(connection, transaction, photo.Hash, File.ReadAllBytes(original), File.ReadAllBytes(preview));
        }
        transaction.Commit();
    }

    static bool IsSafeLeaf(string value) => !string.IsNullOrWhiteSpace(value) &&
        string.Equals(Path.GetFileName(value), value, StringComparison.Ordinal) && value is not ("." or "..");
    static bool IsSha256(string value) => value.Length == 64 && value.All(Uri.IsHexDigit);

    public sealed record Photo(string Hash, string Name, string Source, DateTimeOffset Imported, string Original, string Preview);
    public sealed record AssignmentResult(int Assigned, int AlreadyAssigned, int MissingPhotos);

    static Photo Read(SqliteDataReader reader) => new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
        DateTimeOffset.Parse(reader.GetString(3), System.Globalization.CultureInfo.InvariantCulture), reader.GetString(4), reader.GetString(5));

    static void Insert(SqliteConnection connection, SqliteTransaction? transaction, Photo photo)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT OR IGNORE INTO library_photos(hash,name,source,imported,original,preview)
            VALUES($hash,$name,$source,$imported,$original,$preview)
            """;
        command.Parameters.AddWithValue("$hash", photo.Hash);
        command.Parameters.AddWithValue("$name", photo.Name);
        command.Parameters.AddWithValue("$source", photo.Source);
        command.Parameters.AddWithValue("$imported", photo.Imported.ToString("O"));
        command.Parameters.AddWithValue("$original", photo.Original);
        command.Parameters.AddWithValue("$preview", photo.Preview);
        command.ExecuteNonQuery();
    }

    public IEnumerable<Photo> Photos()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT hash,name,source,imported,original,preview FROM library_photos";
        using var reader = command.ExecuteReader();
        var photos = new List<Photo>();
        while (reader.Read()) photos.Add(Read(reader));
        return photos;
    }

    static bool HasBytes(SqliteConnection connection, SqliteTransaction? transaction, string hash)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM library_photo_bytes WHERE hash=$hash)";
        command.Parameters.AddWithValue("$hash", hash);
        return Convert.ToInt64(command.ExecuteScalar()) != 0;
    }

    static void StoreBytes(SqliteConnection connection, SqliteTransaction? transaction, string hash, byte[] original, byte[] enhanced)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT OR IGNORE INTO library_photo_bytes(hash,original,enhanced) VALUES($hash,$original,$enhanced)";
        command.Parameters.AddWithValue("$hash", hash);
        command.Parameters.AddWithValue("$original", original);
        command.Parameters.AddWithValue("$enhanced", enhanced);
        command.ExecuteNonQuery();
    }

    public byte[]? MatchCache(string key)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM smart_match_cache WHERE key=$key";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() as byte[];
    }

    public void SaveMatchCache(string key, byte[] value)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR REPLACE INTO smart_match_cache(key,value) VALUES($key,$value)";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    public byte[] Bytes(string hash, bool original = false)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + (original ? "original" : "enhanced") + " FROM library_photo_bytes WHERE hash=$hash";
        command.Parameters.AddWithValue("$hash", hash);
        return command.ExecuteScalar() as byte[] ?? throw new InvalidDataException("Photo bytes missing: " + hash);
    }

    public string Preview(Photo photo) => Path.Combine(folder, photo.Preview);

    public string Materialize(Photo photo, bool original = false)
    {
        var cache = Path.Combine(root, "photo-cache");
        Directory.CreateDirectory(cache);
        var path = Path.Combine(cache, original ? photo.Original : photo.Preview);
        if (!File.Exists(path)) File.WriteAllBytes(path, Bytes(photo.Hash, original));
        return path;
    }

    public IEnumerable<Photo> ForOrder(Order order)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.hash,p.name,p.source,p.imported,p.original,p.preview
            FROM library_photos p JOIN library_photo_assignments a ON a.hash=p.hash WHERE a.order_id=$order
            """;
        command.Parameters.AddWithValue("$order", order.Id.ToString());
        using var reader = command.ExecuteReader();
        var photos = new List<Photo>();
        while (reader.Read()) photos.Add(Read(reader));
        return photos;
    }

    // Export a fresh snapshot directly from SQLite, never from the shared preview cache.
    public string ExportReviewPhotos(Order order, IEnumerable<string>? selectedHashes = null)
    {
        var selected = selectedHashes?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var label = new string((order.Asin + " - " + order.Title).Select(c => Path.GetInvalidFileNameChars().Contains(c) || char.IsControl(c) ? '_' : c).Take(65).ToArray()).Trim(' ', '.');
        var parent = Path.Combine(root, "review-exports", order.Id.ToString("N"));
        var folder = Path.Combine(parent, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..8] + " - " + label);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.hash, COALESCE((SELECT e.jpeg FROM library_photo_edits e
                WHERE e.hash=p.hash AND e.order_id=a.order_id ORDER BY e.rowid DESC LIMIT 1), b.enhanced)
            FROM library_photo_assignments a JOIN library_photos p ON p.hash=a.hash
            JOIN library_photo_bytes b ON b.hash=p.hash
            WHERE a.order_id=$order ORDER BY p.imported,p.hash
            """;
        command.Parameters.AddWithValue("$order", order.Id.ToString());
        using var reader = command.ExecuteReader();
        int count = 0;
        try
        {
            while (reader.Read())
            {
                if (selected != null && !selected.Contains(reader.GetString(0))) continue;
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, $"Review-{++count:D3}.jpg"), (byte[])reader[1]);
            }
            if (count == 0) throw new InvalidOperationException("No assigned photos to export. Select or assign photos first.");
            return folder;
        }
        catch
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            throw;
        }
    }

    public void SaveEdit(string hash, Order order, string id, byte[] jpeg)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO library_photo_edits(id,hash,order_id,jpeg) VALUES($id,$hash,$order,$jpeg)";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$hash", hash);
        command.Parameters.AddWithValue("$order", order.Id.ToString());
        command.Parameters.AddWithValue("$jpeg", jpeg);
        command.ExecuteNonQuery();
    }

    public IEnumerable<string> MaterializeEdits(Order order)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT e.id,e.jpeg FROM library_photo_edits e
            JOIN library_photo_assignments a ON a.hash=e.hash AND a.order_id=e.order_id
            WHERE e.order_id=$order AND e.rowid=(
                SELECT max(x.rowid) FROM library_photo_edits x WHERE x.hash=e.hash AND x.order_id=e.order_id)
            """;
        command.Parameters.AddWithValue("$order", order.Id.ToString());
        using var reader = command.ExecuteReader();
        var paths = new List<string>();
        var cache = Path.Combine(root, "photo-cache", order.Id.ToString());
        Directory.CreateDirectory(cache);
        while (reader.Read())
        {
            var path = Path.Combine(cache, Path.GetFileName(reader.GetString(0)) + ".jpg");
            if (!File.Exists(path)) File.WriteAllBytes(path, (byte[])reader[1]);
            paths.Add(path);
        }
        return paths;
    }

    public void RemoveEdit(string id, Order order)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM library_photo_edits WHERE id=$id AND order_id=$order";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$order", order.Id.ToString());
        command.ExecuteNonQuery();
    }

    public (Photo Photo, bool Existing)? ImportGoogle(string accountKey, string mediaId, byte[]? bytes, string name)
    {
        using (var connection = Open())
        using (var lookup = connection.CreateCommand())
        {
            lookup.CommandText = """
                SELECT p.hash,p.name,p.source,p.imported,p.original,p.preview
                FROM library_google_media g JOIN library_photos p ON p.hash=g.hash
                JOIN library_photo_bytes b ON b.hash=p.hash
                WHERE g.client=$account AND g.media_id=$media
                """;
            lookup.Parameters.AddWithValue("$account", accountKey);
            lookup.Parameters.AddWithValue("$media", mediaId);
            using var reader = lookup.ExecuteReader();
            if (reader.Read()) return (Read(reader), true);
        }

        if (bytes is null) return null;
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        bool existing;
        using (var connection = Open()) existing = HasBytes(connection, null, hash);
        var photo = Add(bytes, name, "Google Photos");
        using (var connection = Open())
        using (var transaction = connection.BeginTransaction())
        using (var save = connection.CreateCommand())
        {
            save.Transaction = transaction;
            save.CommandText = "INSERT OR REPLACE INTO library_google_media(client,media_id,hash) VALUES($account,$media,$hash)";
            save.Parameters.AddWithValue("$account", accountKey);
            save.Parameters.AddWithValue("$media", mediaId);
            save.Parameters.AddWithValue("$hash", photo.Hash);
            save.ExecuteNonQuery();
            transaction.Commit();
        }
        return (photo, existing);
    }

    public Photo Add(byte[] bytes, string name, string source)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length == 0) throw new InvalidDataException("Photo is empty.");
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        var extension = Path.GetExtension(name);
        if (extension.Length > 10 || extension.Any(character => !char.IsLetterOrDigit(character) && character != '.')) extension = ".img";

        var temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            PhotoProcessor.SaveJpeg(bytes, temp);
            var enhanced = File.ReadAllBytes(temp);
            using var connection = Open();
            using var transaction = connection.BeginTransaction();
            Photo photo;
            using (var query = connection.CreateCommand())
            {
                query.Transaction = transaction;
                query.CommandText = "SELECT hash,name,source,imported,original,preview FROM library_photos WHERE hash=$hash";
                query.Parameters.AddWithValue("$hash", hash);
                using var reader = query.ExecuteReader();
                if (reader.Read()) photo = Read(reader);
                else photo = new Photo(hash, Path.GetFileName(name), source, DateTimeOffset.UtcNow, hash + ".original" + extension, hash + ".jpg");
            }

            Insert(connection, transaction, photo);
            if (!HasBytes(connection, transaction, hash)) StoreBytes(connection, transaction, hash, bytes, enhanced);
            transaction.Commit();
            return photo;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public Dictionary<string, int> AssignmentCounts()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT hash,count(*) FROM library_photo_assignments GROUP BY hash";
        using var reader = command.ExecuteReader();
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read()) result[reader.GetString(0)] = reader.GetInt32(1);
        return result;
    }

    public void DeletePhotos(IEnumerable<string> hashes)
    {
        var unique = hashes.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var cachedFiles = new List<string>();
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        foreach (var hash in unique)
        {
            using (var photoQuery = connection.CreateCommand())
            {
                photoQuery.Transaction = transaction;
                photoQuery.CommandText = "SELECT original,preview FROM library_photos WHERE hash=$hash";
                photoQuery.Parameters.AddWithValue("$hash", hash);
                using var reader = photoQuery.ExecuteReader();
                if (reader.Read())
                {
                    foreach (var name in new[] { reader.GetString(0), reader.GetString(1) })
                        if (IsSafeLeaf(name)) cachedFiles.Add(Path.Combine(root, "photo-cache", name));
                }
            }
            using (var editQuery = connection.CreateCommand())
            {
                editQuery.Transaction = transaction;
                editQuery.CommandText = "SELECT id,order_id FROM library_photo_edits WHERE hash=$hash";
                editQuery.Parameters.AddWithValue("$hash", hash);
                using var reader = editQuery.ExecuteReader();
                while (reader.Read())
                    if (Guid.TryParse(reader.GetString(1), out var orderId))
                        cachedFiles.Add(Path.Combine(root, "photo-cache", orderId.ToString(), Path.GetFileName(reader.GetString(0)) + ".jpg"));
            }
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "DELETE FROM library_photos WHERE hash=$hash";
            command.Parameters.AddWithValue("$hash", hash);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
        foreach (var path in cachedFiles.Distinct(StringComparer.OrdinalIgnoreCase))
            try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
    }

    public void Enhance(string hash)
    {
        var temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            PhotoProcessor.SaveJpeg(Bytes(hash, original: true), temp);
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE library_photo_bytes SET enhanced=$bytes WHERE hash=$hash";
            command.Parameters.AddWithValue("$hash", hash);
            command.Parameters.AddWithValue("$bytes", File.ReadAllBytes(temp));
            if (command.ExecuteNonQuery() == 0) throw new InvalidDataException("Photo bytes are missing.");
            var cache = Path.Combine(root, "photo-cache", hash + ".jpg");
            if (File.Exists(cache)) File.Delete(cache);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public bool Assigned(Photo photo, Order order)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM library_photo_assignments WHERE hash=$hash AND order_id=$order)";
        command.Parameters.AddWithValue("$hash", photo.Hash);
        command.Parameters.AddWithValue("$order", order.Id.ToString());
        return Convert.ToInt64(command.ExecuteScalar()) != 0;
    }

    void Link(Photo photo, Order order)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO library_photo_assignments(hash,order_id) VALUES($hash,$order)";
        command.Parameters.AddWithValue("$hash", photo.Hash);
        command.Parameters.AddWithValue("$order", order.Id.ToString());
        command.ExecuteNonQuery();
    }

    public void Unlink(string hash, Order order)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM library_photo_assignments WHERE hash=$hash AND order_id=$order";
        command.Parameters.AddWithValue("$hash", hash);
        command.Parameters.AddWithValue("$order", order.Id.ToString());
        command.ExecuteNonQuery();
    }

    public void Assign(Photo photo, Order order) => Link(photo, order);

    public AssignmentResult AssignUnassigned(IEnumerable<Photo> photos, Order order)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using (var exists = connection.CreateCommand())
        {
            exists.Transaction = transaction;
            exists.CommandText = "SELECT EXISTS(SELECT 1 FROM orders WHERE id=$order)";
            exists.Parameters.AddWithValue("$order", order.Id.ToString());
            if (Convert.ToInt64(exists.ExecuteScalar()) == 0)
                throw new InvalidOperationException("The selected product no longer exists. Refresh the library and choose another product.");
        }

        var assigned = 0;
        var alreadyAssigned = 0;
        var missingPhotos = 0;
        foreach (var photo in photos.GroupBy(item => item.Hash, StringComparer.OrdinalIgnoreCase).Select(group => group.First()))
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                SELECT EXISTS(SELECT 1 FROM library_photos WHERE hash=$hash),
                       EXISTS(SELECT 1 FROM library_photo_assignments WHERE hash=$hash)
                """;
            command.Parameters.AddWithValue("$hash", photo.Hash);
            using var reader = command.ExecuteReader();
            reader.Read();
            var photoExists = reader.GetInt64(0) != 0;
            var hasAssignment = reader.GetInt64(1) != 0;
            reader.Close();
            if (!photoExists) { missingPhotos++; continue; }
            if (hasAssignment) { alreadyAssigned++; continue; }
            command.CommandText = "INSERT INTO library_photo_assignments(hash,order_id) VALUES($hash,$order)";
            command.Parameters.AddWithValue("$order", order.Id.ToString());
            assigned += command.ExecuteNonQuery();
        }
        transaction.Commit();
        return new AssignmentResult(assigned, alreadyAssigned, missingPhotos);
    }

    public void ImportExisting(IEnumerable<Order> orders)
    {
        using var connection = Open();
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT EXISTS(SELECT 1 FROM library_photo_migrations WHERE name='legacy-folders-v1')";
            if (Convert.ToInt64(check.ExecuteScalar()) != 0) return;
        }

        foreach (var order in orders)
        {
            var orderFolder = Path.Combine(root, order.Id.ToString());
            var originals = Path.Combine(orderFolder, "originals");
            if (!Directory.Exists(originals)) continue;
            foreach (var path in Directory.GetFiles(originals))
            {
                var hash = Path.GetFileNameWithoutExtension(path);
                if (!IsSha256(hash) || !File.Exists(Path.Combine(orderFolder, hash + ".jpg"))) continue;
                var photo = Add(File.ReadAllBytes(path), Path.GetFileName(path), "Existing product");
                Link(photo, order);
                foreach (var edit in Directory.GetFiles(orderFolder, hash + "-edit-*.jpg"))
                    SaveEdit(photo.Hash, order, Path.GetFileNameWithoutExtension(edit), File.ReadAllBytes(edit));
            }
        }

        using var mark = connection.CreateCommand();
        mark.CommandText = "INSERT OR IGNORE INTO library_photo_migrations(name) VALUES('legacy-folders-v1')";
        mark.ExecuteNonQuery();
    }
}
