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

    public static byte[] ProductPattern(Color color, int shape, double scale = 1)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new SolidColorBrush(Color.FromRgb(222, 222, 222)), null, new Rect(0, 0, 96, 72));
            var width = 26 * scale;
            var height = 30 * scale;
            var bounds = new Rect((96 - width) / 2, (72 - height) / 2, width, height);
            var brush = new SolidColorBrush(color);
            if (shape % 3 == 0) context.DrawRectangle(brush, null, bounds);
            else if (shape % 3 == 1) context.DrawEllipse(brush, null, new Point(48, 36), width / 2, height / 2);
            else context.DrawRoundedRectangle(brush, null, bounds, 6, 6);
            context.DrawRectangle(new SolidColorBrush(Color.FromRgb(245, 245, 245)), null,
                new Rect(45, 27, 6, 18));
        }

        var bitmap = new RenderTargetBitmap(96, 72, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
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
