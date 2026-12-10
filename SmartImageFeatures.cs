using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VineReviewStudio;

internal static class SmartImageFeatures
{
    const int Side = 64;
    const int FeatureCount = 240;

    public static float[] Get(PhotoLibrary library, byte[] bytes)
    {
        var key = "visual-v4-foreground:" + Convert.ToHexString(SHA256.HashData(bytes));
        var cached = library.MatchCache(key);
        if (cached is not null && cached.Length == FeatureCount * sizeof(float))
        {
            var features = new float[FeatureCount];
            Buffer.BlockCopy(cached, 0, features, 0, cached.Length);
            return features;
        }

        using var stream = new MemoryStream(bytes, writable: false);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder.Frames.Count == 0) throw new InvalidDataException("Photo contains no image frame.");
        var frame = decoder.Frames[0];
        if (frame.PixelWidth <= 0 || frame.PixelHeight <= 0 || (long)frame.PixelWidth * frame.PixelHeight > 80_000_000)
            throw new InvalidDataException("Photo dimensions are invalid or exceed the 80 megapixel analysis limit.");

        var visual = new DrawingVisual();
        var scale = Math.Min((double)Side / frame.PixelWidth, (double)Side / frame.PixelHeight);
        var width = frame.PixelWidth * scale;
        var height = frame.PixelHeight * scale;
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new SolidColorBrush(Color.FromRgb(128, 128, 128)), null, new Rect(0, 0, Side, Side));
            context.DrawImage(frame, new Rect((Side - width) / 2, (Side - height) / 2, width, height));
        }
        var canvas = new RenderTargetBitmap(Side, Side, 96, 96, PixelFormats.Pbgra32);
        canvas.Render(visual);
        canvas.Freeze();
        var bitmap = new FormatConvertedBitmap(canvas, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[Side * Side * 4];
        bitmap.CopyPixels(pixels, Side * 4, 0);

        var featuresOut = new float[FeatureCount];
        for (var y = 0; y < Side; y++)
        for (var x = 0; x < Side; x++)
        {
            var index = (y * Side + x) * 4;
            var blue = pixels[index]; var green = pixels[index + 1]; var red = pixels[index + 2];
            var maximum = Math.Max(red, Math.Max(green, blue));
            var minimum = Math.Min(red, Math.Min(green, blue));
            var neutral = maximum - minimum < 18;
            var histogramWeight = neutral ? .08f : 1f;
            if (maximum > 245 || maximum < 12) histogramWeight *= .2f;
            var colorBin = (red / 64) * 16 + (green / 64) * 4 + blue / 64;
            featuresOut[colorBin] += histogramWeight;

            var cell = Math.Min(3, y * 4 / Side) * 4 + Math.Min(3, x * 4 / Side);
            var spatialWeight = neutral ? .05f : 1f;
            featuresOut[64 + cell * 3] += red / 255f * spatialWeight;
            featuresOut[65 + cell * 3] += green / 255f * spatialWeight;
            featuresOut[66 + cell * 3] += blue / 255f * spatialWeight;
        }

        for (var y = 1; y < Side - 1; y++)
        for (var x = 1; x < Side - 1; x++)
        {
            var index = (y * Side + x) * 4;
            double Luma(int at) => (pixels[at + 2] * .2126 + pixels[at + 1] * .7152 + pixels[at] * .0722);
            var dx = Luma(index + 4) - Luma(index - 4);
            var dy = Luma(index + Side * 4) - Luma(index - Side * 4);
            var magnitude = Math.Sqrt(dx * dx + dy * dy);
            if (magnitude < 12) continue;
            var cell = Math.Min(3, y * 4 / Side) * 4 + Math.Min(3, x * 4 / Side);
            var bin = Math.Min(7, (int)((Math.Atan2(dy, dx) + Math.PI) / (2 * Math.PI) * 8));
            featuresOut[112 + cell * 8 + bin] += (float)magnitude;
        }

        Normalize(featuresOut, 0, 64);
        Normalize(featuresOut, 64, 48);
        Normalize(featuresOut, 112, 128);
        var data = new byte[featuresOut.Length * sizeof(float)];
        Buffer.BlockCopy(featuresOut, 0, data, 0, data.Length);
        library.SaveMatchCache(key, data);
        return featuresOut;
    }

    static void Normalize(float[] values, int start, int count)
    {
        double norm = 0;
        for (var i = start; i < start + count; i++) norm += (double)values[i] * values[i];
        if (norm <= 0) return;
        var inverse = 1 / Math.Sqrt(norm);
        for (var i = start; i < start + count; i++) values[i] = (float)(values[i] * inverse);
    }

    public static double Similarity(float[] a, float[] b)
    {
        if (a.Length != FeatureCount || b.Length != FeatureCount) return 0;
        double weighted = 0, totalWeight = 0;
        CompareBlock(a, b, 0, 64, .4, ref weighted, ref totalWeight);
        CompareBlock(a, b, 64, 48, .3, ref weighted, ref totalWeight);
        CompareBlock(a, b, 112, 128, .3, ref weighted, ref totalWeight);
        return totalWeight == 0 ? 0 : Math.Clamp(weighted / totalWeight, 0, 1);
    }

    static void CompareBlock(float[] a, float[] b, int start, int count, double weight, ref double score, ref double totalWeight)
    {
        double dot = 0, normA = 0, normB = 0;
        for (var i = start; i < start + count; i++)
        {
            dot += (double)a[i] * b[i];
            normA += (double)a[i] * a[i];
            normB += (double)b[i] * b[i];
        }
        if (normA == 0 && normB == 0) return;
        totalWeight += weight;
        if (normA > 0 && normB > 0) score += Math.Clamp(dot, 0, 1) * weight;
    }
}
