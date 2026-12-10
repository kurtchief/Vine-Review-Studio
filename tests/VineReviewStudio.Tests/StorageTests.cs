using System.IO;
using Microsoft.Data.Sqlite;
using System.Windows;
using Xunit;

namespace VineReviewStudio.Tests;

public sealed class StorageTests
{
    [Fact]
    public void Existing_order_schema_migrates_without_changing_existing_values()
    {
        var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(root, "vine.db") }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "CREATE TABLE orders(id TEXT PRIMARY KEY,title TEXT NOT NULL,asin TEXT NOT NULL,details TEXT NOT NULL,notes TEXT NOT NULL,rating TEXT NOT NULL,draft TEXT NOT NULL); INSERT INTO orders VALUES('00000000-0000-0000-0000-000000000001','Lamp','B000000001','details','notes','5','draft');";
                command.ExecuteNonQuery();
            }

            var order = Assert.Single(new OrderStore(root).Load());
            Assert.Equal("Lamp", order.Title);
            Assert.Equal("details", order.Details);
            Assert.Equal("draft", order.Draft);
            Assert.Equal("Awaiting review", order.ReviewStatus);
        }
        finally { TestSupport.DeleteTempDirectory(root); }
    }

    [Fact]
    public void Backup_is_a_consistent_sqlite_snapshot()
    {
        var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var store = new OrderStore(root);
            store.Load();
            store.Save(new[] { new Order { Asin = "B000000001", Title = "Lamp" } });
            var backup = Path.Combine(root, "backup.db");
            store.Backup(backup);
            using var copy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backup, Mode = SqliteOpenMode.ReadOnly }.ToString());
            copy.Open();
            using var command = copy.CreateCommand();
            command.CommandText = "PRAGMA integrity_check";
            Assert.Equal("ok", command.ExecuteScalar());
        }
        finally { TestSupport.DeleteTempDirectory(root); }
    }

    [Fact]
    public void Photo_import_deduplicates_bytes_and_preserves_original_data()
    {
        TestSupport.OnSta(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var library = new PhotoLibrary(root);
                var bytes = TestSupport.Png(System.Windows.Media.Colors.CornflowerBlue);
                var first = library.Add(bytes, "fixture.png", "test");
                var duplicate = library.Add(bytes, "copy.png", "test");
                Assert.Equal(first.Hash, duplicate.Hash);
                Assert.Equal(bytes, library.Bytes(first.Hash, original: true));
                Assert.NotEmpty(library.Bytes(first.Hash));
                Assert.Single(library.Photos());
            }
            finally { TestSupport.DeleteTempDirectory(root); }
            return true;
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Secondary_windows_construct_with_both_themes(bool dark)
    {
        TestSupport.OnSta(() =>
        {
            var previous = WindowTheme.Dark;
            WindowTheme.Dark = dark;
            try
            {
                var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(root);
                try
                {
                    var settings = new LocalAiSetup("llama3.2", "qwen2.5vl:7b", false);
                    WindowTheme.Apply(settings);
                    var matching = new SmartMatchWindow(new PhotoLibrary(root), Array.Empty<Order>(), visionEnabled: false);
                    WindowTheme.Apply(matching);
                    Assert.NotNull(settings.Content);
                    Assert.NotNull(matching.Content);
                    Assert.NotNull(settings.Template);
                    Assert.NotNull(matching.Template);
                }
                finally { TestSupport.DeleteTempDirectory(root); }
            }
            finally { WindowTheme.Dark = previous; }
            return true;
        });
    }
}
