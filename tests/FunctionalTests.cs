using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using PhoenixVision;

internal static class FunctionalTests
{
    private static int failures;

    private static void Check(bool condition, string name)
    {
        Console.WriteLine((condition ? "OK   " : "FAIL ") + name);
        if (!condition) failures++;
    }

    private static void WriteBigEndianUInt16(BinaryWriter bw, ushort v)
    {
        bw.Write((byte)((v >> 8) & 0xFF));
        bw.Write((byte)(v & 0xFF));
    }

    private static void WriteBigEndianUInt32(BinaryWriter bw, uint v)
    {
        bw.Write((byte)((v >> 24) & 0xFF));
        bw.Write((byte)((v >> 16) & 0xFF));
        bw.Write((byte)((v >> 8) & 0xFF));
        bw.Write((byte)(v & 0xFF));
    }

    // Genere un fichier PSD 8BPS valide (3 canaux RVB, compression RLE PackBits) pour tester le decodeur natif
    private static void CreateSampleRlePsd(string path)
    {
        using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            bw.Write(Encoding.ASCII.GetBytes("8BPS"));
            WriteBigEndianUInt16(bw, 1); // version 1
            bw.Write(new byte[6]);         // reserved
            WriteBigEndianUInt16(bw, 3); // 3 channels (RGB)
            WriteBigEndianUInt32(bw, 2); // height = 2
            WriteBigEndianUInt32(bw, 4); // width = 4
            WriteBigEndianUInt16(bw, 8); // depth = 8
            WriteBigEndianUInt16(bw, 3); // colorMode = RGB

            WriteBigEndianUInt32(bw, 0); // Color mode data len
            WriteBigEndianUInt32(bw, 0); // Image resources len
            WriteBigEndianUInt32(bw, 0); // Layer & mask len

            WriteBigEndianUInt16(bw, 1); // Compression = 1 (RLE PackBits)
            for (int i = 0; i < 6; i++) WriteBigEndianUInt16(bw, 2);

            byte[] chVals = new byte[] { 229, 9, 20 };
            for (int c = 0; c < 3; c++)
            {
                for (int r = 0; r < 2; r++)
                {
                    bw.Write((byte)0xFD);
                    bw.Write(chVals[c]);
                }
            }
        }
    }

    // Génère des lignes distinctes pour vérifier le saut de lignes à la réduction.
    private static void CreateSamplePsd(string path, bool rle)
    {
        const int width = 128;
        const int height = 128;
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write(Encoding.ASCII.GetBytes("8BPS"));
            WriteBigEndianUInt16(bw, 1);
            bw.Write(new byte[6]);
            WriteBigEndianUInt16(bw, 3);
            WriteBigEndianUInt32(bw, height);
            WriteBigEndianUInt32(bw, width);
            WriteBigEndianUInt16(bw, 8);
            WriteBigEndianUInt16(bw, 3);
            for (int i = 0; i < 3; i++) WriteBigEndianUInt32(bw, 0);
            WriteBigEndianUInt16(bw, (ushort)(rle ? 1 : 0));
            if (rle)
                for (int i = 0; i < 3 * height; i++) WriteBigEndianUInt16(bw, 2);
            for (int c = 0; c < 3; c++)
            {
                for (int y = 0; y < height; y++)
                {
                    byte value = (byte)(y + c * 30);
                    if (rle)
                    {
                        bw.Write((byte)129);
                        bw.Write(value);
                    }
                    else
                        for (int x = 0; x < width; x++) bw.Write(value);
                }
            }
        }
    }
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            var words = new List<OcrWord> {
                new OcrWord(2, new RectangleF(10, 20, 30, 12), "Bonjour"),
                new OcrWord(3, new RectangleF(5, 40, 24, 10), "مرحبا")
            };
            var parsed = PhoenixConfig.ParseOcrWordsFromText(PhoenixConfig.SerializeOcrWords(words), 1);
            Check(parsed.Count == 2 && parsed[1].Text == words[1].Text && parsed[0].Bounds == words[0].Bounds, "OCR round trip");
            Check(PhoenixConfig.ParseOcrWordsFromText("invalid\n", 1).Count == 0, "Invalid OCR data");
            Check(PhoenixConfig.ParseOcrWordsFromText("0\tNaN\t0\t10\t10\tword\n0\t0\t0\t-1\t10\tword", 1).Count == 0, "Invalid OCR bounds");
            var scaled = PhoenixConfig.ParseOcrWordsFromText(PhoenixConfig.SerializeOcrWords(words), 2);
            Check(scaled[0].Bounds == new RectangleF(20, 40, 60, 24), "OCR scale");

            var blocks = new List<TranslationBlock> {
                new TranslationBlock(2, words[0].Bounds, "Bonjour", "Hello", Color.White, Color.Black, false)
            };
            var translated = PhoenixConfig.ParseTranslationBlocks(PhoenixConfig.SerializeTranslationBlocks(blocks));
            Check(translated.Blocks.Count == 1 && translated.FullTranslatedText == "Hello", "Translation round trip");
            Check(NativeWindowsOcrEngine.IsAvailable(), "Moteur OCR WinRT natif disponible (0 PowerShell)");
            Check(PhoenixConfig.ParseTranslationBlocks("invalid\n").Blocks.Count == 0, "Invalid translation data");

            using (var canvas = new ZoomCanvas())
            {
                canvas.Image = new Bitmap(100, 80);
                canvas.SetOcrWords(words);
                canvas.SetTranslationBlocks(blocks, true);
                canvas.ReplaceImagePreservingView(new Bitmap(200, 160));
                Check(canvas.GetOcrWordsCopy()[0].Bounds == new RectangleF(20, 40, 60, 24), "Resolution change preserves OCR coordinates");
                var field = typeof(ZoomCanvas).GetField("_translationBlocks", BindingFlags.Instance | BindingFlags.NonPublic);
                var currentBlocks = (List<TranslationBlock>)field.GetValue(canvas);
                Check(currentBlocks[0].Bounds == new RectangleF(20, 40, 60, 24), "Resolution change preserves translation coordinates");
                canvas.Rotate90();
                Check(canvas.Image.Width == 160 && canvas.Image.Height == 200 && canvas.WordCount == 0 &&
                    canvas.TranslationBlockCount == 0, "Rotation clears obsolete overlays");

                canvas.Size = new Size(400, 300);
                var fitField = typeof(ZoomCanvas).GetField("_fitToWindow", BindingFlags.Instance | BindingFlags.NonPublic);
                var panField = typeof(ZoomCanvas).GetField("_pan", BindingFlags.Instance | BindingFlags.NonPublic);
                var wheelMethod = typeof(ZoomCanvas).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic);
                var downMethod = typeof(ZoomCanvas).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic);
                var moveMethod = typeof(ZoomCanvas).GetMethod("OnMouseMove", BindingFlags.Instance | BindingFlags.NonPublic);

                canvas.ZoomEnabled = false;
                canvas.SetActualSize100();
                wheelMethod.Invoke(canvas, new object[] { new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.None, 0, 200, 150, 120) });
                downMethod.Invoke(canvas, new object[] { new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left, 1, 100, 100, 0) });
                moveMethod.Invoke(canvas, new object[] { new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left, 0, 180, 160, 0) });
                PointF panDisabled = (PointF)panField.GetValue(canvas);
                Check((bool)fitField.GetValue(canvas) && panDisabled.X == 0f && panDisabled.Y == 0f,
                    "Zoom and pan stay disabled when ZoomEnabled is false");

                canvas.ZoomEnabled = true;
                wheelMethod.Invoke(canvas, new object[] { new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.None, 0, 200, 150, 120) });
                Check(!(bool)fitField.GetValue(canvas) && canvas.DisplayZoomPercent > 100,
                    "Mouse wheel zooms when ZoomEnabled is true");
                canvas.ZoomEnabled = false;
                Check((bool)fitField.GetValue(canvas), "Disabling zoom resets canvas to fit");

                canvas.Image.Dispose();
                canvas.Image = null;
            }

            if (args.Length == 1)
            {
                Directory.CreateDirectory(args[0]);
                QuickViewTests.Run(Check, args[0]);
                PdfTests.Run(Check, args[0]);
                string pngPath = Path.Combine(args[0], "raster-test.png");
                string psdPath = Path.Combine(args[0], "native-rle.psd");
                string svgPath = Path.Combine(args[0], "native-vector.svg");
                try
                {
                    using (var image = new Bitmap(31, 19)) image.Save(pngPath, ImageFormat.Png);
                    using (var preview = PhoenixConfig.TryLoadRasterPreview(pngPath))
                        Check(preview != null && preview.Width == 31 && preview.Height == 19, "Native raster preview");
                    using (var preview = WindowsRasterDecoder.TryLoad(pngPath))
                        Check(preview != null && preview.Width == 31 && preview.Height == 19, "Codec image Windows");

                    CreateSampleRlePsd(psdPath);
                    using (var psdBmp = NativeGraphicDecoders.TryDecodePsdComposite(psdPath, 256))
                    {
                        Color px = (psdBmp != null) ? psdBmp.GetPixel(1, 1) : Color.Empty;
                        Check(psdBmp != null && psdBmp.Width == 4 && psdBmp.Height == 2 && px.R == 229 && px.G == 9 && px.B == 20,
                            "Native C# PSD RLE composite decoder");
                    }

                    foreach (bool rle in new bool[] { false, true })
                    {
                        CreateSamplePsd(psdPath, rle);
                        using (var reduced = NativeGraphicDecoders.TryDecodePsdComposite(psdPath, 64))
                        {
                            Color px = reduced == null ? Color.Empty : reduced.GetPixel(31, 31);
                            Check(reduced != null && reduced.Width == 64 && reduced.Height == 64 &&
                                px.R == 62 && px.G == 92 && px.B == 122,
                                rle ? "PSD RLE reduced rows" : "PSD raw reduced rows");
                        }
                        byte[] data = File.ReadAllBytes(psdPath);
                        Array.Resize(ref data, data.Length - 1);
                        File.WriteAllBytes(psdPath, data);
                        using (var invalid = NativeGraphicDecoders.TryDecodePsdComposite(psdPath, 64))
                            Check(invalid == null, rle ? "Truncated PSD RLE" : "Truncated PSD raw");
                    }
                    File.WriteAllText(svgPath, "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 100\"><rect x=\"0\" y=\"0\" width=\"100\" height=\"100\" fill=\"#e50914\"/></svg>");
                    using (var svgBmp = NativeGraphicDecoders.TryRenderSvgNative(svgPath, 128))
                    {
                        Color px = (svgBmp != null) ? svgBmp.GetPixel(64, 64) : Color.Empty;
                        Check(svgBmp != null && svgBmp.Width == 128 && px.R == 229 && px.G == 9 && px.B == 20,
                            "Native C# SVG vector renderer");
                    }
                }
                finally
                {
                    if (File.Exists(pngPath)) File.Delete(pngPath);
                    if (File.Exists(psdPath)) File.Delete(psdPath);
                    if (File.Exists(svgPath)) File.Delete(svgPath);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL " + ex.Message);
            failures++;
        }
        return failures == 0 ? 0 : 1;
    }
}
