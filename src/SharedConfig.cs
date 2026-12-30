using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

namespace PhoenixVision
{
    public class OcrWord
    {
        public int LineIndex;
        public RectangleF Bounds;
        public string Text;

        public OcrWord(int lineIndex, RectangleF bounds, string text)
        {
            LineIndex = lineIndex;
            Bounds = bounds;
            Text = text;
        }
    }

    public class OcrScanResult
    {
        public List<OcrWord> Words;
        public string FallbackPlainText;
        public string ErrorMessage;

        public OcrScanResult()
        {
            Words = new List<OcrWord>();
            FallbackPlainText = "";
            ErrorMessage = "";
        }
    }

    public class TranslationBlock
    {
        public int LineIndex;
        public RectangleF Bounds;
        public string OriginalText;
        public string TranslatedText;
        public Color BgColor;
        public Color TextColor;
        public bool IsRtl;

        public TranslationBlock(int lineIndex, RectangleF bounds, string originalText, string translatedText, Color bgColor, Color textColor, bool isRtl)
        {
            LineIndex = lineIndex;
            Bounds = bounds;
            OriginalText = originalText;
            TranslatedText = translatedText;
            BgColor = bgColor;
            TextColor = textColor;
            IsRtl = isRtl;
        }
    }

    public class TranslationResult
    {
        public List<TranslationBlock> Blocks;
        public string FullTranslatedText;
        public string ErrorMessage;

        public TranslationResult()
        {
            Blocks = new List<TranslationBlock>();
            FullTranslatedText = "";
            ErrorMessage = "";
        }
    }

    // ---------------------------------------------------------
    // Moteur PDF & Illustrator (.pdf / .ai) 100% Natif Windows (Windows.Data.Pdf)
    // Aucun logiciel externe requis (ni Ghostscript, ni ImageMagick)
    // ---------------------------------------------------------
    // Decodeurs 100% C# Natifs : PSD/PSB Haute Resolution, EPS Preview & SVG
    // ---------------------------------------------------------
    public static class NativeGraphicDecoders
    {
        private static ushort ReadUInt16BE(BinaryReader br)
        {
            byte b1 = br.ReadByte();
            byte b2 = br.ReadByte();
            return (ushort)((b1 << 8) | b2);
        }

        private static uint ReadUInt32BE(BinaryReader br)
        {
            byte b1 = br.ReadByte();
            byte b2 = br.ReadByte();
            byte b3 = br.ReadByte();
            byte b4 = br.ReadByte();
            return ((uint)b1 << 24) | ((uint)b2 << 16) | ((uint)b3 << 8) | b4;
        }

        private static ulong ReadUInt64BE(BinaryReader br)
        {
            ulong hi = ReadUInt32BE(br);
            ulong lo = ReadUInt32BE(br);
            return (hi << 32) | lo;
        }

        // Decodeur natif complet de l'image composite aplatie d'un fichier .psd / .psb
        // Supporte RGB, RGBA, CMYK, CMYKA, Grayscale, Indexed, Bitmap 1-bit, 8-bit, 16-bit, Raw et RLE PackBits
        public static Bitmap TryDecodePsdComposite(string psdPath, int maxBoxPx)
        {
            try
            {
                using (FileStream fs = new FileStream(psdPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (BinaryReader br = new BinaryReader(fs))
                {
                    if (fs.Length < 34) return null;
                    byte[] sig = br.ReadBytes(4);
                    if (sig[0] != '8' || sig[1] != 'B' || sig[2] != 'P' || sig[3] != 'S') return null;

                    ushort version = ReadUInt16BE(br);
                    if (version != 1 && version != 2) return null;

                    fs.Seek(6, SeekOrigin.Current); // Reserved
                    ushort channels = ReadUInt16BE(br);
                    int height = (int)ReadUInt32BE(br);
                    int width = (int)ReadUInt32BE(br);
                    ushort depth = ReadUInt16BE(br);
                    ushort colorMode = ReadUInt16BE(br);

                    if (width <= 0 || height <= 0 || width > 32000 || height > 32000) return null;
                    if (channels == 0 || channels > 56) return null;
                    if (depth != 1 && depth != 8 && depth != 16) return null;

                    // 1. Color Mode Data
                    uint colorLen = ReadUInt32BE(br);
                    byte[] palette = null;
                    if (colorMode == 2 && colorLen >= 768)
                    {
                        palette = br.ReadBytes(768);
                        if (colorLen > 768) fs.Seek(colorLen - 768, SeekOrigin.Current);
                    }
                    else
                    {
                        fs.Seek(colorLen, SeekOrigin.Current);
                    }

                    // 2. Image Resources
                    uint resLen = ReadUInt32BE(br);
                    fs.Seek(resLen, SeekOrigin.Current);

                    // 3. Layer and Mask Information
                    if (version == 1)
                    {
                        uint layerLen = ReadUInt32BE(br);
                        fs.Seek(layerLen, SeekOrigin.Current);
                    }
                    else
                    {
                        ulong layerLen = ReadUInt64BE(br);
                        fs.Seek((long)layerLen, SeekOrigin.Current);
                    }

                    if (fs.Position + 2 > fs.Length) return null;

                    // 4. Image Data (Composite)
                    ushort compression = ReadUInt16BE(br);
                    if (compression != 0 && compression != 1) return null;

                    int box = Math.Max(64, Math.Min(3200, maxBoxPx));
                    int outW = width;
                    int outH = height;
                    if (width > box || height > box)
                    {
                        float sc = Math.Min((float)box / width, (float)box / height);
                        outW = Math.Max(1, (int)Math.Round(width * sc));
                        outH = Math.Max(1, (int)Math.Round(height * sc));
                    }

                    int neededChannels = Math.Min((int)channels, 5);
                    int bytesPerRow = (width * depth + 7) / 8;

                    int[] rowCounts = null;
                    if (compression == 1)
                    {
                        int totalRows = channels * height;
                        rowCounts = new int[totalRows];
                        if (version == 1)
                        {
                            byte[] cntBytes = br.ReadBytes(totalRows * 2);
                            if (cntBytes.Length < totalRows * 2) return null;
                            for (int i = 0; i < totalRows; i++)
                                rowCounts[i] = (cntBytes[i * 2] << 8) | cntBytes[i * 2 + 1];
                        }
                        else
                        {
                            byte[] cntBytes = br.ReadBytes(totalRows * 4);
                            if (cntBytes.Length < totalRows * 4) return null;
                            for (int i = 0; i < totalRows; i++)
                                rowCounts[i] = (cntBytes[i * 4] << 24) | (cntBytes[i * 4 + 1] << 16) | (cntBytes[i * 4 + 2] << 8) | cntBytes[i * 4 + 3];
                        }
                    }

                    // Table de correspondance Y sortie -> Y source
                    int[] srcYForOutY = new int[outH];
                    for (int oy = 0; oy < outH; oy++)
                        srcYForOutY[oy] = Math.Min(height - 1, (int)((long)oy * height / outH));

                    int[] srcXForOutX = new int[outW];
                    for (int ox = 0; ox < outW; ox++)
                        srcXForOutX[ox] = Math.Min(width - 1, (int)((long)ox * width / outW));

                    byte[][] sampledChannels = new byte[neededChannels][];
                    for (int c = 0; c < neededChannels; c++)
                        sampledChannels[c] = new byte[outW * outH];

                    byte[] rawRow = new byte[bytesPerRow];
                    byte[] compressedRow = new byte[0];
                    for (int c = 0; c < neededChannels; c++)
                    {
                        int nextOutY = 0;
                        long skippedBytes = 0;
                        for (int y = 0; y < height; y++)
                        {
                            int rowLength = compression == 0 ? bytesPerRow : rowCounts[c * height + y];
                            if (rowLength < 0) return null;
                            if (nextOutY >= outH || srcYForOutY[nextOutY] != y)
                            {
                                skippedBytes += rowLength;
                                continue;
                            }

                            // Regrouper les sauts évite un accès disque par ligne ignorée.
                            if (skippedBytes > fs.Length - fs.Position) return null;
                            if (skippedBytes != 0) fs.Seek(skippedBytes, SeekOrigin.Current);
                            skippedBytes = 0;
                            if (rowLength > fs.Length - fs.Position) return null;
                            if (compression == 0)
                            {
                                if (!ReadFully(fs, rawRow, rowLength)) return null;
                            }
                            else
                            {
                                if (rowLength > compressedRow.Length) compressedRow = new byte[rowLength];
                                if (!ReadFully(fs, compressedRow, rowLength) ||
                                    !DecodePackBitsRow(compressedRow, rowLength, rawRow)) return null;
                            }

                            while (nextOutY < outH && srcYForOutY[nextOutY] == y)
                            {
                                int rowOffset = nextOutY * outW;
                                byte[] dstCh = sampledChannels[c];
                                if (depth == 8 && outW == width)
                                {
                                    Buffer.BlockCopy(rawRow, 0, dstCh, rowOffset, outW);
                                }
                                else if (depth == 8)
                                {
                                    for (int ox = 0; ox < outW; ox++)
                                        dstCh[rowOffset + ox] = rawRow[srcXForOutX[ox]];
                                }
                                else if (depth == 16)
                                {
                                    for (int ox = 0; ox < outW; ox++)
                                        dstCh[rowOffset + ox] = rawRow[srcXForOutX[ox] * 2];
                                }
                                else
                                {
                                    for (int ox = 0; ox < outW; ox++)
                                    {
                                        int sx = srcXForOutX[ox];
                                        int bit = (rawRow[sx >> 3] >> (7 - (sx & 7))) & 1;
                                        dstCh[rowOffset + ox] = (bit != 0) ? (byte)0 : (byte)255;
                                    }
                                }
                                nextOutY++;
                            }
                        }
                        if (skippedBytes > fs.Length - fs.Position) return null;
                        if (skippedBytes != 0) fs.Seek(skippedBytes, SeekOrigin.Current);
                    }
                    Bitmap bmp = new Bitmap(outW, outH, PixelFormat.Format32bppArgb);
                    Rectangle rect = new Rectangle(0, 0, outW, outH);
                    BitmapData bmpData = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        byte[] argbLine = new byte[outW * 4];
                        for (int oy = 0; oy < outH; oy++)
                        {
                            int rowOff = oy * outW;
                            for (int ox = 0; ox < outW; ox++)
                            {
                                int pIdx = rowOff + ox;
                                byte r = 255, g = 255, b = 255, a = 255;

                                if (colorMode == 3 && neededChannels >= 3) // RGB / RGBA
                                {
                                    r = sampledChannels[0][pIdx];
                                    g = sampledChannels[1][pIdx];
                                    b = sampledChannels[2][pIdx];
                                    if (neededChannels >= 4) a = sampledChannels[3][pIdx];
                                }
                                else if (colorMode == 4 && neededChannels >= 4) // CMYK / CMYKA (Photoshop inverted)
                                {
                                    int cVal = sampledChannels[0][pIdx];
                                    int mVal = sampledChannels[1][pIdx];
                                    int yVal = sampledChannels[2][pIdx];
                                    int kVal = sampledChannels[3][pIdx];
                                    r = (byte)((cVal * kVal) / 255);
                                    g = (byte)((mVal * kVal) / 255);
                                    b = (byte)((yVal * kVal) / 255);
                                    if (neededChannels >= 5) a = sampledChannels[4][pIdx];
                                }
                                else if (colorMode == 2 && palette != null) // Indexed
                                {
                                    int idx = sampledChannels[0][pIdx];
                                    r = palette[idx];
                                    g = palette[256 + idx];
                                    b = palette[512 + idx];
                                }
                                else // Grayscale / Bitmap / Duotone
                                {
                                    r = g = b = sampledChannels[0][pIdx];
                                    if (neededChannels >= 2) a = sampledChannels[1][pIdx];
                                }

                                // Composer proprement la transparence sur fond blanc
                                if (a < 255)
                                {
                                    r = (byte)((r * a + 255 * (255 - a)) / 255);
                                    g = (byte)((g * a + 255 * (255 - a)) / 255);
                                    b = (byte)((b * a + 255 * (255 - a)) / 255);
                                }

                                int dst = ox * 4;
                                argbLine[dst] = b;
                                argbLine[dst + 1] = g;
                                argbLine[dst + 2] = r;
                                argbLine[dst + 3] = 255;
                            }
                            IntPtr dstPtr = new IntPtr(bmpData.Scan0.ToInt64() + (long)oy * bmpData.Stride);
                            Marshal.Copy(argbLine, 0, dstPtr, argbLine.Length);
                        }
                    }
                    finally
                    {
                        bmp.UnlockBits(bmpData);
                    }
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }

        private static bool ReadFully(Stream stream, byte[] buffer, int length)
        {
            int offset = 0;
            while (offset < length)
            {
                int read = stream.Read(buffer, offset, length - offset);
                if (read == 0) return false;
                offset += read;
            }
            return true;
        }

        private static bool DecodePackBitsRow(byte[] src, int sLen, byte[] dst)
        {
            int si = 0;
            int di = 0;
            while (si < sLen && di < dst.Length)
            {
                sbyte n = (sbyte)src[si++];
                if (n >= 0)
                {
                    int count = n + 1;
                    if (count > sLen - si || count > dst.Length - di) return false;
                    Buffer.BlockCopy(src, si, dst, di, count);
                    si += count;
                    di += count;
                }
                else if (n != -128)
                {
                    int count = 1 - n;
                    if (si >= sLen || count > dst.Length - di) return false;
                    byte val = src[si++];
                    for (int k = 0; k < count; k++) dst[di++] = val;
                }
            }
            return di == dst.Length;
        }
        // Aperçus TIFF ou WMF des fichiers EPS/AI binaires.
        public static Bitmap TryExtractEpsEmbeddedPreview(string epsPath, int maxBoxPx)
        {
            try
            {
                using (FileStream file = new FileStream(epsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    return TryExtractEpsEmbeddedPreview(file, maxBoxPx);
            }
            catch { return null; }
        }

        public static Bitmap TryExtractEpsEmbeddedPreview(Stream fs, int maxBoxPx)
        {
            try
            {
                fs.Position = 0;
                using (BinaryReader br = new BinaryReader(fs, Encoding.UTF8, true))
                {
                    if (fs.Length < 32) return null;
                    byte[] magic = br.ReadBytes(4);
                    // DOS EPS Binary File Header : C5 D0 D3 C6
                    if (magic[0] == 0xC5 && magic[1] == 0xD0 && magic[2] == 0xD3 && magic[3] == 0xC6)
                    {
                        fs.Seek(12, SeekOrigin.Begin);
                        uint wmfOffset = br.ReadUInt32();
                        uint wmfLength = br.ReadUInt32();
                        uint tiffOffset = br.ReadUInt32();
                        uint tiffLength = br.ReadUInt32();
                        uint[] offsets = new uint[] { tiffOffset, wmfOffset };
                        uint[] lengths = new uint[] { tiffLength, wmfLength };
                        for (int i = 0; i < offsets.Length; i++)
                        {
                            if (lengths[i] <= 64 || lengths[i] > 32 * 1024 * 1024 ||
                                offsets[i] < 28 || (long)offsets[i] + lengths[i] > fs.Length) continue;
                            try
                            {
                                fs.Seek(offsets[i], SeekOrigin.Begin);
                                byte[] data = br.ReadBytes((int)lengths[i]);
                                using (MemoryStream ms = new MemoryStream(data))
                                using (Image img = Image.FromStream(ms, false, false))
                                {
                                    if (img.Width <= 0 || img.Height <= 0) continue;
                                    int box = Math.Max(64, Math.Min(3200, maxBoxPx));
                                    float scale = Math.Min(1, (float)box / Math.Max(img.Width, img.Height));
                                    int w = Math.Max(1, (int)Math.Round(img.Width * scale));
                                    int h = Math.Max(1, (int)Math.Round(img.Height * scale));
                                    Bitmap result = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                                    using (Graphics g = Graphics.FromImage(result))
                                    {
                                        g.Clear(Color.White);
                                        g.DrawImage(img, 0, 0, w, h);
                                    }
                                    return result;
                                }
                            }
                            catch (ArgumentException) { }
                            catch (ExternalException) { }
                            catch (OutOfMemoryException) { }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        // Rendu SVG natif C# (GDI+ GraphicsPath) sans ImageMagick
        public static Bitmap TryRenderSvgNative(string svgPath, int maxBoxPx)
        {
            try
            {
                XmlDocument doc = new XmlDocument();
                doc.XmlResolver = null;
                doc.Load(svgPath);
                XmlElement root = doc.DocumentElement;
                if (root == null) return null;

                float vbX = 0f, vbY = 0f, vbW = 512f, vbH = 512f;
                bool hasViewBox = false;
                string vbAttr = root.GetAttribute("viewBox");
                if (!string.IsNullOrEmpty(vbAttr))
                {
                    string[] parts = vbAttr.Split(new char[] { ' ', ',', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 4 &&
                        float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out vbX) &&
                        float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out vbY) &&
                        float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out vbW) &&
                        float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out vbH) &&
                        vbW > 0f && vbH > 0f)
                    {
                        hasViewBox = true;
                    }
                }

                if (!hasViewBox)
                {
                    float wVal = ParseSvgLength(root.GetAttribute("width"), 512f);
                    float hVal = ParseSvgLength(root.GetAttribute("height"), 512f);
                    if (wVal > 0f) vbW = wVal;
                    if (hVal > 0f) vbH = hVal;
                }

                int box = Math.Max(64, Math.Min(2400, maxBoxPx));
                float scale = Math.Min((float)box / vbW, (float)box / vbH);
                int outW = Math.Max(32, (int)Math.Round(vbW * scale));
                int outH = Math.Max(32, (int)Math.Round(vbH * scale));

                Bitmap bmp = new Bitmap(outW, outH, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                    g.ScaleTransform(scale, scale);
                    g.TranslateTransform(-vbX, -vbY);

                    RenderSvgNodeRecursive(g, root, Color.Black, Color.Transparent, 1.0f, 1.0f);
                }
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        private static void RenderSvgNodeRecursive(Graphics g, XmlElement elem, Color inheritedFill, Color inheritedStroke, float inheritedStrokeW, float inheritedOpacity)
        {
            string tag = elem.LocalName.ToLowerInvariant();
            if (tag == "defs" || tag == "style" || tag == "title" || tag == "desc" || tag == "metadata" || tag == "clippath" || tag == "mask")
                return;

            string display = GetSvgStyleOrAttr(elem, "display");
            if (string.Equals(display, "none", StringComparison.OrdinalIgnoreCase)) return;

            Color fill = inheritedFill;
            Color stroke = inheritedStroke;
            float strokeW = inheritedStrokeW;
            float opacity = inheritedOpacity;

            string fillStr = GetSvgStyleOrAttr(elem, "fill");
            if (!string.IsNullOrEmpty(fillStr)) fill = ParseSvgColor(fillStr, inheritedFill);

            string strokeStr = GetSvgStyleOrAttr(elem, "stroke");
            if (!string.IsNullOrEmpty(strokeStr)) stroke = ParseSvgColor(strokeStr, inheritedStroke);

            string swStr = GetSvgStyleOrAttr(elem, "stroke-width");
            if (!string.IsNullOrEmpty(swStr)) strokeW = Math.Max(0.1f, ParseSvgLength(swStr, inheritedStrokeW));

            string opStr = GetSvgStyleOrAttr(elem, "opacity");
            float opParsed;
            if (!string.IsNullOrEmpty(opStr) && float.TryParse(opStr, NumberStyles.Float, CultureInfo.InvariantCulture, out opParsed))
                opacity = Math.Max(0f, Math.Min(1f, opacity * opParsed));

            GraphicsState savedState = g.Save();
            try
            {
                string transform = elem.GetAttribute("transform");
                if (!string.IsNullOrEmpty(transform))
                {
                    ApplySvgTransform(g, transform);
                }

                GraphicsPath path = BuildSvgShapePath(elem, tag);
                if (path != null)
                {
                    using (path)
                    {
                        if (fill.A > 0)
                        {
                            int a = Math.Max(0, Math.Min(255, (int)Math.Round(fill.A * opacity)));
                            using (SolidBrush br = new SolidBrush(Color.FromArgb(a, fill.R, fill.G, fill.B)))
                                g.FillPath(br, path);
                        }
                        if (stroke.A > 0 && strokeW > 0f)
                        {
                            int a = Math.Max(0, Math.Min(255, (int)Math.Round(stroke.A * opacity)));
                            using (Pen pen = new Pen(Color.FromArgb(a, stroke.R, stroke.G, stroke.B), strokeW))
                            {
                                pen.LineJoin = LineJoin.Round;
                                g.DrawPath(pen, path);
                            }
                        }
                    }
                }

                for (int i = 0; i < elem.ChildNodes.Count; i++)
                {
                    XmlElement child = elem.ChildNodes[i] as XmlElement;
                    if (child != null)
                        RenderSvgNodeRecursive(g, child, fill, stroke, strokeW, opacity);
                }
            }
            finally
            {
                g.Restore(savedState);
            }
        }

        private static GraphicsPath BuildSvgShapePath(XmlElement elem, string tag)
        {
            if (tag == "rect")
            {
                float x = ParseSvgLength(elem.GetAttribute("x"), 0f);
                float y = ParseSvgLength(elem.GetAttribute("y"), 0f);
                float w = ParseSvgLength(elem.GetAttribute("width"), 0f);
                float h = ParseSvgLength(elem.GetAttribute("height"), 0f);
                if (w <= 0f || h <= 0f) return null;
                GraphicsPath gp = new GraphicsPath();
                gp.AddRectangle(new RectangleF(x, y, w, h));
                return gp;
            }
            if (tag == "circle")
            {
                float cx = ParseSvgLength(elem.GetAttribute("cx"), 0f);
                float cy = ParseSvgLength(elem.GetAttribute("cy"), 0f);
                float r = ParseSvgLength(elem.GetAttribute("r"), 0f);
                if (r <= 0f) return null;
                GraphicsPath gp = new GraphicsPath();
                gp.AddEllipse(cx - r, cy - r, r * 2f, r * 2f);
                return gp;
            }
            if (tag == "ellipse")
            {
                float cx = ParseSvgLength(elem.GetAttribute("cx"), 0f);
                float cy = ParseSvgLength(elem.GetAttribute("cy"), 0f);
                float rx = ParseSvgLength(elem.GetAttribute("rx"), 0f);
                float ry = ParseSvgLength(elem.GetAttribute("ry"), 0f);
                if (rx <= 0f || ry <= 0f) return null;
                GraphicsPath gp = new GraphicsPath();
                gp.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                return gp;
            }
            if (tag == "line")
            {
                float x1 = ParseSvgLength(elem.GetAttribute("x1"), 0f);
                float y1 = ParseSvgLength(elem.GetAttribute("y1"), 0f);
                float x2 = ParseSvgLength(elem.GetAttribute("x2"), 0f);
                float y2 = ParseSvgLength(elem.GetAttribute("y2"), 0f);
                GraphicsPath gp = new GraphicsPath();
                gp.AddLine(x1, y1, x2, y2);
                return gp;
            }
            if (tag == "polygon" || tag == "polyline")
            {
                string ptsAttr = elem.GetAttribute("points");
                float[] nums = ParseFloatList(ptsAttr);
                if (nums.Length < 4) return null;
                PointF[] pts = new PointF[nums.Length / 2];
                for (int i = 0; i < pts.Length; i++)
                    pts[i] = new PointF(nums[i * 2], nums[i * 2 + 1]);
                GraphicsPath gp = new GraphicsPath();
                if (tag == "polygon") gp.AddPolygon(pts);
                else gp.AddLines(pts);
                return gp;
            }
            if (tag == "path")
            {
                string d = elem.GetAttribute("d");
                if (string.IsNullOrEmpty(d)) return null;
                return ParseSvgPathData(d);
            }
            return null;
        }

        private static GraphicsPath ParseSvgPathData(string d)
        {
            GraphicsPath gp = new GraphicsPath(FillMode.Winding);
            PointF cur = new PointF(0f, 0f);
            PointF startSub = new PointF(0f, 0f);
            PointF lastCtrl = new PointF(0f, 0f);
            char prevCmd = '\0';

            int i = 0;
            int n = d.Length;
            char cmd = '\0';

            while (i < n)
            {
                while (i < n && (char.IsWhiteSpace(d[i]) || d[i] == ',')) i++;
                if (i >= n) break;

                if (char.IsLetter(d[i]))
                {
                    cmd = d[i++];
                }
                else if (cmd == '\0')
                {
                    break;
                }
                else if (cmd == 'M') cmd = 'L';
                else if (cmd == 'm') cmd = 'l';

                bool rel = char.IsLower(cmd);
                char upper = char.ToUpperInvariant(cmd);

                if (upper == 'Z')
                {
                    gp.CloseFigure();
                    cur = startSub;
                    prevCmd = upper;
                    continue;
                }

                if (upper == 'M')
                {
                    float x, y;
                    if (!TryReadSvgNumber(d, ref i, out x) || !TryReadSvgNumber(d, ref i, out y)) break;
                    if (rel) { x += cur.X; y += cur.Y; }
                    gp.StartFigure();
                    cur = new PointF(x, y);
                    startSub = cur;
                    lastCtrl = cur;
                }
                else if (upper == 'L')
                {
                    float x, y;
                    if (!TryReadSvgNumber(d, ref i, out x) || !TryReadSvgNumber(d, ref i, out y)) break;
                    if (rel) { x += cur.X; y += cur.Y; }
                    gp.AddLine(cur, new PointF(x, y));
                    cur = new PointF(x, y);
                    lastCtrl = cur;
                }
                else if (upper == 'H')
                {
                    float x;
                    if (!TryReadSvgNumber(d, ref i, out x)) break;
                    if (rel) x += cur.X;
                    gp.AddLine(cur, new PointF(x, cur.Y));
                    cur = new PointF(x, cur.Y);
                    lastCtrl = cur;
                }
                else if (upper == 'V')
                {
                    float y;
                    if (!TryReadSvgNumber(d, ref i, out y)) break;
                    if (rel) y += cur.Y;
                    gp.AddLine(cur, new PointF(cur.X, y));
                    cur = new PointF(cur.X, y);
                    lastCtrl = cur;
                }
                else if (upper == 'C')
                {
                    float x1, y1, x2, y2, x, y;
                    if (!TryReadSvgNumber(d, ref i, out x1) || !TryReadSvgNumber(d, ref i, out y1) ||
                        !TryReadSvgNumber(d, ref i, out x2) || !TryReadSvgNumber(d, ref i, out y2) ||
                        !TryReadSvgNumber(d, ref i, out x) || !TryReadSvgNumber(d, ref i, out y)) break;
                    if (rel) { x1 += cur.X; y1 += cur.Y; x2 += cur.X; y2 += cur.Y; x += cur.X; y += cur.Y; }
                    gp.AddBezier(cur, new PointF(x1, y1), new PointF(x2, y2), new PointF(x, y));
                    lastCtrl = new PointF(x2, y2);
                    cur = new PointF(x, y);
                }
                else if (upper == 'S')
                {
                    float x2, y2, x, y;
                    if (!TryReadSvgNumber(d, ref i, out x2) || !TryReadSvgNumber(d, ref i, out y2) ||
                        !TryReadSvgNumber(d, ref i, out x) || !TryReadSvgNumber(d, ref i, out y)) break;
                    if (rel) { x2 += cur.X; y2 += cur.Y; x += cur.X; y += cur.Y; }
                    float x1 = (prevCmd == 'C' || prevCmd == 'S') ? (2f * cur.X - lastCtrl.X) : cur.X;
                    float y1 = (prevCmd == 'C' || prevCmd == 'S') ? (2f * cur.Y - lastCtrl.Y) : cur.Y;
                    gp.AddBezier(cur, new PointF(x1, y1), new PointF(x2, y2), new PointF(x, y));
                    lastCtrl = new PointF(x2, y2);
                    cur = new PointF(x, y);
                }
                else if (upper == 'Q')
                {
                    float qx, qy, x, y;
                    if (!TryReadSvgNumber(d, ref i, out qx) || !TryReadSvgNumber(d, ref i, out qy) ||
                        !TryReadSvgNumber(d, ref i, out x) || !TryReadSvgNumber(d, ref i, out y)) break;
                    if (rel) { qx += cur.X; qy += cur.Y; x += cur.X; y += cur.Y; }
                    PointF c1 = new PointF(cur.X + 2f / 3f * (qx - cur.X), cur.Y + 2f / 3f * (qy - cur.Y));
                    PointF c2 = new PointF(x + 2f / 3f * (qx - x), y + 2f / 3f * (qy - y));
                    gp.AddBezier(cur, c1, c2, new PointF(x, y));
                    lastCtrl = new PointF(qx, qy);
                    cur = new PointF(x, y);
                }
                else if (upper == 'A')
                {
                    float rx, ry, rot, largeArc, sweep, x, y;
                    if (!TryReadSvgNumber(d, ref i, out rx) || !TryReadSvgNumber(d, ref i, out ry) ||
                        !TryReadSvgNumber(d, ref i, out rot) || !TryReadSvgNumber(d, ref i, out largeArc) ||
                        !TryReadSvgNumber(d, ref i, out sweep) || !TryReadSvgNumber(d, ref i, out x) ||
                        !TryReadSvgNumber(d, ref i, out y)) break;
                    if (rel) { x += cur.X; y += cur.Y; }
                    gp.AddLine(cur, new PointF(x, y));
                    cur = new PointF(x, y);
                    lastCtrl = cur;
                }
                else
                {
                    break;
                }
                prevCmd = upper;
            }
            return gp;
        }

        private static bool TryReadSvgNumber(string s, ref int idx, out float val)
        {
            val = 0f;
            int n = s.Length;
            while (idx < n && (char.IsWhiteSpace(s[idx]) || s[idx] == ',')) idx++;
            if (idx >= n) return false;

            int start = idx;
            if (s[idx] == '+' || s[idx] == '-') idx++;
            bool hasDot = false;
            bool hasDigits = false;
            while (idx < n)
            {
                char c = s[idx];
                if (char.IsDigit(c)) { hasDigits = true; idx++; }
                else if (c == '.' && !hasDot) { hasDot = true; idx++; }
                else if ((c == 'e' || c == 'E') && hasDigits)
                {
                    idx++;
                    if (idx < n && (s[idx] == '+' || s[idx] == '-')) idx++;
                }
                else break;
            }
            if (!hasDigits) return false;
            return float.TryParse(s.Substring(start, idx - start), NumberStyles.Float, CultureInfo.InvariantCulture, out val);
        }

        private static float[] ParseFloatList(string s)
        {
            List<float> list = new List<float>();
            if (string.IsNullOrEmpty(s)) return list.ToArray();
            int idx = 0;
            float v;
            while (TryReadSvgNumber(s, ref idx, out v)) list.Add(v);
            return list.ToArray();
        }

        private static float ParseSvgLength(string raw, float fallback)
        {
            if (string.IsNullOrEmpty(raw)) return fallback;
            int idx = 0;
            float v;
            if (TryReadSvgNumber(raw, ref idx, out v)) return v;
            return fallback;
        }

        private static string GetSvgStyleOrAttr(XmlElement elem, string name)
        {
            string style = elem.GetAttribute("style");
            if (!string.IsNullOrEmpty(style))
            {
                string[] parts = style.Split(';');
                for (int i = 0; i < parts.Length; i++)
                {
                    int colon = parts[i].IndexOf(':');
                    if (colon > 0)
                    {
                        string k = parts[i].Substring(0, colon).Trim();
                        if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase))
                            return parts[i].Substring(colon + 1).Trim();
                    }
                }
            }
            return elem.GetAttribute(name);
        }

        private static Color ParseSvgColor(string raw, Color fallback)
        {
            if (string.IsNullOrEmpty(raw)) return fallback;
            string s = raw.Trim().ToLowerInvariant();
            if (s == "none" || s == "transparent") return Color.Transparent;
            if (s.StartsWith("url(")) return fallback;

            if (s.StartsWith("#"))
            {
                string hex = s.Substring(1);
                if (hex.Length == 3)
                {
                    int r = Convert.ToInt32(new string(hex[0], 2), 16);
                    int g = Convert.ToInt32(new string(hex[1], 2), 16);
                    int b = Convert.ToInt32(new string(hex[2], 2), 16);
                    return Color.FromArgb(255, r, g, b);
                }
                if (hex.Length == 6)
                {
                    int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                    int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                    int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                    return Color.FromArgb(255, r, g, b);
                }
                if (hex.Length == 8)
                {
                    int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                    int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                    int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                    int a = Convert.ToInt32(hex.Substring(6, 2), 16);
                    return Color.FromArgb(a, r, g, b);
                }
            }
            if (s.StartsWith("rgb(") && s.EndsWith(")"))
            {
                float[] nums = ParseFloatList(s.Substring(4, s.Length - 5));
                if (nums.Length >= 3)
                {
                    return Color.FromArgb(255,
                        Math.Max(0, Math.Min(255, (int)nums[0])),
                        Math.Max(0, Math.Min(255, (int)nums[1])),
                        Math.Max(0, Math.Min(255, (int)nums[2])));
                }
            }
            try
            {
                Color named = Color.FromName(s);
                if (named.A > 0) return named;
            }
            catch { }
            return fallback;
        }

        private static void ApplySvgTransform(Graphics g, string tf)
        {
            int pos = 0;
            while (pos < tf.Length)
            {
                int open = tf.IndexOf('(', pos);
                if (open < 0) break;
                int close = tf.IndexOf(')', open + 1);
                if (close < 0) break;

                string op = tf.Substring(pos, open - pos).Trim().ToLowerInvariant();
                float[] args = ParseFloatList(tf.Substring(open + 1, close - open - 1));
                if (op.EndsWith("translate") && args.Length >= 1)
                {
                    g.TranslateTransform(args[0], args.Length >= 2 ? args[1] : 0f);
                }
                else if (op.EndsWith("scale") && args.Length >= 1)
                {
                    g.ScaleTransform(args[0], args.Length >= 2 ? args[1] : args[0]);
                }
                else if (op.EndsWith("rotate") && args.Length >= 1)
                {
                    if (args.Length >= 3)
                    {
                        g.TranslateTransform(args[1], args[2]);
                        g.RotateTransform(args[0]);
                        g.TranslateTransform(-args[1], -args[2]);
                    }
                    else
                    {
                        g.RotateTransform(args[0]);
                    }
                }
                else if (op.EndsWith("matrix") && args.Length >= 6)
                {
                    using (Matrix m = new Matrix(args[0], args[1], args[2], args[3], args[4], args[5]))
                        g.MultiplyTransform(m);
                }
                pos = close + 1;
            }
        }
    }

    public class PhoenixConfig
    {
        public const string AppVersionString = "7.2.0.0";
        public const string AppBuildDate = "30/12/2026";
        public const string ThumbClsid = "{C66A9E12-4F8B-4D3A-9E71-5B2C8D4A6600}";
        public const string ThumbInterfaceGuid = "{E357FCCD-A995-4576-B01F-234630154E96}";

        private static PhoenixConfig _cachedConfig;
        private static long _cachedTicks;

        // Modules & Systeme
        public bool SpacebarEnabled;
        public bool ExplorerThumbsEnabled;
        public bool RunAtStartup;
        public bool SilentStartup;
        public int ThemeMode; // 0 = Auto (Theme Windows), 1 = Sombre Obsidian, 2 = Clair Windows

        // Formats
        public bool EnableAI;
        public bool EnablePSD;
        public bool EnablePDF;
        public bool EnableDimension;
        public bool EnableWord;
        public bool EnableImages;

        // Visionneuse Fluide, Live Text & Traduction
        public bool TopMost;
        public bool ShowInfoBar;
        public bool EnableKeyboardNav;
        public bool EnableMultiPageNav;
        public bool CloseOnDeactivate;
        public bool RememberWindowSize;
        public bool SmoothFadeIn;
        public bool VectorCrispZoom;
        public bool EnableLiveText;
        public bool AutoDetectText;
        public string OcrLanguage;
        public string TranslateTarget;
        public int CanvasBgMode;
        public int WindowWidth;
        public int WindowHeight;
        public bool WindowSizeCustom;

        // Moteur & Performances
        public bool EnableCache;
        public int CacheMaxMB;
        public int PreviewBoxPx;
        public int JpegQuality;
        public int ThumbBoxPx;
        public int MaxThumbFileMB;
        public int MaxConcurrentThumbs;

        public PhoenixConfig()
        {
            SpacebarEnabled = true;
            ExplorerThumbsEnabled = true;
            RunAtStartup = true;
            SilentStartup = false;
            ThemeMode = 0;

            EnableAI = true;
            EnablePSD = true;
            EnablePDF = true;
            EnableDimension = true;
            EnableWord = true;
            EnableImages = true;

            TopMost = true;
            ShowInfoBar = true;
            EnableKeyboardNav = true;
            EnableMultiPageNav = true;
            CloseOnDeactivate = false;
            RememberWindowSize = true;
            SmoothFadeIn = true;
            VectorCrispZoom = true;
            EnableLiveText = true;
            AutoDetectText = false;
            OcrLanguage = "auto";
            TranslateTarget = "fr";
            CanvasBgMode = 0;
            WindowWidth = 0;
            WindowHeight = 0;
            WindowSizeCustom = false;

            EnableCache = true;
            CacheMaxMB = 80;
            PreviewBoxPx = 1280;
            JpegQuality = 82;
            ThumbBoxPx = 256;
            MaxThumbFileMB = 500;
            MaxConcurrentThumbs = 2;
        }

        public static string ConfigDir
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PhoenixVision");
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(ConfigDir, "settings.ini"); }
        }

        public static string CrashLogPath
        {
            get { return Path.Combine(ConfigDir, "crash.log"); }
        }

        public static string ThumbLogPath
        {
            get { return Path.Combine(Path.GetTempPath(), "PhoenixThumbs_debug.log"); }
        }

        public static string SharedCacheDir
        {
            get { return Path.Combine(Path.GetTempPath(), "PhoenixVisionCache"); }
        }

        public static bool IsWindowsLightTheme()
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize"))
                {
                    if (rk != null)
                    {
                        object val = rk.GetValue("AppsUseLightTheme");
                        if (val != null)
                        {
                            return Convert.ToInt32(val) != 0;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        public bool ResolveIsLightTheme()
        {
            if (ThemeMode == 1) return false;
            if (ThemeMode == 2) return true;
            return IsWindowsLightTheme();
        }

        public static void LogThumb(string message)
        {
            try
            {
                string logPath = ThumbLogPath;
                if (File.Exists(logPath) && new FileInfo(logPath).Length > 32000)
                {
                    File.WriteAllText(logPath, "");
                }
                File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss") + " | " + message + Environment.NewLine);
            }
            catch { }
        }

        public static void LogCrash(string source, Exception ex)
        {
            try
            {
                if (!Directory.Exists(ConfigDir)) Directory.CreateDirectory(ConfigDir);
                string entry = string.Format("[{0}] ({1}) {2}\r\n{3}\r\n---\r\n",
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    source,
                    ex != null ? ex.Message : "Unknown",
                    ex != null ? ex.StackTrace : "");
                File.AppendAllText(CrashLogPath, entry);
            }
            catch { }
        }

        public static PhoenixConfig LoadCached()
        {
            long now = Environment.TickCount;
            if (_cachedConfig != null && Math.Abs(now - _cachedTicks) < 2000)
            {
                return _cachedConfig;
            }
            PhoenixConfig loaded = Load();
            _cachedConfig = loaded;
            _cachedTicks = now;
            return loaded;
        }

        public static PhoenixConfig Load()
        {
            return LoadFromPath(ConfigPath);
        }

        public static PhoenixConfig LoadFromPath(string path)
        {
            PhoenixConfig cfg = new PhoenixConfig();
            bool hasCustomFlag = false;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return cfg;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (StreamReader sr = new StreamReader(fs))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        line = line.Trim();
                        if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim();
                        string val = line.Substring(eq + 1).Trim();

                        int n;
                        if (key == "SpacebarEnabled") cfg.SpacebarEnabled = (val == "1");
                        else if (key == "ExplorerThumbsEnabled") cfg.ExplorerThumbsEnabled = (val == "1");
                        else if (key == "RunAtStartup") cfg.RunAtStartup = (val == "1");
                        else if (key == "SilentStartup") cfg.SilentStartup = (val == "1");
                        else if (key == "ThemeMode" && int.TryParse(val, out n)) cfg.ThemeMode = Clamp(n, 0, 2);
                        else if (key == "EnableAI") cfg.EnableAI = (val == "1");
                        else if (key == "EnablePSD") cfg.EnablePSD = (val == "1");
                        else if (key == "EnablePDF") cfg.EnablePDF = (val == "1");
                        else if (key == "EnableDimension") cfg.EnableDimension = (val == "1");
                        else if (key == "EnableWord") cfg.EnableWord = (val == "1");
                        else if (key == "EnableImages") cfg.EnableImages = (val == "1");
                        else if (key == "TopMost") cfg.TopMost = (val == "1");
                        else if (key == "ShowInfoBar") cfg.ShowInfoBar = (val == "1");
                        else if (key == "EnableKeyboardNav") cfg.EnableKeyboardNav = (val == "1");
                        else if (key == "EnableMultiPageNav") cfg.EnableMultiPageNav = (val == "1");
                        else if (key == "CloseOnDeactivate") cfg.CloseOnDeactivate = (val == "1");
                        else if (key == "RememberWindowSize") cfg.RememberWindowSize = (val == "1");
                        else if (key == "SmoothFadeIn") cfg.SmoothFadeIn = (val == "1");
                        else if (key == "VectorCrispZoom") cfg.VectorCrispZoom = (val == "1");
                        else if (key == "EnableLiveText") cfg.EnableLiveText = (val == "1");
                        else if (key == "AutoDetectText") cfg.AutoDetectText = (val == "1");
                        else if (key == "OcrLanguage" && val.Length > 0) cfg.OcrLanguage = val.ToLower();
                        else if (key == "TranslateTarget" && val.Length > 0) cfg.TranslateTarget = val.ToLower();
                        else if (key == "EnableCache") cfg.EnableCache = (val == "1");
                        else if (key == "CanvasBgMode" && int.TryParse(val, out n)) cfg.CanvasBgMode = Clamp(n, 0, 3);
                        else if (key == "WindowSizeCustom") { cfg.WindowSizeCustom = (val == "1"); hasCustomFlag = true; }
                        else if (key == "WindowWidth" && int.TryParse(val, out n)) cfg.WindowWidth = (n <= 0) ? 0 : Clamp(n, 420, 2400);
                        else if (key == "WindowHeight" && int.TryParse(val, out n)) cfg.WindowHeight = (n <= 0) ? 0 : Clamp(n, 320, 1600);
                        else if (key == "CacheMaxMB" && int.TryParse(val, out n)) cfg.CacheMaxMB = Clamp(n, 20, 1000);
                        else if (key == "PreviewBoxPx" && int.TryParse(val, out n)) cfg.PreviewBoxPx = Clamp(n, 1024, 2400);
                        else if (key == "JpegQuality" && int.TryParse(val, out n)) cfg.JpegQuality = Clamp(n, 65, 95);
                        else if (key == "ThumbBoxPx" && int.TryParse(val, out n)) cfg.ThumbBoxPx = Clamp(n, 160, 512);
                        else if (key == "MaxThumbFileMB" && int.TryParse(val, out n)) cfg.MaxThumbFileMB = Clamp(n, 50, 4096);
                        else if (key == "MaxConcurrentThumbs" && int.TryParse(val, out n)) cfg.MaxConcurrentThumbs = Clamp(n, 1, 6);
                    }
                }

                // Migration douce des anciens fichiers settings.ini (1080x730 etait l'ancienne taille fixe)
                if (!hasCustomFlag)
                {
                    bool wasLegacyDefault = (cfg.WindowWidth == 1080 && cfg.WindowHeight == 730) || cfg.WindowWidth <= 0 || cfg.WindowHeight <= 0;
                    if (wasLegacyDefault)
                    {
                        cfg.WindowWidth = 0;
                        cfg.WindowHeight = 0;
                        cfg.WindowSizeCustom = false;
                    }
                    else
                    {
                        cfg.WindowSizeCustom = true;
                    }
                }
                else if (!cfg.WindowSizeCustom)
                {
                    cfg.WindowWidth = 0;
                    cfg.WindowHeight = 0;
                }
            }
            catch { }
            return cfg;
        }

        private static int Clamp(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        public void Save(string exePath)
        {
            _cachedConfig = this;
            _cachedTicks = Environment.TickCount;
            try
            {
                if (!Directory.Exists(ConfigDir)) Directory.CreateDirectory(ConfigDir);
                string tmp = ConfigPath + ".tmp";
                using (StreamWriter sw = new StreamWriter(tmp, false))
                {
                    sw.WriteLine("; Configuration Phoenix Vision v6.4 Autonome");
                    sw.WriteLine("SpacebarEnabled=" + (SpacebarEnabled ? "1" : "0"));
                    sw.WriteLine("ExplorerThumbsEnabled=" + (ExplorerThumbsEnabled ? "1" : "0"));
                    sw.WriteLine("RunAtStartup=" + (RunAtStartup ? "1" : "0"));
                    sw.WriteLine("SilentStartup=" + (SilentStartup ? "1" : "0"));
                    sw.WriteLine("ThemeMode=" + ThemeMode.ToString());
                    sw.WriteLine("EnableAI=" + (EnableAI ? "1" : "0"));
                    sw.WriteLine("EnablePSD=" + (EnablePSD ? "1" : "0"));
                    sw.WriteLine("EnablePDF=" + (EnablePDF ? "1" : "0"));
                    sw.WriteLine("EnableDimension=" + (EnableDimension ? "1" : "0"));
                    sw.WriteLine("EnableWord=" + (EnableWord ? "1" : "0"));
                    sw.WriteLine("EnableImages=" + (EnableImages ? "1" : "0"));
                    sw.WriteLine("TopMost=" + (TopMost ? "1" : "0"));
                    sw.WriteLine("ShowInfoBar=" + (ShowInfoBar ? "1" : "0"));
                    sw.WriteLine("EnableKeyboardNav=" + (EnableKeyboardNav ? "1" : "0"));
                    sw.WriteLine("EnableMultiPageNav=" + (EnableMultiPageNav ? "1" : "0"));
                    sw.WriteLine("CloseOnDeactivate=" + (CloseOnDeactivate ? "1" : "0"));
                    sw.WriteLine("RememberWindowSize=" + (RememberWindowSize ? "1" : "0"));
                    sw.WriteLine("SmoothFadeIn=" + (SmoothFadeIn ? "1" : "0"));
                    sw.WriteLine("VectorCrispZoom=" + (VectorCrispZoom ? "1" : "0"));
                    sw.WriteLine("EnableLiveText=" + (EnableLiveText ? "1" : "0"));
                    sw.WriteLine("AutoDetectText=" + (AutoDetectText ? "1" : "0"));
                    sw.WriteLine("OcrLanguage=" + (string.IsNullOrEmpty(OcrLanguage) ? "auto" : OcrLanguage));
                    sw.WriteLine("TranslateTarget=" + (string.IsNullOrEmpty(TranslateTarget) ? "fr" : TranslateTarget));
                    sw.WriteLine("CanvasBgMode=" + CanvasBgMode.ToString());
                    sw.WriteLine("WindowSizeCustom=" + (WindowSizeCustom ? "1" : "0"));
                    sw.WriteLine("WindowWidth=" + WindowWidth.ToString());
                    sw.WriteLine("WindowHeight=" + WindowHeight.ToString());
                    sw.WriteLine("EnableCache=" + (EnableCache ? "1" : "0"));
                    sw.WriteLine("CacheMaxMB=" + CacheMaxMB.ToString());
                    sw.WriteLine("PreviewBoxPx=" + PreviewBoxPx.ToString());
                    sw.WriteLine("JpegQuality=" + JpegQuality.ToString());
                    sw.WriteLine("ThumbBoxPx=" + ThumbBoxPx.ToString());
                    sw.WriteLine("MaxThumbFileMB=" + MaxThumbFileMB.ToString());
                    sw.WriteLine("MaxConcurrentThumbs=" + MaxConcurrentThumbs.ToString());
                }
                File.Copy(tmp, ConfigPath, true);
                try { File.Delete(tmp); } catch { }
            }
            catch { }

            if (!string.IsNullOrEmpty(exePath))
            {
                SyncStartupRegistry(exePath, RunAtStartup, SilentStartup);
            }
        }

        public static void SyncStartupRegistry(string exePath, bool enable, bool silent)
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", true))
                {
                    if (rk == null) return;
                    if (enable)
                    {
                        string cmd = "\"" + exePath + "\"" + (silent ? " /silent" : "");
                        rk.SetValue("PhoenixVision", cmd);
                    }
                    else
                    {
                        rk.DeleteValue("PhoenixVision", false);
                    }
                }
            }
            catch { }
        }

        public static bool IsVectorFormat(string path)
        {
            string ext = Path.GetExtension(path).ToLower();
            return ext == ".ai" || ext == ".eps" || ext == ".pdf" || ext == ".svg";
        }

        public bool IsPreviewExtensionEnabled(string path)
        {
            return !string.IsNullOrWhiteSpace(path);
        }

        public bool IsPreviewFileExtensionEnabled(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".docx" || ext == ".docm" || ext == ".xlsx" || ext == ".xlsm" || ext == ".pptx" || ext == ".pptm" || ext == ".txt" || ext == ".md" || ext == ".csv") return true;
            if (ext == ".ai" || ext == ".eps" || ext == ".svg") return EnableAI;
            if (ext == ".psd" || ext == ".psb") return EnablePSD;
            if (ext == ".pdf") return EnablePDF;
            if (ext == ".dn") return EnableDimension;
            if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".tif" || ext == ".tiff" || ext == ".bmp" || ext == ".webp" || ext == ".gif")
                return EnableImages;
            return false;
        }

        public bool IsThumbExtensionEnabled(string path)
        {
            if (!ExplorerThumbsEnabled) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".ai" || ext == ".eps" || ext == ".svg") return EnableAI;
            if (ext == ".psd" || ext == ".psb") return EnablePSD;
            if (ext == ".pdf") return EnablePDF;
            if (ext == ".dn") return EnableDimension;
            if (ext == ".docx" || ext == ".docm") return EnableWord;
            return false;
        }

        // ---------------------------------------------------------
        // Decouverte des moteurs embarques (engines\gs & engines\magick)
        // Priorite : 1) Dossier engines\ embarque a cote de l'app / DLL
        //            2) Dossier d'installation enregistre dans le registre
        //            3) Installation systeme (Program Files / PATH)
        // ---------------------------------------------------------
        private static List<string> GetSearchBaseDirs()
        {
            List<string> dirs = new List<string>();
            Action<string> addDir = (d) =>
            {
                if (string.IsNullOrEmpty(d)) return;
                try
                {
                    string full = Path.GetFullPath(d.Trim().Trim('"'));
                    if (Directory.Exists(full) && !dirs.Exists(x => string.Equals(x, full, StringComparison.OrdinalIgnoreCase)))
                        dirs.Add(full);
                }
                catch { }
            };

            try { addDir(AppDomain.CurrentDomain.BaseDirectory); } catch { }
            try
            {
                string asmPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(asmPath))
                {
                    string asmDir = Path.GetDirectoryName(asmPath);
                    addDir(asmDir);
                    string parent = Path.GetDirectoryName(asmDir);
                    addDir(parent);
                }
            }
            catch { }

            // Repertoire d'installation enregistre par l'installateur ou /repair-thumbs
            try
            {
                using (RegistryKey lm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32))
                using (RegistryKey k = lm.OpenSubKey(@"SOFTWARE\PhoenixVision"))
                {
                    if (k != null) addDir(k.GetValue("InstallDir") as string);
                }
            }
            catch { }

            try
            {
                using (RegistryKey cu = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\PhoenixVision"))
                {
                    if (cu != null) addDir(cu.GetValue("InstallDir") as string);
                }
            }
            catch { }

            return dirs;
        }

        public static string FindGhostscriptExecutable(out bool isBundled)
        {
            isBundled = false;
            List<string> baseDirs = GetSearchBaseDirs();
            string[] relCandidates = new string[]
            {
                @"engines\gs\gswin64c.exe",
                @"engines\gs\bin\gswin64c.exe",
                @"engines\gs\gswin32c.exe",
                @"engines\gs\bin\gswin32c.exe",
                @"gs\gswin64c.exe",
                @"gs\bin\gswin64c.exe"
            };

            for (int b = 0; b < baseDirs.Count; b++)
            {
                for (int relIdx = 0; relIdx < relCandidates.Length; relIdx++)
                {
                    string c = Path.Combine(baseDirs[b], relCandidates[relIdx]);
                    if (File.Exists(c))
                    {
                        isBundled = true;
                        return c;
                    }
                }
            }

            // Repli installation systeme
            string[] roots = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "gs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "gs")
            };
            for (int rootIdx = 0; rootIdx < roots.Length; rootIdx++)
            {
                try
                {
                    if (!Directory.Exists(roots[rootIdx])) continue;
                    string[] dirs = Directory.GetDirectories(roots[rootIdx], "gs*");
                    Array.Sort(dirs);
                    Array.Reverse(dirs);
                    for (int j = 0; j < dirs.Length; j++)
                    {
                        string c64 = Path.Combine(Path.Combine(dirs[j], "bin"), "gswin64c.exe");
                        if (File.Exists(c64)) return c64;
                        string c32 = Path.Combine(Path.Combine(dirs[j], "bin"), "gswin32c.exe");
                        if (File.Exists(c32)) return c32;
                    }
                }
                catch { }
            }

            string pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrEmpty(pathEnv))
            {
                string[] parts = pathEnv.Split(';');
                for (int i = 0; i < parts.Length; i++)
                {
                    try
                    {
                        string d = parts[i].Trim().Trim('"');
                        if (d.Length == 0) continue;
                        string c64 = Path.Combine(d, "gswin64c.exe");
                        if (File.Exists(c64)) return c64;
                        string c32 = Path.Combine(d, "gswin32c.exe");
                        if (File.Exists(c32)) return c32;
                    }
                    catch { }
                }
            }
            return null;
        }

        public static string FindOptionalGhostscript()
        {
            bool bundled;
            return FindGhostscriptExecutable(out bundled);
        }

        public static string FindMagickExecutable(out bool isBundled)
        {
            isBundled = false;
            List<string> baseDirs = GetSearchBaseDirs();
            string[] relCandidates = new string[]
            {
                @"engines\magick\magick.exe",
                @"engines\imagemagick\magick.exe",
                @"magick\magick.exe"
            };

            for (int b = 0; b < baseDirs.Count; b++)
            {
                for (int relIdx = 0; relIdx < relCandidates.Length; relIdx++)
                {
                    string c = Path.Combine(baseDirs[b], relCandidates[relIdx]);
                    if (File.Exists(c))
                    {
                        isBundled = true;
                        return c;
                    }
                }
            }

            string[] roots = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
            };
            for (int rootIdx = 0; rootIdx < roots.Length; rootIdx++)
            {
                try
                {
                    if (string.IsNullOrEmpty(roots[rootIdx]) || !Directory.Exists(roots[rootIdx])) continue;
                    string[] dirs = Directory.GetDirectories(roots[rootIdx], "ImageMagick*");
                    for (int j = 0; j < dirs.Length; j++)
                    {
                        string candidate = Path.Combine(dirs[j], "magick.exe");
                        if (File.Exists(candidate)) return candidate;
                    }
                }
                catch { }
            }

            string pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrEmpty(pathEnv))
            {
                string[] parts = pathEnv.Split(';');
                for (int i = 0; i < parts.Length; i++)
                {
                    try
                    {
                        string d = parts[i].Trim().Trim('"');
                        if (d.Length == 0) continue;
                        string c = Path.Combine(d, "magick.exe");
                        if (File.Exists(c)) return c;
                    }
                    catch { }
                }
            }
            return null;
        }

        public static string FindOptionalMagick()
        {
            bool bundled;
            return FindMagickExecutable(out bundled);
        }

        private static void ApplyPortableEngineEnvironment(ProcessStartInfo psi, string gsExe, string magickExe)
        {
            try
            {
                string gsDir = !string.IsNullOrEmpty(gsExe) ? Path.GetDirectoryName(gsExe) : null;
                string imDir = !string.IsNullOrEmpty(magickExe) ? Path.GetDirectoryName(magickExe) : null;

                string curPath = psi.EnvironmentVariables["PATH"] ?? Environment.GetEnvironmentVariable("PATH") ?? "";
                StringBuilder newPath = new StringBuilder();
                if (!string.IsNullOrEmpty(gsDir)) newPath.Append(gsDir).Append(';');
                if (!string.IsNullOrEmpty(imDir)) newPath.Append(imDir).Append(';');
                newPath.Append(curPath);
                psi.EnvironmentVariables["PATH"] = newPath.ToString();

                if (!string.IsNullOrEmpty(gsDir))
                {
                    string gsParent = Path.GetDirectoryName(gsDir);
                    List<string> gsLibs = new List<string>();
                    foreach (string sub in new string[]
                    {
                        Path.Combine(gsDir, "lib"),
                        Path.Combine(gsDir, "Resource"),
                        Path.Combine(gsDir, "fonts"),
                        gsParent != null ? Path.Combine(gsParent, "lib") : null,
                        gsParent != null ? Path.Combine(gsParent, "Resource") : null
                    })
                    {
                        if (!string.IsNullOrEmpty(sub) && Directory.Exists(sub)) gsLibs.Add(sub);
                    }
                    if (gsLibs.Count > 0) psi.EnvironmentVariables["GS_LIB"] = string.Join(";", gsLibs.ToArray());
                }

                if (!string.IsNullOrEmpty(imDir))
                {
                    psi.EnvironmentVariables["MAGICK_HOME"] = imDir;
                    psi.EnvironmentVariables["MAGICK_CONFIGURE_PATH"] = imDir;
                    string coders = Path.Combine(Path.Combine(imDir, "modules"), "coders");
                    if (Directory.Exists(coders))
                        psi.EnvironmentVariables["MAGICK_CODER_MODULE_PATH"] = coders;
                    string filters = Path.Combine(Path.Combine(imDir, "modules"), "filters");
                    if (Directory.Exists(filters))
                        psi.EnvironmentVariables["MAGICK_CODER_FILTER_PATH"] = filters;
                }
            }
            catch { }
        }

        public static int GetPdfPageCount(string filePath)
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext != ".pdf" && ext != ".ai") return 1;

            // 1. Comptage rapide via Ghostscript embarque (fiable sur tous les PDF et AI)
            string gs = FindOptionalGhostscript();
            if (!string.IsNullOrEmpty(gs))
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = gs,
                        Arguments = string.Format("-q -dNOSAFER -dNODISPLAY -c \"({0}) (r) file runpdfbegin pdfpagecount = quit\"", filePath.Replace("\\", "/").Replace("(", "\\(").Replace(")", "\\)")),
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardOutput = true
                    };
                    ApplyPortableEngineEnvironment(psi, gs, null);
                    using (Process p = Process.Start(psi))
                    {
                        StringBuilder output = new StringBuilder();
                        p.OutputDataReceived += (sender, e) =>
                        {
                            if (e.Data != null) lock (output) output.AppendLine(e.Data);
                        };
                        p.BeginOutputReadLine();
                        if (!p.WaitForExit(3500))
                        {
                            try { p.Kill(); } catch { }
                        }
                        else
                        {
                            p.WaitForExit();
                            string outStr;
                            lock (output) outStr = output.ToString();
                            int pages;
                            if (p.ExitCode == 0 && int.TryParse(outStr.Trim(), out pages) && pages >= 1 && pages <= 1000)
                                return pages;
                        }
                    }
                }
                catch { }
            }

            // 2. Repli natif Windows.Data.Pdf
            return NativeWindowsPdfEngine.GetPageCount(filePath);
        }

        private static Bitmap TryRenderWithGhostscriptEngine(string gsExe, string filePath, int pageNum1Based, int maxBoxPx, int timeoutMs)
        {
            if (string.IsNullOrEmpty(gsExe)) return null;
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            string tmpJpg = Path.Combine(Path.GetTempPath(), "pv_gs_" + Guid.NewGuid().ToString("N") + ".jpg");
            try
            {
                int box = Math.Max(128, Math.Min(3200, maxBoxPx));
                string fitFlags = (ext == ".eps")
                    ? string.Format("-dEPSCrop -dEPSFitPage -g{0}x{0} -r72", box)
                    : string.Format("-dUseCropBox -dPDFFitPage -g{0}x{0} -r72", box);

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = gsExe,
                    Arguments = string.Format(
                        "-q -dNOPAUSE -dBATCH -dSAFER -dTextAlphaBits=4 -dGraphicsAlphaBits=4 {0} -sDEVICE=jpeg -dJPEGQ=86 -dFirstPage={1} -dLastPage={1} -sOutputFile=\"{2}\" \"{3}\"",
                        fitFlags, Math.Max(1, pageNum1Based), tmpJpg, filePath),
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                ApplyPortableEngineEnvironment(psi, gsExe, null);

                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        return null;
                    }
                }
                if (File.Exists(tmpJpg) && new FileInfo(tmpJpg).Length > 0)
                {
                    using (FileStream fs = new FileStream(tmpJpg, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (Image img = Image.FromStream(fs, false, false))
                        return new Bitmap(img);
                }
            }
            catch { }
            finally { try { if (File.Exists(tmpJpg)) File.Delete(tmpJpg); } catch { } }
            return null;
        }

        private static Bitmap TryRenderWithMagickEngine(string magickExe, string gsExe, string filePath, int pageNum1Based, int maxBoxPx, int timeoutMs)
        {
            if (string.IsNullOrEmpty(magickExe)) return null;
            string tmpJpg = Path.Combine(Path.GetTempPath(), "pv_im_" + Guid.NewGuid().ToString("N") + ".jpg");
            try
            {
                int idx = Math.Max(0, pageNum1Based - 1);
                int box = Math.Max(128, Math.Min(3200, maxBoxPx));
                string ext = Path.GetExtension(filePath).ToLowerInvariant();
                string densityArg = (ext == ".svg" || ext == ".eps" || ext == ".ai" || ext == ".pdf") ? "-density 144 " : "";

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = magickExe,
                    Arguments = string.Format(
                        "-limit memory 128MiB -limit map 256MiB -limit thread 2 {0}\"{1}[{2}]\" -auto-orient -colorspace sRGB -thumbnail {3}x{3}> -background white -alpha remove -quality 86 \"{4}\"",
                        densityArg, filePath, idx, box, tmpJpg),
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                ApplyPortableEngineEnvironment(psi, gsExe, magickExe);

                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        return null;
                    }
                }
                if (File.Exists(tmpJpg) && new FileInfo(tmpJpg).Length > 0)
                {
                    using (FileStream fs = new FileStream(tmpJpg, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (Image img = Image.FromStream(fs, false, false))
                        return new Bitmap(img);
                }
            }
            catch { }
            finally { try { if (File.Exists(tmpJpg)) File.Delete(tmpJpg); } catch { } }
            return null;
        }

        // Pipeline de rendu hybride v6.6 : Moteurs embarques (Ghostscript & ImageMagick) + Decodeurs natifs rapides
        public static Bitmap RenderAnyDocumentAutonomous(string filePath, int pageNum1Based, int maxBoxPx, bool preferFastPsdThumb, int timeoutMs)
        {
            return RenderAnyDocumentAutonomous(filePath, pageNum1Based, maxBoxPx, preferFastPsdThumb, timeoutMs, false);
        }

        public static Bitmap RenderAnyDocumentAutonomous(string filePath, int pageNum1Based, int maxBoxPx, bool preferFastPsdThumb, int timeoutMs, bool rasterAlreadyTried)
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();

            // 1. Images classiques natives (JPG, PNG, BMP, GIF, TIFF avec EXIF)
            Bitmap raster = rasterAlreadyTried ? null : TryLoadRasterPreview(filePath, maxBoxPx);
            if (raster != null) return raster;

            // 2. Adobe Dimension (.dn) — extraction ZIP / PNG binaire native (<5ms)
            if (ext == ".dn")
            {
                return TryExtractDimensionPreview(filePath, !preferFastPsdThumb);
            }

            string gsExe = FindOptionalGhostscript();
            string magickExe = FindOptionalMagick();

            // 3. Adobe Photoshop (.psd / .psb)
            if (ext == ".psd" || ext == ".psb")
            {
                if (preferFastPsdThumb)
                {
                    Bitmap fastThumb = TryExtractPsdEmbeddedThumbnail(filePath);
                    if (fastThumb != null && fastThumb.Width >= 96 && fastThumb.Height >= 96)
                        return fastThumb;
                    if (fastThumb != null) fastThumb.Dispose();
                }
                // Priorite ImageMagick embarque pour fidelite CMJN / calques / 16-bit, puis decodeur C# natif
                Bitmap imPsd = TryRenderWithMagickEngine(magickExe, gsExe, filePath, 1, maxBoxPx, timeoutMs);
                if (imPsd != null) return imPsd;

                Bitmap fullPsd = NativeGraphicDecoders.TryDecodePsdComposite(filePath, maxBoxPx);
                if (fullPsd != null) return fullPsd;

                return TryExtractPsdEmbeddedThumbnail(filePath);
            }

            // 4. Documents PDF & Adobe Illustrator (.pdf / .ai)
            if (ext == ".pdf" || ext == ".ai")
            {
                // Ghostscript embarque en priorite (ultra-fiable dans Explorer COM et sur tous les AI/CMJN)
                Bitmap gsPdf = TryRenderWithGhostscriptEngine(gsExe, filePath, pageNum1Based, maxBoxPx, timeoutMs);
                if (gsPdf != null) return gsPdf;

                // Repli natif Windows.Data.Pdf
                Bitmap nativePdf = NativeWindowsPdfEngine.RenderPageToBitmap(filePath, pageNum1Based, maxBoxPx, timeoutMs);
                if (nativePdf != null) return nativePdf;

                // Repli apercu TIFF/WMF integre (.ai binaire)
                if (ext == ".ai")
                {
                    Bitmap aiEmb = NativeGraphicDecoders.TryExtractEpsEmbeddedPreview(filePath, maxBoxPx);
                    if (aiEmb != null) return aiEmb;
                }

                // Ultime repli ImageMagick
                Bitmap imPdf = TryRenderWithMagickEngine(magickExe, gsExe, filePath, pageNum1Based, maxBoxPx, timeoutMs);
                if (imPdf != null) return imPdf;
            }

            // 5. EPS (.eps)
            if (ext == ".eps")
            {
                Bitmap gsEps = TryRenderWithGhostscriptEngine(gsExe, filePath, 1, maxBoxPx, timeoutMs);
                if (gsEps != null) return gsEps;

                Bitmap epsThumb = NativeGraphicDecoders.TryExtractEpsEmbeddedPreview(filePath, maxBoxPx);
                if (epsThumb != null) return epsThumb;

                Bitmap imEps = TryRenderWithMagickEngine(magickExe, gsExe, filePath, 1, maxBoxPx, timeoutMs);
                if (imEps != null) return imEps;
            }

            // 6. Vectoriel SVG (.svg)
            if (ext == ".svg")
            {
                Bitmap imSvg = TryRenderWithMagickEngine(magickExe, gsExe, filePath, 1, maxBoxPx, timeoutMs);
                if (imSvg != null) return imSvg;

                Bitmap nativeSvg = NativeGraphicDecoders.TryRenderSvgNative(filePath, maxBoxPx);
                if (nativeSvg != null) return nativeSvg;
            }

            // 7. Ultime repli ImageMagick pour WebP ou autres formats exotiques
            if (!string.IsNullOrEmpty(magickExe))
            {
                return TryRenderWithMagickEngine(magickExe, gsExe, filePath, pageNum1Based, maxBoxPx, timeoutMs);
            }

            return null;
        }

        public static string GetInstalledWindowsOcrLanguages()
        {
            return NativeWindowsOcrEngine.GetInstalledLanguages();
        }

        private static bool IsValidTextBounds(float x, float y, float width, float height)
        {
            return !float.IsNaN(x) && !float.IsInfinity(x) &&
                !float.IsNaN(y) && !float.IsInfinity(y) &&
                !float.IsNaN(width) && !float.IsInfinity(width) &&
                !float.IsNaN(height) && !float.IsInfinity(height) &&
                width > 0 && height > 0;
        }

        public static List<OcrWord> ParseOcrWordsFromText(string rawText, float scaleBack)
        {
            List<OcrWord> list = new List<OcrWord>();
            if (string.IsNullOrEmpty(rawText)) return list;

            string[] lines = rawText.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string[] parts = lines[i].Split('\t');
                if (parts.Length < 6) continue;
                int lineIdx;
                float rx, ry, rw, rh;
                if (int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out lineIdx) &&
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out rx) &&
                    float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out ry) &&
                    float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out rw) &&
                    float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out rh))
                {
                    string txt = parts[5];
                    if (parts.Length > 6)
                    {
                        StringBuilder sb = new StringBuilder(txt);
                        for (int k = 6; k < parts.Length; k++)
                        {
                            sb.Append(" ").Append(parts[k]);
                        }
                        txt = sb.ToString();
                    }
                    if (!string.IsNullOrEmpty(txt) && IsValidTextBounds(rx, ry, rw, rh) &&
                        !float.IsNaN(scaleBack) && !float.IsInfinity(scaleBack) && scaleBack > 0)
                    {
                        RectangleF rect = new RectangleF(rx * scaleBack, ry * scaleBack, rw * scaleBack, rh * scaleBack);
                        list.Add(new OcrWord(lineIdx, rect, txt));
                    }
                }
            }
            return list;
        }

        public static string SerializeOcrWords(List<OcrWord> words)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < words.Count; i++)
            {
                OcrWord w = words[i];
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1:0.##}\t{2:0.##}\t{3:0.##}\t{4:0.##}\t{5}\n",
                    w.LineIndex, w.Bounds.X, w.Bounds.Y, w.Bounds.Width, w.Bounds.Height, w.Text);
            }
            return sb.ToString();
        }

        public static OcrScanResult RunWindowsOcrOnBitmap(Bitmap sourceBmp, string langPref, Action<Process> onStart)
        {
            // Appel WinRT C# direct (0 processus PowerShell, ~4x plus rapide)
            return NativeWindowsOcrEngine.RecognizeBitmap(sourceBmp, langPref, 12000);
        }

        // ---------------------------------------------------------
        // Moteur de Traduction In-Place (Protocole numerote 1-pour-1 + Echantillonnage median)
        // ---------------------------------------------------------
        public static bool ContainsArabicCharacters(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if ((ch >= '\u0600' && ch <= '\u06FF') || (ch >= '\u0750' && ch <= '\u077F') || (ch >= '\u08A0' && ch <= '\u08FF'))
                    return true;
            }
            return false;
        }

        public static TranslationResult TranslateOcrWordsInPlace(Bitmap sourceBmp, List<OcrWord> words, string targetLang)
        {
            TranslationResult res = new TranslationResult();
            if (words == null || words.Count == 0)
            {
                res.ErrorMessage = "Aucun texte detecte a traduire sur cet apercu.";
                return res;
            }

            List<int> lineOrder = new List<int>();
            Dictionary<int, List<OcrWord>> lineMap = new Dictionary<int, List<OcrWord>>();
            for (int i = 0; i < words.Count; i++)
            {
                OcrWord w = words[i];
                List<OcrWord> group;
                if (!lineMap.TryGetValue(w.LineIndex, out group))
                {
                    group = new List<OcrWord>();
                    lineMap[w.LineIndex] = group;
                    lineOrder.Add(w.LineIndex);
                }
                group.Add(w);
            }

            List<int> validLineIds = new List<int>();
            List<RectangleF> lineRects = new List<RectangleF>();
            List<string> lineTexts = new List<string>();

            for (int i = 0; i < lineOrder.Count; i++)
            {
                int lid = lineOrder[i];
                List<OcrWord> grp = lineMap[lid];
                if (grp.Count == 0) continue;

                bool lineIsArabic = false;
                for (int k = 0; k < grp.Count; k++)
                {
                    if (ContainsArabicCharacters(grp[k].Text)) { lineIsArabic = true; break; }
                }

                if (lineIsArabic)
                    grp.Sort((a, b) => b.Bounds.X.CompareTo(a.Bounds.X));
                else
                    grp.Sort((a, b) => a.Bounds.X.CompareTo(b.Bounds.X));

                float minX = grp[0].Bounds.X;
                float minY = grp[0].Bounds.Y;
                float maxR = grp[0].Bounds.Right;
                float maxB = grp[0].Bounds.Bottom;
                StringBuilder sbLine = new StringBuilder();

                for (int k = 0; k < grp.Count; k++)
                {
                    RectangleF b = grp[k].Bounds;
                    if (b.X < minX) minX = b.X;
                    if (b.Y < minY) minY = b.Y;
                    if (b.Right > maxR) maxR = b.Right;
                    if (b.Bottom > maxB) maxB = b.Bottom;
                    if (k > 0) sbLine.Append(" ");
                    sbLine.Append(grp[k].Text);
                }

                string joined = sbLine.ToString().Trim();
                if (joined.Length == 0) continue;

                validLineIds.Add(lid);
                lineRects.Add(new RectangleF(minX, minY, Math.Max(8f, maxR - minX), Math.Max(8f, maxB - minY)));
                lineTexts.Add(joined);
            }

            if (lineTexts.Count == 0)
            {
                res.ErrorMessage = "Aucune ligne exploitable.";
                return res;
            }

            string lang = string.IsNullOrEmpty(targetLang) ? "fr" : targetLang.ToLower();
            List<string> translatedLines = TranslateLineListNumbered(lineTexts, lang, out res.ErrorMessage);
            if (!string.IsNullOrEmpty(res.ErrorMessage))
            {
                return res;
            }

            bool targetIsRtl = (lang == "ar" || lang == "he" || lang == "fa" || lang == "ur");
            StringBuilder fullSb = new StringBuilder();

            for (int i = 0; i < lineTexts.Count; i++)
            {
                string tr = (i < translatedLines.Count && !string.IsNullOrEmpty(translatedLines[i]))
                    ? translatedLines[i]
                    : lineTexts[i];

                Color bgCol = Color.FromArgb(245, 245, 245);
                Color fgCol = Color.FromArgb(20, 20, 24);
                if (sourceBmp != null)
                {
                    SampleBoxColorsMedian(sourceBmp, lineRects[i], out bgCol, out fgCol);
                }

                bool rtl = targetIsRtl || ContainsArabicCharacters(tr);
                res.Blocks.Add(new TranslationBlock(validLineIds[i], lineRects[i], lineTexts[i], tr, bgCol, fgCol, rtl));

                if (i > 0) fullSb.Append("\r\n");
                fullSb.Append(tr);
            }

            res.FullTranslatedText = fullSb.ToString();
            return res;
        }

        private static void SampleBoxColorsMedian(Bitmap bmp, RectangleF rect, out Color bgColor, out Color textColor)
        {
            bgColor = Color.FromArgb(248, 248, 250);
            textColor = Color.FromArgb(20, 20, 24);
            try
            {
                int w = bmp.Width;
                int h = bmp.Height;
                int x1 = Math.Max(0, Math.Min(w - 1, (int)Math.Floor(rect.X) - 3));
                int y1 = Math.Max(0, Math.Min(h - 1, (int)Math.Floor(rect.Y) - 3));
                int x2 = Math.Max(0, Math.Min(w - 1, (int)Math.Ceiling(rect.Right) + 3));
                int y2 = Math.Max(0, Math.Min(h - 1, (int)Math.Ceiling(rect.Bottom) + 3));

                List<int> rs = new List<int>();
                List<int> gs = new List<int>();
                List<int> bs = new List<int>();

                int stepX = Math.Max(1, (x2 - x1) / 16);
                for (int x = x1; x <= x2; x += stepX)
                {
                    Color cTop = bmp.GetPixel(x, y1);
                    rs.Add(cTop.R); gs.Add(cTop.G); bs.Add(cTop.B);
                    Color cBot = bmp.GetPixel(x, y2);
                    rs.Add(cBot.R); gs.Add(cBot.G); bs.Add(cBot.B);
                }
                int midY = (y1 + y2) / 2;
                Color cLeft = bmp.GetPixel(x1, midY);
                Color cRight = bmp.GetPixel(x2, midY);
                rs.Add(cLeft.R); gs.Add(cLeft.G); bs.Add(cLeft.B);
                rs.Add(cRight.R); gs.Add(cRight.G); bs.Add(cRight.B);

                if (rs.Count > 0)
                {
                    rs.Sort();
                    gs.Sort();
                    bs.Sort();
                    int mid = rs.Count / 2;
                    int medR = rs[mid];
                    int medG = gs[mid];
                    int medB = bs[mid];
                    bgColor = Color.FromArgb(medR, medG, medB);

                    double luma = (0.299 * medR + 0.587 * medG + 0.114 * medB);
                    textColor = (luma < 132.0) ? Color.FromArgb(248, 249, 252) : Color.FromArgb(18, 20, 26);
                }
            }
            catch { }
        }

        private static List<string> TranslateLineListNumbered(List<string> lines, string targetLang, out string errorMsg)
        {
            errorMsg = "";
            List<string> output = new List<string>(lines.Count);
            for (int i = 0; i < lines.Count; i++) output.Add("");

            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
            }
            catch { }

            int idx = 0;
            while (idx < lines.Count)
            {
                int startIdx = idx;
                StringBuilder chunkSb = new StringBuilder();
                int batchCount = 0;

                while (idx < lines.Count && batchCount < 14)
                {
                    string cleanLine = lines[idx].Replace("\r", " ").Replace("\n", " ").Trim();
                    string tagged = string.Format("[{0}] {1}", batchCount, cleanLine);
                    if (chunkSb.Length > 0 && chunkSb.Length + tagged.Length > 1250)
                        break;
                    if (chunkSb.Length > 0) chunkSb.Append("\n");
                    chunkSb.Append(tagged);
                    idx++;
                    batchCount++;
                }

                string rawJoined = TranslateSingleChunk(chunkSb.ToString(), targetLang, out errorMsg);
                if (!string.IsNullOrEmpty(errorMsg) && rawJoined == null)
                {
                    return output;
                }

                string[] splitParts = (rawJoined ?? "").Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                bool mappedAny = false;
                for (int p = 0; p < splitParts.Length; p++)
                {
                    string part = splitParts[p].Trim();
                    int localId;
                    string cleanedVal;
                    if (TryParseNumberedLine(part, batchCount, out localId, out cleanedVal))
                    {
                        output[startIdx + localId] = cleanedVal;
                        mappedAny = true;
                    }
                }

                if (!mappedAny && splitParts.Length == batchCount)
                {
                    for (int k = 0; k < batchCount && k < splitParts.Length; k++)
                    {
                        output[startIdx + k] = StripLeadingTag(splitParts[k].Trim());
                    }
                }
                for (int k = 0; k < batchCount; k++)
                {
                    if (string.IsNullOrWhiteSpace(output[startIdx + k]))
                    {
                        errorMsg = "La reponse du service de traduction est incomplete. Veuillez reessayer.";
                        return output;
                    }
                }
            }
            return output;
        }

        private static bool TryParseNumberedLine(string line, int maxCount, out int localId, out string content)
        {
            localId = -1;
            content = "";
            if (string.IsNullOrEmpty(line)) return false;
            int open = line.IndexOf('[');
            int close = (open >= 0) ? line.IndexOf(']', open + 1) : -1;
            if (open >= 0 && open <= 3 && close > open + 1)
            {
                string numStr = line.Substring(open + 1, close - open - 1).Trim();
                int parsed;
                if (int.TryParse(numStr, out parsed) && parsed >= 0 && parsed < maxCount)
                {
                    localId = parsed;
                    content = line.Substring(close + 1).Trim();
                    return true;
                }
            }
            return false;
        }

        private static string StripLeadingTag(string line)
        {
            int open = line.IndexOf('[');
            int close = (open >= 0) ? line.IndexOf(']', open + 1) : -1;
            if (open >= 0 && open <= 3 && close > open + 1)
            {
                return line.Substring(close + 1).Trim();
            }
            return line;
        }

        private static string TranslateSingleChunk(string text, string targetLang, out string errorMsg)
        {
            errorMsg = "";
            try
            {
                string url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=" +
                             Uri.EscapeDataString(targetLang) + "&dt=t&q=" + Uri.EscapeDataString(text);

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) PhoenixVision/6.4";

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(stream, Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    return ExtractTranslatedTextFromGtxJson(json);
                }
            }
            catch (Exception ex)
            {
                errorMsg = "Erreur traduction (verifiez Internet) : " + ex.Message;
                return null;
            }
        }

        private static string ExtractTranslatedTextFromGtxJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return "";
            StringBuilder result = new StringBuilder();

            int i = 0;
            int n = json.Length;
            int bracketDepth = 0;
            bool expectingFirstStringInSeg = false;

            while (i < n)
            {
                char c = json[i];
                if (c == '[')
                {
                    bracketDepth++;
                    if (bracketDepth == 3)
                    {
                        expectingFirstStringInSeg = true;
                    }
                    i++;
                }
                else if (c == ']')
                {
                    if (bracketDepth == 2)
                    {
                        break;
                    }
                    bracketDepth--;
                    expectingFirstStringInSeg = false;
                    i++;
                }
                else if (c == '"')
                {
                    int nextPos;
                    string strVal = ReadJsonString(json, i, out nextPos);
                    if (bracketDepth == 3 && expectingFirstStringInSeg)
                    {
                        result.Append(strVal);
                        expectingFirstStringInSeg = false;
                    }
                    i = nextPos;
                }
                else
                {
                    i++;
                }
            }
            return result.ToString();
        }

        private static string ReadJsonString(string json, int startQuoteIdx, out int nextIdx)
        {
            StringBuilder sb = new StringBuilder();
            int i = startQuoteIdx + 1;
            int n = json.Length;
            while (i < n)
            {
                char c = json[i];
                if (c == '\\' && i + 1 < n)
                {
                    char esc = json[i + 1];
                    if (esc == '"') { sb.Append('"'); i += 2; }
                    else if (esc == '\\') { sb.Append('\\'); i += 2; }
                    else if (esc == '/') { sb.Append('/'); i += 2; }
                    else if (esc == 'n') { sb.Append('\n'); i += 2; }
                    else if (esc == 'r') { sb.Append('\r'); i += 2; }
                    else if (esc == 't') { sb.Append('\t'); i += 2; }
                    else if (esc == 'u' && i + 5 < n)
                    {
                        string hex = json.Substring(i + 2, 4);
                        int code;
                        if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                        {
                            sb.Append((char)code);
                        }
                        i += 6;
                    }
                    else
                    {
                        sb.Append(esc);
                        i += 2;
                    }
                }
                else if (c == '"')
                {
                    nextIdx = i + 1;
                    return sb.ToString();
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
            }
            nextIdx = n;
            return sb.ToString();
        }

        public static string SerializeTranslationBlocks(List<TranslationBlock> blocks)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < blocks.Count; i++)
            {
                TranslationBlock b = blocks[i];
                string origClean = (b.OriginalText ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
                string trClean = (b.TranslatedText ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1:0.##}\t{2:0.##}\t{3:0.##}\t{4:0.##}\t{5}\t{6}\t{7}\t{8}\n",
                    b.LineIndex, b.Bounds.X, b.Bounds.Y, b.Bounds.Width, b.Bounds.Height,
                    b.BgColor.ToArgb(), b.TextColor.ToArgb(), b.IsRtl ? "1" : "0",
                    origClean + "\u001F" + trClean);
            }
            return sb.ToString();
        }

        public static TranslationResult ParseTranslationBlocks(string raw)
        {
            TranslationResult res = new TranslationResult();
            if (string.IsNullOrEmpty(raw)) return res;
            StringBuilder fullSb = new StringBuilder();
            string[] lines = raw.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string[] parts = lines[i].Split('\t');
                if (parts.Length < 9) continue;
                int lid, bgArgb, fgArgb;
                float rx, ry, rw, rh;
                if (int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out lid) &&
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out rx) &&
                    float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out ry) &&
                    float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out rw) &&
                    float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out rh) &&
                    int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out bgArgb) &&
                    int.TryParse(parts[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out fgArgb) &&
                    IsValidTextBounds(rx, ry, rw, rh))
                {
                    bool rtl = (parts[7] == "1");
                    string pair = parts[8];
                    int sep = pair.IndexOf('\u001F');
                    string orig = sep >= 0 ? pair.Substring(0, sep) : "";
                    string tr = sep >= 0 ? pair.Substring(sep + 1) : pair;
                    res.Blocks.Add(new TranslationBlock(lid, new RectangleF(rx, ry, rw, rh), orig, tr, Color.FromArgb(bgArgb), Color.FromArgb(fgArgb), rtl));
                    if (res.Blocks.Count > 1) fullSb.Append("\r\n");
                    fullSb.Append(tr);
                }
            }
            res.FullTranslatedText = fullSb.ToString();
            return res;
        }

        public static bool IsRasterPreviewFormat(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".bmp" ||
                ext == ".gif" || ext == ".tif" || ext == ".tiff" || ext == ".webp";
        }

        // Chargement des images raster avec orientation EXIF et repli sur les codecs Windows.
        public static Bitmap TryLoadRasterPreview(string path)
        {
            return TryLoadRasterPreview(path, 0);
        }
        public static Bitmap TryLoadRasterPreview(string path, int maxBox)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".bmp" &&
                ext != ".gif" && ext != ".tif" && ext != ".tiff" && ext != ".webp") return null;
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image source = Image.FromStream(stream, false, false))
                {
                    if ((long)source.Width * source.Height > 40000000L)
                        return WindowsRasterDecoder.TryLoad(path, maxBox);
                    int orientation = 1;
                    try
                    {
                        byte[] value = source.GetPropertyItem(0x112).Value;
                        if (value != null && value.Length >= 2) orientation = BitConverter.ToUInt16(value, 0);
                    }
                    catch (ArgumentException) { }
                    Bitmap image = WindowsRasterDecoder.ResizePreview(source, maxBox);
                    try
                    {
                    switch (orientation)
                    {
                        case 2: image.RotateFlip(RotateFlipType.RotateNoneFlipX); break;
                        case 3: image.RotateFlip(RotateFlipType.Rotate180FlipNone); break;
                        case 4: image.RotateFlip(RotateFlipType.Rotate180FlipX); break;
                        case 5: image.RotateFlip(RotateFlipType.Rotate90FlipX); break;
                        case 6: image.RotateFlip(RotateFlipType.Rotate90FlipNone); break;
                        case 7: image.RotateFlip(RotateFlipType.Rotate270FlipX); break;
                        case 8: image.RotateFlip(RotateFlipType.Rotate270FlipNone); break;
                    }
                    return image;
                    }
                    catch { image.Dispose(); throw; }
                }
            }
            catch (ArgumentException) { }
            catch (ExternalException) { }
            catch (OutOfMemoryException) { }
            catch (IOException) { }
            return WindowsRasterDecoder.TryLoad(path, maxBox);
        }

        // Extraction native de la miniature embarquee dans un fichier Word (.docx / .docm)
        public static Bitmap TryExtractWordEmbeddedThumbnail(string docxPath)
        {
            try
            {
                using (FileStream fs = new FileStream(docxPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    return TryExtractWordEmbeddedThumbnail(fs);
            }
            catch { return null; }
        }

        public static Bitmap TryExtractWordEmbeddedThumbnail(Stream fs)
        {
            try
            {
                fs.Position = 0;
                using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read, true))
                {
                    ZipArchiveEntry entry = zip.GetEntry("docProps/thumbnail.jpeg") ??
                                            zip.GetEntry("docProps/thumbnail.jpg") ??
                                            zip.GetEntry("docProps/thumbnail.png");
                    if (entry == null || entry.Length <= 64 || entry.Length > 4 * 1024 * 1024) return null;
                    using (Stream s = entry.Open())
                    using (MemoryStream ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        ms.Position = 0;
                        using (Image img = Image.FromStream(ms, false, false))
                            return new Bitmap(img);
                    }
                }
            }
            catch { return null; }
        }

        // Extraction native Adobe Dimension (.dn) — fichier ou flux COM direct
        public static Bitmap TryExtractDimensionPreview(string dnPath, bool preferHighRes)
        {
            try
            {
                using (FileStream fs = new FileStream(dnPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    return TryExtractDimensionPreview(fs, preferHighRes);
            }
            catch { return null; }
        }

        public static Bitmap TryExtractDimensionPreview(Stream fs, bool preferHighRes)
        {
            try
            {
                fs.Position = 0;
                using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read, true))
                {
                    ZipArchiveEntry bestEntry = null;
                    int bestScore = int.MinValue;
                    long bestLen = -1;

                    for (int i = 0; i < zip.Entries.Count; i++)
                    {
                        ZipArchiveEntry e = zip.Entries[i];
                        string lower = e.FullName.ToLower().Replace('\\', '/');
                        if (!(lower.EndsWith(".png") || lower.EndsWith(".jpg") || lower.EndsWith(".jpeg")))
                            continue;
                        if (e.Length <= 128) continue;

                        int score = 0;
                        bool isTextureFolder =
                            lower.Contains("material") || lower.Contains("texture") ||
                            lower.Contains("decal") || lower.Contains("graphic") ||
                            lower.Contains("bump") || lower.Contains("roughness") ||
                            lower.Contains("normal") || lower.Contains("hdri") ||
                            lower.Contains("environment");

                        if (lower.Contains("preview") || lower.Contains("rendition") ||
                            lower.Contains("thumb") || lower.Contains("snapshot") ||
                            lower.Contains("poster"))
                        {
                            score += 1000;
                        }

                        if (!lower.Contains("/"))
                            score += 350;
                        else if (lower.StartsWith("rendition") || lower.StartsWith("thumb") || lower.StartsWith("meta"))
                            score += 250;

                        if (lower.EndsWith(".png")) score += 40;
                        if (isTextureFolder) score -= 900;

                        if (preferHighRes && lower.Contains("preview")) score += 80;
                        if (!preferHighRes && lower.Contains("thumb")) score += 80;

                        if (score > bestScore || (score == bestScore && e.Length > bestLen))
                        {
                            bestScore = score;
                            bestLen = e.Length;
                            bestEntry = e;
                        }
                    }

                    if (bestEntry != null && bestScore > -200)
                    {
                        using (Stream es = bestEntry.Open())
                        using (MemoryStream msZip = new MemoryStream())
                        {
                            es.CopyTo(msZip);
                            msZip.Position = 0;
                            using (Image imgZip = Image.FromStream(msZip, false, false))
                            {
                                return new Bitmap(imgZip);
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                fs.Position = 0;
                int maxScan = (int)Math.Min(fs.Length, 8 * 1024 * 1024);
                byte[] buf = new byte[maxScan];
                int read = fs.Read(buf, 0, maxScan);

                for (int i = 0; i <= read - 24; i++)
                {
                    if (buf[i] == 0x89 && buf[i + 1] == 0x50 && buf[i + 2] == 0x4E && buf[i + 3] == 0x47 &&
                        buf[i + 4] == 0x0D && buf[i + 5] == 0x0A && buf[i + 6] == 0x1A && buf[i + 7] == 0x0A)
                    {
                        for (int j = i + 16; j <= read - 8; j++)
                        {
                            if (buf[j] == 0x49 && buf[j + 1] == 0x45 && buf[j + 2] == 0x4E && buf[j + 3] == 0x44)
                            {
                                int pngLen = (j + 8) - i;
                                if (pngLen > 256)
                                {
                                    using (MemoryStream msBin = new MemoryStream(buf, i, pngLen))
                                    using (Image imgBin = Image.FromStream(msBin, false, false))
                                    {
                                        return new Bitmap(imgBin);
                                    }
                                }
                                break;
                            }
                        }
                    }
                }
            }
            catch { }

            return null;
        }

        // Extraction rapide (<3ms) de la miniature JPEG 8BIM dans un .psd — fichier ou flux COM direct
        public static Bitmap TryExtractPsdEmbeddedThumbnail(string psdPath)
        {
            try
            {
                using (FileStream fs = new FileStream(psdPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    return TryExtractPsdEmbeddedThumbnail(fs);
            }
            catch { return null; }
        }

        public static Bitmap TryExtractPsdEmbeddedThumbnail(Stream fs)
        {
            try
            {
                fs.Position = 0;
                using (BinaryReader br = new BinaryReader(fs, Encoding.UTF8, true))
                {
                    if (fs.Length < 34) return null;
                    byte[] sig = br.ReadBytes(4);
                    if (sig[0] != '8' || sig[1] != 'B' || sig[2] != 'P' || sig[3] != 'S') return null;

                    fs.Seek(26, SeekOrigin.Begin);
                    uint colorLen = ReadUInt32BE(br);
                    fs.Seek(colorLen, SeekOrigin.Current);

                    uint resLen = ReadUInt32BE(br);
                    long resEnd = fs.Position + resLen;
                    if (resEnd > fs.Length) resEnd = fs.Length;

                    while (fs.Position + 12 <= resEnd)
                    {
                        byte[] bSig = br.ReadBytes(4);
                        if (bSig.Length < 4 || bSig[0] != '8' || bSig[1] != 'B' || bSig[2] != 'I' || bSig[3] != 'M')
                            break;

                        ushort resId = ReadUInt16BE(br);
                        byte nameLen = br.ReadByte();
                        int padName = ((1 + nameLen) % 2 == 0) ? nameLen : (nameLen + 1);
                        if (padName > 0) fs.Seek(padName, SeekOrigin.Current);

                        uint dataSize = ReadUInt32BE(br);
                        long nextPos = fs.Position + dataSize + (dataSize % 2);

                        if (resId == 1036 && dataSize > 28)
                        {
                            fs.Seek(28, SeekOrigin.Current);
                            int jpgLen = (int)(dataSize - 28);
                            byte[] jpgBytes = br.ReadBytes(jpgLen);
                            using (MemoryStream ms = new MemoryStream(jpgBytes))
                            using (Image img = Image.FromStream(ms, false, false))
                            {
                                return new Bitmap(img);
                            }
                        }

                        if (nextPos > resEnd || nextPos <= fs.Position) break;
                        fs.Seek(nextPos, SeekOrigin.Begin);
                    }
                }
            }
            catch { }
            return null;
        }

        private static ushort ReadUInt16BE(BinaryReader br)
        {
            byte b1 = br.ReadByte();
            byte b2 = br.ReadByte();
            return (ushort)((b1 << 8) | b2);
        }

        private static uint ReadUInt32BE(BinaryReader br)
        {
            byte b1 = br.ReadByte();
            byte b2 = br.ReadByte();
            byte b3 = br.ReadByte();
            byte b4 = br.ReadByte();
            return ((uint)b1 << 24) | ((uint)b2 << 16) | ((uint)b3 << 8) | b4;
        }
    }
}
