using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using PhoenixVision;

internal static class PreviewMemoryTests
{
    private static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        Console.WriteLine("OK   " + name);
    }
    public static int Main(string[] args)
    {
        string path = Path.Combine(args[0], "large-preview.png");
        Directory.CreateDirectory(args[0]);
        using (Bitmap source = new Bitmap(2400, 1200, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(source)) g.Clear(Color.FromArgb(128, 30, 90, 160));
            source.Save(path, ImageFormat.Png);
        }
        using (Bitmap preview = PhoenixConfig.TryLoadRasterPreview(path, 640))
        {
            Check(preview != null && preview.Width == 640 && preview.Height == 320, "Aperçu limité aux dimensions demandées");
            Check(preview.GetPixel(100, 100).A > 100, "Transparence conservée");
        }
        using (Bitmap zoom = PhoenixConfig.TryLoadRasterPreview(path, 3200))
            Check(zoom != null && zoom.Width == 2400 && zoom.Height == 1200, "Détails disponibles au zoom");
        using (Bitmap codec = WindowsRasterDecoder.TryLoad(path, 800))
            Check(codec != null && codec.Width == 800 && codec.Height == 400, "Redimensionnement du codec Windows");
        return 0;
    }
}
