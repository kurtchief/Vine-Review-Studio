using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace VineReviewStudio;

internal static class SmartOcr
{
    public static string Read(PhotoLibrary library, byte[] bytes, string executable, CancellationToken ct, string language = "eng")
    {
        executable = Path.GetFullPath(executable);
        if (!File.Exists(executable) || !Path.GetFileName(executable).Equals("tesseract.exe", StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("Choose an installed tesseract.exe.", executable);
        if (bytes.Length > 30 * 1024 * 1024) throw new InvalidDataException("OCR input exceeds 30 MB.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(language, "^[A-Za-z0-9_+.-]{1,32}$"))
            throw new InvalidDataException("Invalid Tesseract language code.");

        var info = new FileInfo(executable);
        var key = "ocr-v2:" + executable + ":" + info.Length + ":" + info.LastWriteTimeUtc.Ticks + ":" + language + ":" + Convert.ToHexString(SHA256.HashData(bytes));
        var cached = library.MatchCache(key);
        if (cached is not null) return Encoding.UTF8.GetString(cached);

        var tempPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            File.WriteAllBytes(tempPath, bytes);
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var argument in new[] { tempPath, "stdout", "-l", language, "--psm", "11" }) start.ArgumentList.Add(argument);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Cannot start OCR.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            var output = ReadBoundedAsync(process.StandardOutput, 1_000_000, timeout.Token);
            var error = ReadBoundedAsync(process.StandardError, 64_000, timeout.Token);
            var exit = process.WaitForExitAsync(timeout.Token);
            try { Task.WhenAll(output, error, exit).GetAwaiter().GetResult(); }
            catch (OperationCanceledException)
            {
                Stop(process);
                ct.ThrowIfCancellationRequested();
                throw new TimeoutException("OCR exceeded its 60-second time limit.");
            }
            catch { Stop(process); throw; }
            if (process.ExitCode != 0) throw new InvalidOperationException("Tesseract failed: " + error.GetAwaiter().GetResult());
            var result = output.GetAwaiter().GetResult();
            library.SaveMatchCache(key, Encoding.UTF8.GetBytes(result));
            return result;
        }
        finally { if (File.Exists(tempPath)) File.Delete(tempPath); }
    }

    static async Task<string> ReadBoundedAsync(StreamReader reader, int maximum, CancellationToken ct)
    {
        var output = new StringBuilder();
        var buffer = new char[4096];
        while (true)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false);
            if (read == 0) return output.ToString();
            if (output.Length + read > maximum) throw new InvalidDataException("Tesseract output exceeded its safety limit.");
            output.Append(buffer, 0, read);
        }
    }

    static void Stop(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { }
        try { process.WaitForExit(5000); }
        catch (InvalidOperationException) { }
    }
}
