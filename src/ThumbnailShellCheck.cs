using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace PhoenixVision
{
    internal static class ThumbnailShellCheck
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Size
        {
            public int Width, Height;
            public Size(int width, int height) { Width = width; Height = height; }
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IImageFactory
        {
            [PreserveSig] int GetImage(Size size, uint flags, out IntPtr bitmap);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr bind, ref Guid iid, out IImageFactory factory);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);

        private static void WriteAscii(Stream stream, string text)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }

        private static byte[] MakePdf()
        {
            string paint = "1 0 0 rg 0 0 300 400 re f";
            string[] objects = {
                "<< /Type /Catalog /Pages 2 0 R >>",
                "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 400] /Resources << >> /Contents 4 0 R >>",
                "<< /Length " + paint.Length + " >>\nstream\n" + paint + "\nendstream"
            };
            using (MemoryStream stream = new MemoryStream())
            {
                List<long> offsets = new List<long>();
                WriteAscii(stream, "%PDF-1.4\n");
                foreach (string item in objects)
                {
                    offsets.Add(stream.Position);
                    WriteAscii(stream, offsets.Count + " 0 obj\n" + item + "\nendobj\n");
                }
                long xref = stream.Position;
                WriteAscii(stream, "xref\n0 5\n0000000000 65535 f \n");
                foreach (long offset in offsets) WriteAscii(stream, offset.ToString("D10") + " 00000 n \n");
                WriteAscii(stream, "trailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
                return stream.ToArray();
            }
        }

        private static void WriteRedPsd(string path)
        {
            using (FileStream fs = File.Create(path))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write(Encoding.ASCII.GetBytes("8BPS"));
                bw.Write(new byte[] { 0, 1 });
                bw.Write(new byte[6]);
                bw.Write(new byte[] { 0, 3 });
                bw.Write(new byte[] { 0, 0, 0, 64 });
                bw.Write(new byte[] { 0, 0, 0, 64 });
                bw.Write(new byte[] { 0, 8 });
                bw.Write(new byte[] { 0, 3 });
                for (int i = 0; i < 3; i++) bw.Write(0u);
                bw.Write(new byte[] { 0, 1 });
                for (int i = 0; i < 3 * 64; i++) bw.Write(new byte[] { 0, 2 });
                byte[] ch = new byte[] { 235, 10, 15 };
                for (int c = 0; c < 3; c++)
                    for (int y = 0; y < 64; y++) { bw.Write((byte)193); bw.Write(ch[c]); }
            }
        }

        private static void WriteRedDimension(string path)
        {
            using (ZipArchive zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create))
            using (Stream s = zip.CreateEntry("preview.png").Open())
            using (Bitmap bmp = new Bitmap(128, 128))
            {
                using (Graphics g = Graphics.FromImage(bmp)) g.Clear(Color.FromArgb(235, 15, 20));
                bmp.Save(s, ImageFormat.Png);
            }
        }

        private static void WriteRedWord(string path)
        {
            using (ZipArchive zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create))
            {
                using (Stream s = zip.CreateEntry("word/document.xml").Open())
                using (StreamWriter w = new StreamWriter(s, new UTF8Encoding(false)))
                    w.Write("<w:document xmlns:w='http://schemas.openxmlformats.org/wordprocessingml/2006/main'><w:body><w:p><w:r><w:t>Phoenix Vision</w:t></w:r></w:p></w:body></w:document>");
                using (Stream s = zip.CreateEntry("docProps/thumbnail.png").Open())
                using (Bitmap bmp = new Bitmap(128, 160))
                {
                    using (Graphics g = Graphics.FromImage(bmp)) g.Clear(Color.FromArgb(235, 15, 20));
                    bmp.Save(s, ImageFormat.Png);
                }
            }
        }

        private static bool Check(string path, StringBuilder report)
        {
            IImageFactory factory = null;
            IntPtr bitmap = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IImageFactory).GUID;
                int hr = SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factory);
                if (hr >= 0) hr = factory.GetImage(new Size(256, 256), 0x8 | 0x1, out bitmap);
                bool red = false;
                if (hr >= 0 && bitmap != IntPtr.Zero)
                {
                    using (Bitmap image = Image.FromHbitmap(bitmap))
                    {
                        Color c = image.GetPixel(image.Width / 2, image.Height / 2);
                        red = c.R > 190 && c.G < 90 && c.B < 90;
                    }
                }
                report.AppendLine(Path.GetExtension(path).ToUpperInvariant().PadRight(6) + " : " + (red ? "OK (vignette reçue)" : "ÉCHEC (absente ou inattendue)") +
                    "  [0x" + hr.ToString("X8") + "]");
                return red;
            }
            catch (Exception ex)
            {
                report.AppendLine(Path.GetExtension(path) + " : " + ex.Message);
                return false;
            }
            finally
            {
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                if (factory != null) Marshal.ReleaseComObject(factory);
            }
        }

        public static bool Run(out string details)
        {
            StringBuilder report = new StringBuilder();
            string folder = Path.Combine(Path.GetTempPath(), "PhoenixVisionTest_" + Guid.NewGuid().ToString("N"));
            string pdf = Path.Combine(folder, "controle.pdf");
            string ai = Path.Combine(folder, "controle.ai");
            string psd = Path.Combine(folder, "controle.psd");
            string dn = Path.Combine(folder, "controle.dn");
            string docx = Path.Combine(folder, "controle.docx");
            bool ok = false;
            try
            {
                Directory.CreateDirectory(folder);
                byte[] data = MakePdf();
                File.WriteAllBytes(pdf, data);
                File.WriteAllBytes(ai, data);
                WriteRedPsd(psd);
                WriteRedDimension(dn);
                WriteRedWord(docx);

                bool pdfOk = Check(pdf, report);
                bool aiOk = Check(ai, report);
                bool psdOk = Check(psd, report);
                bool dnOk = Check(dn, report);
                bool docxOk = Check(docx, report);
                ok = pdfOk && aiOk && psdOk && dnOk && docxOk;
            }
            catch (Exception ex) { report.AppendLine(ex.Message); }
            finally
            {
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch { }
            }
            details = report.ToString().TrimEnd();
            return ok;
        }
    }
}
