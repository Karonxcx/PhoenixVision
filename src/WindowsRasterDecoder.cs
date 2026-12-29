using System;
using System.Collections;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace PhoenixVision
{
    // Repli sur les codecs d'images installés dans Windows, notamment WebP.
    public static class WindowsRasterDecoder
    {
        // Le canevas conserve seulement les pixels utiles à l’affichage.
        public static Bitmap ResizePreview(Image source, int maxBox)
        {
            if (maxBox <= 0 || Math.Max(source.Width, source.Height) <= maxBox) return new Bitmap(source);
            float scale = (float)maxBox / Math.Max(source.Width, source.Height);
            int width = Math.Max(1, (int)Math.Round(source.Width * scale));
            int height = Math.Max(1, (int)Math.Round(source.Height * scale));
            Bitmap result = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(result))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    using (ImageAttributes attributes = new ImageAttributes())
                    {
                        attributes.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(source, new Rectangle(0, 0, width, height), 0, 0,
                            source.Width, source.Height, GraphicsUnit.Pixel, attributes);
                    }
                }
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        public static Bitmap TryLoad(string path)
        {
            return TryLoad(path, 0);
        }
        public static Bitmap TryLoad(string path, int maxBox)
        {
            try
            {
                Assembly presentation = Assembly.Load("PresentationCore, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
                Type decoderType = presentation.GetType("System.Windows.Media.Imaging.BitmapDecoder", true);
                Type createType = presentation.GetType("System.Windows.Media.Imaging.BitmapCreateOptions", true);
                Type cacheType = presentation.GetType("System.Windows.Media.Imaging.BitmapCacheOption", true);
                Type encoderType = presentation.GetType("System.Windows.Media.Imaging.PngBitmapEncoder", true);
                MethodInfo create = decoderType.GetMethod("Create", new Type[] { typeof(Stream), createType, cacheType });
                using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    object decoder = create.Invoke(null, new object[] { file, Enum.ToObject(createType, 0), Enum.ToObject(cacheType, 0) });
                    IList frames = (IList)decoderType.GetProperty("Frames").GetValue(decoder, null);
                    if (frames.Count == 0) return null;
                    object frame = frames[0];
                    int width = (int)frame.GetType().GetProperty("PixelWidth").GetValue(frame, null);
                    int height = (int)frame.GetType().GetProperty("PixelHeight").GetValue(frame, null);
                    if (width <= 0 || height <= 0 || (long)width * height > (maxBox > 0 ? 250000000L : 40000000L)) return null;
                    if (maxBox > 0 && Math.Max(width, height) > maxBox)
                    {
                        double scale = (double)maxBox / Math.Max(width, height);
                        Type transformType = presentation.GetType("System.Windows.Media.ScaleTransform", true);
                        Type resizedType = presentation.GetType("System.Windows.Media.Imaging.TransformedBitmap", true);
                        object transform = Activator.CreateInstance(transformType, new object[] { scale, scale });
                        object resized = Activator.CreateInstance(resizedType, new object[] { frame, transform });
                        Type sourceType = presentation.GetType("System.Windows.Media.Imaging.BitmapSource", true);
                        Type bitmapFrameType = presentation.GetType("System.Windows.Media.Imaging.BitmapFrame", true);
                        frame = bitmapFrameType.GetMethod("Create", new Type[] { sourceType }).Invoke(null, new object[] { resized });
                    }
                    object encoder = Activator.CreateInstance(encoderType);
                    IList outputFrames = (IList)encoderType.GetProperty("Frames").GetValue(encoder, null);
                    outputFrames.Add(frame);
                    using (MemoryStream png = new MemoryStream())
                    {
                        encoderType.GetMethod("Save", new Type[] { typeof(Stream) }).Invoke(encoder, new object[] { png });
                        png.Position = 0;
                        using (Image image = Image.FromStream(png)) return new Bitmap(image);
                    }
                }
            }
            catch (Exception) { return null; }
        }
    }
}
