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
            var beforeMigration = Assert.Single(Directory.GetFiles(root, "vine.db.pre-migration-*.backup"));
            using var backup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = beforeMigration, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            backup.Open();
            using var verify = backup.CreateCommand();
            verify.CommandText = "SELECT title FROM orders WHERE asin='B000000001'";
            Assert.Equal("Lamp", verify.ExecuteScalar());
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
    public void Listing_summary_is_stored_per_product_and_survives_reopening()
    {
        var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var store = new OrderStore(root);
            store.Load();
            var product = new Order { Asin = "B000000001", Title = "Lamp", Details = "A synthetic listing.", Summary = "Factual listing summary", SummaryInputHash = "fixture-hash" };
            store.Save(new[] { product });

            var reloaded = Assert.Single(store.Load());
            Assert.Equal(product.Summary, reloaded.Summary);
            Assert.Equal(product.SummaryInputHash, reloaded.SummaryInputHash);
        }
        finally { TestSupport.DeleteTempDirectory(root); }
    }

    [Fact]
    public void Invalid_legacy_import_rolls_back_schema_marker_and_can_be_retried()
    {
        var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "orders.json"), "not-json");
            var store = new OrderStore(root);
            Assert.Throws<System.Text.Json.JsonException>(() => store.Load());
            SqliteConnection.ClearAllPools();
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(root, "vine.db") }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name='metadata'";
                Assert.Equal(0L, command.ExecuteScalar());
            }

            File.WriteAllText(Path.Combine(root, "orders.json"), "[{\"Asin\":\"B000000001\",\"Title\":\"Lamp\"}]");
            Assert.Equal("Lamp", Assert.Single(store.Load()).Title);
            Assert.Equal("Lamp", Assert.Single(store.Load()).Title);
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

    [Fact]
    public void Google_media_mappings_are_account_scoped_and_resume_idempotently()
    {
        TestSupport.OnSta(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var library = new PhotoLibrary(root);
                var bytes = TestSupport.Png(System.Windows.Media.Colors.MediumSeaGreen);
                var first = library.ImportGoogle("account-a", "media-1", bytes, "first.png");
                Assert.NotNull(first);
                Assert.False(first.Value.Existing);
                var resumed = library.ImportGoogle("account-a", "media-1", null, "first.png");
                Assert.NotNull(resumed);
                Assert.True(resumed.Value.Existing);
                Assert.Equal(first.Value.Photo.Hash, resumed.Value.Photo.Hash);

                var sameBytes = library.ImportGoogle("account-a", "media-2", bytes, "duplicate.png");
                Assert.True(sameBytes!.Value.Existing);
                Assert.Equal(first.Value.Photo.Hash, sameBytes.Value.Photo.Hash);
                var otherAccount = library.ImportGoogle("account-b", "media-1", TestSupport.Png(System.Windows.Media.Colors.Salmon), "other.png");
                Assert.NotEqual(first.Value.Photo.Hash, otherAccount!.Value.Photo.Hash);
                Assert.Equal(2, library.Photos().Count());
            }
            finally { TestSupport.DeleteTempDirectory(root); }
            return true;
        });
    }

    [Fact]
    public void Photo_deletion_cascades_assignments_and_edits_and_invalidates_disposable_preview_files()
    {
        TestSupport.OnSta(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var store = new OrderStore(root);
                store.Load();
                var order = new Order { Asin = "B000000001", Title = "Lamp" };
                store.Save(new[] { order });
                var library = new PhotoLibrary(root);
                var photo = library.Add(TestSupport.Png(System.Windows.Media.Colors.CornflowerBlue), "lamp.png", "fixture");
                library.Assign(photo, order);
                library.SaveEdit(photo.Hash, order, "edit-fixture", TestSupport.Png(System.Windows.Media.Colors.DarkOrange));
                var cached = library.Materialize(photo);
                Assert.True(File.Exists(cached));

                library.DeletePhotos(new[] { photo.Hash });

                Assert.False(File.Exists(cached));
                Assert.Empty(library.Photos());
                Assert.Empty(library.ForOrder(order));
                Assert.Empty(library.MaterializeEdits(order));
                Assert.Throws<InvalidDataException>(() => library.Bytes(photo.Hash, original: true));
            }
            finally { TestSupport.DeleteTempDirectory(root); }
            return true;
        });
    }

    [Fact]
    public void Bulk_match_approval_assigns_only_still_unassigned_photos_in_one_operation()
    {
        TestSupport.OnSta(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var store = new OrderStore(root);
                store.Load();
                var target = new Order { Asin = "B000000001", Title = "Target" };
                var other = new Order { Asin = "B000000002", Title = "Other" };
                store.Save(new[] { target, other });
                var library = new PhotoLibrary(root);
                var bytes1 = TestSupport.Png(System.Windows.Media.Colors.CornflowerBlue);
                var bytes2 = TestSupport.Png(System.Windows.Media.Colors.Goldenrod);
                var assignedElsewhere = library.Add(bytes1, "one.png", "test");
                var available = library.Add(bytes2, "two.png", "test");
                library.Assign(assignedElsewhere, other);
                var stale = available with { Hash = new string('0', 64) };

                var result = library.AssignUnassigned(new[] { assignedElsewhere, available, stale }, target);

                Assert.Equal(1, result.Assigned);
                Assert.Equal(1, result.AlreadyAssigned);
                Assert.Equal(1, result.MissingPhotos);
                Assert.False(library.Assigned(assignedElsewhere, target));
                Assert.True(library.Assigned(assignedElsewhere, other));
                Assert.True(library.Assigned(available, target));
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

    [Fact]
    public void Main_window_starts_against_an_isolated_library()
    {
        var root = Path.Combine(Path.GetTempPath(), "vine-main-window-" + Guid.NewGuid().ToString("N"));
        try
        {
            TestSupport.OnSta(() =>
            {
                var window = new MainWindow(root);
                Assert.True(window.IsEnabled);
                Assert.Equal("Vine Review Studio", window.Title);
                Assert.True(File.Exists(Path.Combine(root, "vine.db")));
                window.Close();
                return true;
            });
        }
        finally { TestSupport.DeleteTempDirectory(root); }
    }
}
