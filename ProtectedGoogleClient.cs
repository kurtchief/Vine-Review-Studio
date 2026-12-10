using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VineReviewStudio;

internal static class ProtectedGoogleClient
{
    const string ProtectedExtension = ".dpapi";

    internal static void Save(string path, string json)
    {
        using var document = JsonDocument.Parse(json);
        var installed = document.RootElement.GetProperty("installed");
        if (string.IsNullOrWhiteSpace(installed.GetProperty("client_id").GetString()) ||
            string.IsNullOrWhiteSpace(installed.GetProperty("client_secret").GetString()))
            throw new InvalidDataException("Desktop OAuth client ID and secret are required.");
        var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, protectedBytes);
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    internal static string Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (!Path.GetExtension(path).Equals(ProtectedExtension, StringComparison.OrdinalIgnoreCase)) return Encoding.UTF8.GetString(bytes);
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser));
    }

    internal static string MigrateLegacy(string root, string path)
    {
        if (!File.Exists(path) || Path.GetExtension(path).Equals(ProtectedExtension, StringComparison.OrdinalIgnoreCase)) return path;
        var protectedPath = Path.Combine(root, "google-client" + ProtectedExtension);
        Save(protectedPath, File.ReadAllText(path));
        return protectedPath;
    }
}
