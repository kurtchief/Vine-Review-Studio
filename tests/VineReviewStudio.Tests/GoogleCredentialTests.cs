using System.IO;
using System.Text;
using Xunit;

namespace VineReviewStudio.Tests;

public sealed class GoogleCredentialTests
{
    const string FixtureJson = "{\"installed\":{\"client_id\":\"fixture-client.apps.googleusercontent.com\",\"client_secret\":\"synthetic-only-secret\"}}";

    [Fact]
    public void New_OAuth_client_configuration_is_DPAPI_protected_at_rest()
    {
        var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "google-client.dpapi");
            ProtectedGoogleClient.Save(path, FixtureJson);
            var stored = File.ReadAllBytes(path);
            Assert.DoesNotContain("synthetic-only-secret", Encoding.UTF8.GetString(stored), StringComparison.Ordinal);
            Assert.Equal(FixtureJson, ProtectedGoogleClient.Read(path));
        }
        finally { TestSupport.DeleteTempDirectory(root); }
    }

    [Fact]
    public void Legacy_plaintext_OAuth_configuration_is_migrated_without_deleting_the_original()
    {
        var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var legacy = Path.Combine(root, "google-client.json");
            File.WriteAllText(legacy, FixtureJson);
            var protectedPath = ProtectedGoogleClient.MigrateLegacy(root, legacy);
            Assert.Equal(Path.Combine(root, "google-client.dpapi"), protectedPath);
            Assert.True(File.Exists(legacy));
            Assert.Equal(FixtureJson, ProtectedGoogleClient.Read(protectedPath));
        }
        finally { TestSupport.DeleteTempDirectory(root); }
    }
}
