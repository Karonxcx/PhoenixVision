using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using PhoenixVision;

internal static class ThumbnailTests
{
    [DllImport("shlwapi.dll")]
    private static extern IntPtr SHCreateMemStream(byte[] data, uint length);
    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);
    private static int failures;

    private static void Check(bool ok, string name)
    {
        Console.WriteLine((ok ? "OK   " : "FAIL ") + name);
        if (!ok) failures++;
    }

    private static byte[] BinaryAi()
    {
        using (Bitmap image = new Bitmap(80, 60))
        using (MemoryStream tiff = new MemoryStream())
        using (MemoryStream result = new MemoryStream())
        {
            using (Graphics g = Graphics.FromImage(image)) g.Clear(Color.Lime);
            image.Save(tiff, ImageFormat.Tiff);
            using (BinaryWriter writer = new BinaryWriter(result, System.Text.Encoding.UTF8, true))
            {
                writer.Write(new byte[] { 0xC5, 0xD0, 0xD3, 0xC6 });
                writer.Write((uint)30); writer.Write((uint)0);
                writer.Write((uint)0); writer.Write((uint)0);
                writer.Write((uint)30); writer.Write((uint)tiff.Length);
                writer.Write((ushort)0); writer.Write(tiff.ToArray());
            }
            return result.ToArray();
        }
    }


    private static byte[] MakeDimensionBytes()
    {
        using (MemoryStream ms = new MemoryStream())
        {
            using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            using (Stream s = zip.CreateEntry("preview.png").Open())
            using (Bitmap bmp = new Bitmap(96, 96))
            {
                using (Graphics g = Graphics.FromImage(bmp)) g.Clear(Color.Orange);
                bmp.Save(s, ImageFormat.Png);
            }
            return ms.ToArray();
        }
    }

    private static byte[] MakeWordBytes()
    {
        using (MemoryStream ms = new MemoryStream())
        {
            using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                using (Stream s = zip.CreateEntry("word/document.xml").Open())
                using (StreamWriter w = new StreamWriter(s, new System.Text.UTF8Encoding(false)))
                    w.Write("<w:document xmlns:w='http://schemas.openxmlformats.org/wordprocessingml/2006/main'><w:body><w:p><w:r><w:t>Test Word</w:t></w:r></w:p></w:body></w:document>");
                using (Stream s = zip.CreateEntry("docProps/thumbnail.png").Open())
                using (Bitmap bmp = new Bitmap(96, 120))
                {
                    using (Graphics g = Graphics.FromImage(bmp)) g.Clear(Color.DodgerBlue);
                    bmp.Save(s, ImageFormat.Png);
                }
            }
            return ms.ToArray();
        }
    }

    [STAThread]
    private static int Main()
    {
        try
        {
            PhoenixThumbProvider provider = new PhoenixThumbProvider();
            IntPtr unknown = Marshal.GetIUnknownForObject(provider), iface = IntPtr.Zero;
            try
            {
                Guid id = typeof(IInitializeWithStream).GUID;
                Check(Marshal.QueryInterface(unknown, ref id, out iface) == 0 && iface != IntPtr.Zero, "Interface de flux COM");
            }
            finally { if (iface != IntPtr.Zero) Marshal.Release(iface); Marshal.Release(unknown); }

            byte[] pdf = PdfTests.MakePdf();
            IntPtr native = SHCreateMemStream(pdf, (uint)pdf.Length);
            if (native == IntPtr.Zero) throw new Exception("Flux de test indisponible.");
            IStream stream = (IStream)Marshal.GetObjectForIUnknown(native);
            Marshal.Release(native);
            try
            {
                Check(provider.Initialize(stream, 0) == 0, "Initialisation vignette PDF");
                for (int i = 0; i < 2; i++)
                {
                    IntPtr bitmap;
                    uint alpha;
                    int hr = provider.GetThumbnail(256, out bitmap, out alpha);
                    try
                    {
                        bool red = false;
                        if (hr == 0 && bitmap != IntPtr.Zero)
                            using (Bitmap image = Image.FromHbitmap(bitmap))
                            {
                                Color c = image.GetPixel(image.Width / 2, image.Height / 2);
                                red = c.R > 230 && c.B < 30 && image.Width <= 256 && image.Height <= 256;
                            }
                        Check(red && alpha == 2, i == 0 ? "Vignette PDF depuis IStream" : "Lecture répétée du flux");
                    }
                    finally { if (bitmap != IntPtr.Zero) DeleteObject(bitmap); }
                }
            }
            finally { Marshal.ReleaseComObject(stream); }
            byte[] ai = BinaryAi();
            native = SHCreateMemStream(ai, (uint)ai.Length);
            if (native == IntPtr.Zero) throw new Exception("Flux AI indisponible.");
            stream = (IStream)Marshal.GetObjectForIUnknown(native);
            Marshal.Release(native);
            try
            {
                provider = new PhoenixThumbProvider();
                provider.Initialize(stream, 0);
                IntPtr bitmap;
                uint alpha;
                int hr = provider.GetThumbnail(128, out bitmap, out alpha);
                try
                {
                    bool green = false;
                    if (hr == 0 && bitmap != IntPtr.Zero)
                        using (Bitmap image = Image.FromHbitmap(bitmap))
                        {
                            Color c = image.GetPixel(image.Width / 2, image.Height / 2);
                            green = c.G > 230 && c.R < 30;
                        }
                    Check(green, "Vignette AI avec aperçu TIFF depuis IStream");
                }
                finally { if (bitmap != IntPtr.Zero) DeleteObject(bitmap); }
            }
            finally { Marshal.ReleaseComObject(stream); }

            // Test Dimension (.dn) direct IStream
            byte[] dnData = MakeDimensionBytes();
            native = SHCreateMemStream(dnData, (uint)dnData.Length);
            stream = (IStream)Marshal.GetObjectForIUnknown(native);
            Marshal.Release(native);
            try
            {
                provider = new PhoenixThumbProvider();
                provider.Initialize(stream, 0);
                IntPtr bitmap; uint alpha;
                int hr = provider.GetThumbnail(128, out bitmap, out alpha);
                try
                {
                    bool orange = false;
                    if (hr == 0 && bitmap != IntPtr.Zero)
                        using (Bitmap img = Image.FromHbitmap(bitmap))
                        {
                            Color c = img.GetPixel(img.Width / 2, img.Height / 2);
                            orange = c.R > 220 && c.G > 120 && c.B < 40;
                        }
                    Check(orange, "Vignette Dimension (.dn) depuis IStream");
                }
                finally { if (bitmap != IntPtr.Zero) DeleteObject(bitmap); }
            }
            finally { Marshal.ReleaseComObject(stream); }

            // Test Word (.docx) direct IStream (disambiguation ZIP vs Dimension)
            byte[] docxData = MakeWordBytes();
            native = SHCreateMemStream(docxData, (uint)docxData.Length);
            stream = (IStream)Marshal.GetObjectForIUnknown(native);
            Marshal.Release(native);
            try
            {
                provider = new PhoenixThumbProvider();
                provider.Initialize(stream, 0);
                IntPtr bitmap; uint alpha;
                int hr = provider.GetThumbnail(128, out bitmap, out alpha);
                try
                {
                    bool blue = false;
                    if (hr == 0 && bitmap != IntPtr.Zero)
                        using (Bitmap img = Image.FromHbitmap(bitmap))
                        {
                            Color c = img.GetPixel(img.Width / 2, img.Height / 2);
                            blue = c.B > 200 && c.R < 80;
                        }
                    Check(blue, "Vignette Word (.docx) depuis IStream");
                }
                finally { if (bitmap != IntPtr.Zero) DeleteObject(bitmap); }
            }
            finally { Marshal.ReleaseComObject(stream); }
        }
        catch (Exception ex) { Console.WriteLine("FAIL " + ex); failures++; }
        return failures == 0 ? 0 : 1;
    }
}
