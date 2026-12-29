using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using PhoenixVision;

internal static class PdfTests
{
    private static void WriteAscii(Stream stream, string text)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }

    public static byte[] MakePdf()
    {
        string red = "1 0 0 rg 0 0 300 400 re f";
        string blue = "0 0 1 rg 0 0 300 400 re f";
        string[] objects = {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R 5 0 R] /Count 2 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 400] /Resources << >> /Contents 4 0 R >>",
            "<< /Length " + red.Length + " >>\nstream\n" + red + "\nendstream",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 400] /Resources << >> /Contents 6 0 R >>",
            "<< /Length " + blue.Length + " >>\nstream\n" + blue + "\nendstream"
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
            WriteAscii(stream, "xref\n0 7\n0000000000 65535 f \n");
            foreach (long offset in offsets) WriteAscii(stream, offset.ToString("D10") + " 00000 n \n");
            WriteAscii(stream, "trailer\n<< /Size 7 /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
            return stream.ToArray();
        }
    }

    private static void MakeBinaryAi(string path)
    {
        using (MemoryStream imageBytes = new MemoryStream())
        using (Bitmap image = new Bitmap(80, 60))
        {
            using (Graphics g = Graphics.FromImage(image)) g.Clear(Color.Lime);
            image.Save(imageBytes, ImageFormat.Tiff);
            using (BinaryWriter writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(new byte[] { 0xC5, 0xD0, 0xD3, 0xC6 });
                writer.Write((uint)30); writer.Write((uint)0);
                writer.Write((uint)0); writer.Write((uint)0);
                writer.Write((uint)30); writer.Write((uint)imageBytes.Length);
                writer.Write((ushort)0);
                writer.Write(imageBytes.ToArray());
            }
        }
    }

    public static void Run(Action<bool, string> check, string root)
    {
        string dir = Path.Combine(root, "pdf");
        Directory.CreateDirectory(dir);
        try
        {
            byte[] pdf = MakePdf();
            string pdfPath = Path.Combine(dir, "document (2 pages).pdf");
            string aiPath = Path.Combine(dir, "illustration.ai");
            string prefixed = Path.Combine(dir, "prefixe.ai");
            string binary = Path.Combine(dir, "ancien.ai");
            string broken = Path.Combine(dir, "incomplet.pdf");
            File.WriteAllBytes(pdfPath, pdf);
            File.WriteAllBytes(aiPath, pdf);
            using (FileStream stream = File.Create(prefixed))
            {
                WriteAscii(stream, "AI preview prefix\n");
                stream.Write(pdf, 0, pdf.Length);
            }
            File.WriteAllText(broken, "%PDF-1.4\n");
            MakeBinaryAi(binary);
            check(NativeWindowsPdfEngine.IsAvailable(), "Moteur PDF Windows disponible");
            check(PhoenixConfig.GetPdfPageCount(pdfPath) == 2, "PDF nombre de pages");
            check(PhoenixConfig.GetPdfPageCount(aiPath) == 2, "AI compatible PDF multipage");
            using (Bitmap first = PhoenixConfig.RenderAnyDocumentAutonomous(pdfPath, 1, 800, false, 12000))
            {
                Color c = first == null ? Color.Empty : first.GetPixel(first.Width / 2, first.Height / 2);
                check(first != null && first.Width <= 800 && first.Height <= 800 && c.R > 240 && c.B < 20, "Rendu PDF première page");
            }
            using (Bitmap second = PhoenixConfig.RenderAnyDocumentAutonomous(aiPath, 2, 800, false, 12000))
            {
                Color c = second == null ? Color.Empty : second.GetPixel(second.Width / 2, second.Height / 2);
                check(second != null && c.B > 240 && c.R < 20, "Rendu AI deuxième page");
            }
            using (Bitmap image = NativeWindowsPdfEngine.RenderPageToBitmap(prefixed, 1, 800, 12000))
                check(image != null && NativeWindowsPdfEngine.GetPageCount(prefixed) == 2, "PDF avec préfixe AI");
            using (Bitmap image = PhoenixConfig.RenderAnyDocumentAutonomous(binary, 1, 800, false, 12000))
            {
                Color c = image == null ? Color.Empty : image.GetPixel(image.Width / 2, image.Height / 2);
                check(image != null && c.G > 240 && c.R < 20, "Aperçu TIFF intégré AI");
            }
            using (Bitmap image = NativeWindowsPdfEngine.RenderPageToBitmap(broken, 1, 800, 3000))
                check(image == null && !NativeWindowsPdfEngine.HasPdfContent(binary), "PDF incomplet et AI sans PDF");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
