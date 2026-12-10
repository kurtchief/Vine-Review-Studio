using System.IO;
using System.IO.Compression;
using Microsoft.Data.Sqlite;
using Xunit;

namespace VineReviewStudio.Tests;

public sealed class BackupRecoveryTests
{
    [Fact]
    public void Backup_and_restore_round_trip_database_photos_edits_preferences_parser_and_thumbnails()
    {
        TestSupport.OnSta(() =>
        {
            var parent = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
            var root = Path.Combine(parent, "library");
            Directory.CreateDirectory(root);
            try
            {
                var store = new OrderStore(root);
                store.Load();
                var order = new Order { Asin = "B000000001", Title = "Original lamp", Details = "Synthetic listing", Summary = "Saved summary", SummaryInputHash = "fixture" };
                store.Save(new[] { order });
                var library = new PhotoLibrary(root);
                var original = TestSupport.Png(System.Windows.Media.Colors.CornflowerBlue);
                var photo = library.Add(original, "lamp.png", "fixture");
                library.Assign(photo, order);
                library.SaveEdit(photo.Hash, order, "fixture-edit", TestSupport.Png(System.Windows.Media.Colors.DarkOrange));
                File.WriteAllText(Path.Combine(root, "preferences.json"), "fixture preferences");
                File.WriteAllText(Path.Combine(root, "amazon-parser.json"), "fixture parser");
                File.WriteAllText(Path.Combine(root, "amazon-import-history.jsonl"), "fixture import history");
                Directory.CreateDirectory(Path.Combine(root, "thumbnails"));
                File.WriteAllText(Path.Combine(root, "thumbnails", order.Id + ".jpg"), "fixture thumbnail");
                Directory.CreateDirectory(Path.Combine(root, "photo-cache"));
                File.WriteAllText(Path.Combine(root, "photo-cache", "stale.jpg"), "stale cache");
                File.WriteAllText(Path.Combine(root, "google-import-fixture.bin"), "pending session state");
                File.WriteAllText(Path.Combine(root, "google-token.bin"), "credential must remain outside the backup");

                var backup = Path.Combine(parent, "library.zip");
                LibraryBackup.Create(root, backup, store);
                using (var zip = ZipFile.OpenRead(backup))
                {
                    Assert.Contains(zip.Entries, entry => entry.FullName == "vine.db");
                    Assert.Contains(zip.Entries, entry => entry.FullName == "amazon-parser.json");
                    Assert.Contains(zip.Entries, entry => entry.FullName == $"thumbnails/{order.Id}.jpg");
                    Assert.DoesNotContain(zip.Entries, entry => entry.FullName == "google-token.bin");
                    Assert.DoesNotContain(zip.Entries, entry => entry.FullName.StartsWith("photo-cache/", StringComparison.Ordinal));
                }

                store.Delete(order.Id);
                library.DeletePhotos(new[] { photo.Hash });
                File.WriteAllText(Path.Combine(root, "preferences.json"), "changed");
                SqliteConnection.ClearAllPools();
                LibraryRecovery.Restore(root, backup);

                var restored = Assert.Single(store.Load());
                Assert.Equal(order.Summary, restored.Summary);
                Assert.Equal(order.SummaryInputHash, restored.SummaryInputHash);
                var restoredLibrary = new PhotoLibrary(root);
                var restoredPhoto = Assert.Single(restoredLibrary.ForOrder(restored));
                Assert.Equal(original, restoredLibrary.Bytes(restoredPhoto.Hash, original: true));
                Assert.Single(restoredLibrary.MaterializeEdits(restored));
                Assert.Equal("fixture preferences", File.ReadAllText(Path.Combine(root, "preferences.json")));
                Assert.Equal("fixture parser", File.ReadAllText(Path.Combine(root, "amazon-parser.json")));
                Assert.Equal("fixture thumbnail", File.ReadAllText(Path.Combine(root, "thumbnails", order.Id + ".jpg")));
                Assert.True(File.Exists(Path.Combine(root, "google-token.bin")));
                Assert.False(File.Exists(Path.Combine(root, "google-import-fixture.bin")));
                Assert.False(File.Exists(Path.Combine(root, "photo-cache", "stale.jpg")));
                Assert.Contains(Directory.GetDirectories(parent, "VineRecovery-*"), path => Directory.EnumerateFileSystemEntries(path).Any());
            }
            finally { TestSupport.DeleteTempDirectory(parent); }
            return true;
        });
    }

    [Fact]
    public void Restore_rejects_traversal_before_moving_library_data()
    {
        var parent = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
        var root = Path.Combine(parent, "library");
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "preferences.json"), "keep");
            var archive = Path.Combine(parent, "unsafe.zip");
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            using (var writer = new StreamWriter(zip.CreateEntry("../outside.txt").Open())) writer.Write("unsafe");

            Assert.Throws<InvalidDataException>(() => LibraryRecovery.Restore(root, archive));
            Assert.Equal("keep", File.ReadAllText(Path.Combine(root, "preferences.json")));
            Assert.False(File.Exists(Path.Combine(parent, "outside.txt")));
        }
        finally { TestSupport.DeleteTempDirectory(parent); }
    }

    [Fact]
    public void Restore_failure_after_install_rolls_back_existing_library()
    {
        var parent = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
        var root = Path.Combine(parent, "library");
        Directory.CreateDirectory(root);
        try
        {
            var store = new OrderStore(root);
            store.Load();
            var order = new Order { Asin = "B000000001", Title = "Before restore" };
            store.Save(new[] { order });
            File.WriteAllText(Path.Combine(root, "preferences.json"), "before");

            var backupRoot = Path.Combine(parent, "source");
            Directory.CreateDirectory(backupRoot);
            var sourceStore = new OrderStore(backupRoot);
            sourceStore.Load();
            sourceStore.Save(new[] { new Order { Asin = "B000000002", Title = "In archive" } });
            var archive = Path.Combine(parent, "valid.zip");
            LibraryBackup.Create(backupRoot, archive, sourceStore);
            SqliteConnection.ClearAllPools();

            Assert.Throws<IOException>(() => LibraryRecovery.RestoreCore(root, archive, step =>
            {
                if (step.StartsWith("installed:", StringComparison.Ordinal)) throw new IOException("Injected fixture failure.");
            }));
            Assert.Equal("Before restore", Assert.Single(store.Load()).Title);
            Assert.Equal("before", File.ReadAllText(Path.Combine(root, "preferences.json")));
        }
        finally { TestSupport.DeleteTempDirectory(parent); }
    }
}
