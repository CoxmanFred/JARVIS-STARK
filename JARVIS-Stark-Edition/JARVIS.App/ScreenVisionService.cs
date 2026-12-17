using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;

namespace Jarvis;

public static class ScreenVisionService
{
    public static string CapturePrimaryScreenAsJpegBase64()
    {
        var bounds = new Rectangle(0, 0,
            (int)Math.Ceiling(SystemParameters.PrimaryScreenWidth),
            (int)Math.Ceiling(SystemParameters.PrimaryScreenHeight));
        if (bounds.Width <= 0 || bounds.Height <= 0)
            throw new InvalidOperationException("Dimensions de l'écran principal indisponibles.");

        using var source = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(source))
            graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);

        const int maxDimension = 1600;
        var scale = Math.Min(1d, (double)maxDimension / Math.Max(source.Width, source.Height));
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        using var resized = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(resized))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(source, new Rectangle(0, 0, width, height));
        }

        using var output = new MemoryStream();
        resized.Save(output, ImageFormat.Jpeg);
        return Convert.ToBase64String(output.ToArray());
    }
}