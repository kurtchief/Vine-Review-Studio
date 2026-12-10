using System.Runtime.ExceptionServices;
using System.IO;
using Microsoft.Data.Sqlite;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VineReviewStudio.Tests;

internal static class TestSupport
{
    public static T OnSta<T>(Func<T> action)
    {
        T? result = default;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { result = action(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
        return result!;
    }

    public static byte[] Png(Color color)
    {
        var bitmap = BitmapSource.Create(16, 12, 96, 96, PixelFormats.Bgra32, null,
            Enumerable.Range(0, 16 * 12).SelectMany(_ => new[] { color.B, color.G, color.R, color.A }).ToArray(), 16 * 4);
        bitmap.Freeze();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }

    public static void DeleteTempDirectory(string path)
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
    }
}
