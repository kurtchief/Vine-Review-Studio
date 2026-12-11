using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace VineReviewStudio;

public sealed class OrderStore
{
    readonly string root;

    public OrderStore(string root)
    {
        this.root = root;
        Directory.CreateDirectory(root);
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

    public List<Order> Load()
    {
        var databaseExisted = File.Exists(Path.Combine(root, "vine.db"));
        using var connection = Open();
        var requiredColumns = new[] { "id", "title", "asin", "details", "notes", "rating", "draft", "status", "order_date", "etv", "amazon_order_id", "image_url", "summary", "summary_input_hash", "review_starter" };
        var migrationNeeded = !DatabaseSafety.TableExists(connection, "orders") ||
            !DatabaseSafety.TableExists(connection, "metadata") ||
            !DatabaseSafety.TableExists(connection, "order_reference_images") ||
            !requiredColumns.All(DatabaseSafety.Columns(connection, "orders").Contains);
        if (databaseExisted && migrationNeeded) DatabaseSafety.Snapshot(connection, root);
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS orders(
                id TEXT PRIMARY KEY,title TEXT NOT NULL,asin TEXT NOT NULL,details TEXT NOT NULL,
                notes TEXT NOT NULL,rating TEXT NOT NULL,draft TEXT NOT NULL,
                status TEXT NOT NULL DEFAULT 'Awaiting review',order_date TEXT NOT NULL DEFAULT '',
                etv TEXT NOT NULL DEFAULT '',amazon_order_id TEXT NOT NULL DEFAULT '',image_url TEXT NOT NULL DEFAULT '',
                summary TEXT NOT NULL DEFAULT '',summary_input_hash TEXT NOT NULL DEFAULT '',review_starter TEXT NOT NULL DEFAULT '');
            CREATE TABLE IF NOT EXISTS metadata(key TEXT PRIMARY KEY,value TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS order_reference_images(
                order_id TEXT PRIMARY KEY REFERENCES orders(id) ON DELETE CASCADE,
                image_url TEXT NOT NULL,jpeg BLOB NOT NULL);
            """;
        command.ExecuteNonQuery();

        EnsureColumn(connection, transaction, "status", "TEXT NOT NULL DEFAULT 'Awaiting review'");
        EnsureColumn(connection, transaction, "order_date", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, transaction, "etv", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, transaction, "amazon_order_id", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, transaction, "image_url", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, transaction, "summary", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, transaction, "summary_input_hash", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, transaction, "review_starter", "TEXT NOT NULL DEFAULT ''");

        command.CommandText = "SELECT COUNT(*) FROM metadata WHERE key='legacy_import_v1'";
        if (Convert.ToInt64(command.ExecuteScalar()) == 0)
        {
            var legacyPath = Path.Combine(root, "orders.json");
            if (File.Exists(legacyPath))
            {
                var legacy = JsonSerializer.Deserialize<List<Order>>(File.ReadAllText(legacyPath))
                    ?? throw new InvalidDataException("Legacy order file did not contain a product list.");
                foreach (var order in legacy) Write(connection, transaction, order, migration: true);
            }
            command.CommandText = "INSERT INTO metadata(key,value) VALUES('legacy_import_v1','complete')";
            command.ExecuteNonQuery();
        }

        transaction.Commit();
        command.Transaction = null;
        command.CommandText = """
            SELECT id,title,asin,details,notes,rating,draft,status,order_date,etv,amazon_order_id,image_url,summary,summary_input_hash,review_starter
            FROM orders ORDER BY rowid
            """;
        using var reader = command.ExecuteReader();
        var orders = new List<Order>();
        while (reader.Read())
        {
            orders.Add(new Order
            {
                Id = Guid.Parse(reader.GetString(0)), Title = reader.GetString(1), Asin = reader.GetString(2),
                Details = reader.GetString(3), Notes = reader.GetString(4), Rating = reader.GetString(5),
                Draft = reader.GetString(6), ReviewStatus = reader.GetString(7), OrderDate = reader.GetString(8),
                Etv = reader.GetString(9), AmazonOrderId = reader.GetString(10), ImageUrl = reader.GetString(11),
                Summary = reader.GetString(12), SummaryInputHash = reader.GetString(13), ReviewStarter = reader.GetString(14)
            });
        }
        return orders;
    }

    static void EnsureColumn(SqliteConnection connection, SqliteTransaction transaction, string column, string declaration)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA table_info(orders)";
        using var reader = command.ExecuteReader();
        var found = false;
        while (reader.Read()) found |= reader.GetString(1).Equals(column, StringComparison.OrdinalIgnoreCase);
        reader.Close();
        if (found) return;
        command.CommandText = $"ALTER TABLE orders ADD COLUMN {column} {declaration}";
        command.ExecuteNonQuery();
    }

    public void Delete(Guid id)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        DeleteFromIfExists(connection, transaction, "library_photo_assignments", "order_id", id.ToString());
        DeleteFromIfExists(connection, transaction, "library_photo_edits", "order_id", id.ToString());
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM orders WHERE id=$id";
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    static void DeleteFromIfExists(SqliteConnection connection, SqliteTransaction transaction, string table, string column, string id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name=$table";
        command.Parameters.AddWithValue("$table", table);
        if (command.ExecuteScalar() is null) return;
        command.Parameters.Clear();
        command.CommandText = $"DELETE FROM {table} WHERE {column}=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void SaveReferenceImage(Guid orderId, string imageUrl, byte[] jpeg)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO order_reference_images(order_id,image_url,jpeg) VALUES($id,$url,$jpeg)
            ON CONFLICT(order_id) DO UPDATE SET image_url=excluded.image_url,jpeg=excluded.jpeg
            """;
        command.Parameters.AddWithValue("$id", orderId.ToString());
        command.Parameters.AddWithValue("$url", imageUrl);
        command.Parameters.AddWithValue("$jpeg", jpeg);
        command.ExecuteNonQuery();
    }

    public (string ImageUrl, byte[] Jpeg)? ReferenceImage(Guid orderId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT image_url,jpeg FROM order_reference_images WHERE order_id=$id";
        command.Parameters.AddWithValue("$id", orderId.ToString());
        using var reader = command.ExecuteReader();
        return reader.Read() ? (reader.GetString(0), (byte[])reader[1]) : null;
    }

    public void DeleteReferenceImage(Guid orderId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM order_reference_images WHERE order_id=$id";
        command.Parameters.AddWithValue("$id", orderId.ToString());
        command.ExecuteNonQuery();
    }

    public void Backup(string destination)
    {
        using var source = Open();
        using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destination, Pooling = false }.ToString());
        target.Open();
        source.BackupDatabase(target);
        using var command = target.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        if ((string?)command.ExecuteScalar() != "ok") throw new InvalidDataException("Backup database integrity check failed.");
    }

    public void Save(IEnumerable<Order> orders)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        foreach (var order in orders) Write(connection, transaction, order, migration: false);
        transaction.Commit();
    }

    static void Write(SqliteConnection connection, SqliteTransaction transaction, Order order, bool migration)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO orders(id,title,asin,details,notes,rating,draft,status,order_date,etv,amazon_order_id,image_url,summary,summary_input_hash,review_starter)
            VALUES($id,$title,$asin,$details,$notes,$rating,$draft,$status,$date,$etv,$amazonid,$imageurl,$summary,$summaryhash,$starter)
            ON CONFLICT(id)
            """ + (migration ? "DO NOTHING" : """
                DO UPDATE SET title=excluded.title,asin=excluded.asin,details=excluded.details,notes=excluded.notes,
                    rating=excluded.rating,draft=excluded.draft,status=excluded.status,order_date=excluded.order_date,
                    etv=excluded.etv,amazon_order_id=excluded.amazon_order_id,image_url=excluded.image_url,
                    summary=excluded.summary,summary_input_hash=excluded.summary_input_hash,review_starter=excluded.review_starter
                """);
        command.Parameters.AddWithValue("$id", order.Id.ToString());
        command.Parameters.AddWithValue("$title", order.Title);
        command.Parameters.AddWithValue("$asin", order.Asin);
        command.Parameters.AddWithValue("$details", order.Details);
        command.Parameters.AddWithValue("$notes", order.Notes);
        command.Parameters.AddWithValue("$rating", order.Rating);
        command.Parameters.AddWithValue("$draft", order.Draft);
        command.Parameters.AddWithValue("$status", order.ReviewStatus);
        command.Parameters.AddWithValue("$date", order.OrderDate);
        command.Parameters.AddWithValue("$etv", order.Etv);
        command.Parameters.AddWithValue("$amazonid", order.AmazonOrderId);
        command.Parameters.AddWithValue("$imageurl", order.ImageUrl);
        command.Parameters.AddWithValue("$summary", order.Summary);
        command.Parameters.AddWithValue("$summaryhash", order.SummaryInputHash);
        command.Parameters.AddWithValue("$starter", order.ReviewStarter);
        command.ExecuteNonQuery();
    }
}
