using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using ComStream = System.Runtime.InteropServices.ComTypes.IStream;

[assembly: AssemblyTitle("Phoenix Vision Thumbnail Extension")]
[assembly: AssemblyDescription("Extension de vignettes 100% autonome AI/EPS/SVG/PSD/PDF/DN/Word")]
[assembly: AssemblyCompany("AMRANI Hani")]
[assembly: AssemblyProduct("Phoenix Vision")]
[assembly: AssemblyCopyright("Copyright (c) 2026 AMRANI Hani")]
[assembly: AssemblyVersion("7.1.0.0")]
[assembly: AssemblyFileVersion("7.1.0.0")]

namespace PhoenixVision
{
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("b7d14566-0509-4cce-a71f-0a554233bd9b")]
    public interface IInitializeWithFile
    {
        [PreserveSig]
        int Initialize([MarshalAs(UnmanagedType.LPWStr)] string pszFilePath, uint grfMode);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("e357fccd-a995-4576-b01f-234630154e96")]
    public interface IThumbnailProvider
    {
        [PreserveSig]
        int GetThumbnail(uint cx, out IntPtr phbmp, out uint pdwAlpha);
    }

    [ComVisible(true)]
    [Guid("C66A9E12-4F8B-4D3A-9E71-5B2C8D4A6600")]
    [ClassInterface(ClassInterfaceType.None)]
    public class PhoenixThumbProvider : IInitializeWithStream, IInitializeWithFile, IThumbnailProvider
    {
        private const int S_OK = 0;
        private const int E_FAIL = unchecked((int)0x80004005);

        private string _filePath;
        private ComStream _stream;
        private readonly object _sync = new object();

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors;
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

        public int Initialize(string pszFilePath, uint grfMode)
        {
            _filePath = pszFilePath;
            _stream = null;
            return S_OK;
        }

        public int Initialize(ComStream stream, uint grfMode)
        {
            if (stream == null) return unchecked((int)0x80070057);
            _stream = stream;
            _filePath = null;
            return S_OK;
        }

        private static string GetThumbCachePath(string filePath, int boxPx)
        {
            string dir = PhoenixConfig.SharedCacheDir;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            FileInfo fi = new FileInfo(filePath);
            string key = "thumb66|" + filePath.ToLowerInvariant() + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks + "|" + boxPx;
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(key));
                string hex = BitConverter.ToString(hash).Replace("-", "");
                return Path.Combine(dir, "th_" + hex + ".jpg");
            }
        }

        public int GetThumbnail(uint cx, out IntPtr phbmp, out uint pdwAlpha)
        {
            lock (_sync)
            {
                phbmp = IntPtr.Zero;
                pdwAlpha = 2;
                string temp = null;
                try
                {
                    if (_stream != null)
                    {
                        PhoenixConfig cfg = PhoenixConfig.LoadCached();
                        if (!cfg.ExplorerThumbsEnabled) return E_FAIL;

                        int box = Math.Max(cfg.ThumbBoxPx > 0 ? cfg.ThumbBoxPx : 256, (int)Math.Min(cx, 512u));
                        string detectedExt = ThumbnailStream.DetectExtensionFromStream(_stream);

                        // Si Ghostscript n'est pas present, tenter le moteur natif Windows.Data.Pdf sur flux direct
                        if ((detectedExt == ".pdf" || detectedExt == ".ai") && (cfg.EnablePDF || cfg.EnableAI) &&
                            string.IsNullOrEmpty(PhoenixConfig.FindOptionalGhostscript()))
                        {
                            using (Stream input = new ThumbnailStream.ReadStream(_stream))
                            using (Bitmap pdf = NativeWindowsPdfEngine.RenderPageToBitmap(input, 1, box, 12000))
                            {
                                if (pdf != null) return MakeThumbnailDib(pdf, cx, out phbmp, out pdwAlpha);
                            }
                        }

                        if ((detectedExt == ".eps" || detectedExt == ".ai") && cfg.EnableAI)
                        {
                            using (Stream input = new ThumbnailStream.ReadStream(_stream))
                            using (Bitmap preview = NativeGraphicDecoders.TryExtractEpsEmbeddedPreview(input, box))
                            {
                                if (preview != null) return MakeThumbnailDib(preview, cx, out phbmp, out pdwAlpha);
                            }
                        }

                        if ((detectedExt == ".psd" || detectedExt == ".psb") && cfg.EnablePSD)
                        {
                            using (Stream input = new ThumbnailStream.ReadStream(_stream))
                            using (Bitmap psdThumb = PhoenixConfig.TryExtractPsdEmbeddedThumbnail(input))
                            {
                                if (psdThumb != null) return MakeThumbnailDib(psdThumb, cx, out phbmp, out pdwAlpha);
                            }
                        }

                        if (detectedExt == ".dn" && cfg.EnableDimension)
                        {
                            using (Stream input = new ThumbnailStream.ReadStream(_stream))
                            using (Bitmap dnThumb = PhoenixConfig.TryExtractDimensionPreview(input, false))
                            {
                                if (dnThumb != null) return MakeThumbnailDib(dnThumb, cx, out phbmp, out pdwAlpha);
                            }
                            return E_FAIL;
                        }

                        if ((detectedExt == ".docx" || detectedExt == ".docm") && cfg.EnableWord)
                        {
                            using (Stream input = new ThumbnailStream.ReadStream(_stream))
                            using (Bitmap wordThumb = PhoenixConfig.TryExtractWordEmbeddedThumbnail(input))
                            {
                                if (wordThumb != null) return MakeThumbnailDib(wordThumb, cx, out phbmp, out pdwAlpha);
                            }
                        }

                        // Repli fichier temporaire (PSD sans 8BIM, Word sans miniature embarquee, SVG, etc.)
                        temp = ThumbnailStream.CopyToTemp(_stream, (long)cfg.MaxThumbFileMB * 1024L * 1024L);
                        if (temp == null) return E_FAIL;
                        _filePath = temp;
                    }
                    return RenderThumbnail(cx, out phbmp, out pdwAlpha, _stream == null);
                }
                catch (Exception ex)
                {
                    PhoenixConfig.LogThumb("ERR flux : " + ex.Message);
                    return E_FAIL;
                }
                finally
                {
                    if (temp != null) try { File.Delete(temp); } catch { }
                    if (_stream != null) _filePath = null;
                }
            }
        }

        private static int MakeThumbnailDib(Bitmap image, uint cx, out IntPtr bitmap, out uint alpha)
        {
            bitmap = IntPtr.Zero;
            alpha = 2;
            int box = (int)Math.Max(32u, Math.Min(cx, 512u));
            float scale = Math.Min((float)box / image.Width, (float)box / image.Height);
            if (scale > 1.0f && image.Width >= 64 && image.Height >= 64)
            {
                scale = Math.Min(scale, 2.0f);
            }
            int width = Math.Max(32, (int)Math.Round(image.Width * scale));
            int height = Math.Max(32, (int)Math.Round(image.Height * scale));
            using (Bitmap result = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
            {
                using (Graphics graphics = Graphics.FromImage(result))
                {
                    graphics.Clear(Color.White);
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.CompositingQuality = CompositingQuality.HighQuality;
                    graphics.DrawImage(image, 0, 0, width, height);
                }
                bitmap = Create32BitDibSection(result);
                return bitmap == IntPtr.Zero ? E_FAIL : S_OK;
            }
        }

        private int RenderThumbnail(uint cx, out IntPtr phbmp, out uint pdwAlpha, bool useCache)
        {
            phbmp = IntPtr.Zero;
            pdwAlpha = 2;

            if (string.IsNullOrEmpty(_filePath) || !File.Exists(_filePath))
                return E_FAIL;

            PhoenixConfig cfg = PhoenixConfig.LoadCached();
            if (!cfg.IsThumbExtensionEnabled(_filePath))
                return E_FAIL;

            try
            {
                long maxBytes = (long)cfg.MaxThumbFileMB * 1024L * 1024L;
                FileInfo fi = new FileInfo(_filePath);
                if (maxBytes > 0 && fi.Length > maxBytes)
                {
                    PhoenixConfig.LogThumb("IGNORE (>" + cfg.MaxThumbFileMB + " Mo) : " + fi.Name);
                    return E_FAIL;
                }
            }
            catch { }

            int maxDim = (int)Math.Max(32, Math.Min(cx, 512));
            int renderBox = Math.Max(maxDim, cfg.ThumbBoxPx > 0 ? cfg.ThumbBoxPx : 256);
            string ext = Path.GetExtension(_filePath).ToLowerInvariant();

            Semaphore slotSem = null;
            bool slotAcquired = false;

            try
            {
                Bitmap rawBitmap = null;

                if (ext == ".dn")
                {
                    rawBitmap = PhoenixConfig.TryExtractDimensionPreview(_filePath, false);
                }
                else if (ext == ".psd" || ext == ".psb")
                {
                    rawBitmap = PhoenixConfig.TryExtractPsdEmbeddedThumbnail(_filePath);
                }
                else if (ext == ".docx" || ext == ".docm")
                {
                    rawBitmap = PhoenixConfig.TryExtractWordEmbeddedThumbnail(_filePath);
                }

                string cachedThumb = null;
                if (rawBitmap == null && cfg.EnableCache && useCache)
                {
                    try
                    {
                        cachedThumb = GetThumbCachePath(_filePath, renderBox);
                        if (File.Exists(cachedThumb))
                        {
                            using (FileStream fsCache = new FileStream(cachedThumb, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                            using (Image imgCache = Image.FromStream(fsCache, false, false))
                            {
                                rawBitmap = new Bitmap(imgCache);
                            }
                        }
                    }
                    catch { rawBitmap = null; }
                }

                if (rawBitmap == null && ext != ".dn")
                {
                    int maxSlots = Math.Max(1, Math.Min(6, cfg.MaxConcurrentThumbs));
                    try
                    {
                        bool createdNew;
                        slotSem = new Semaphore(maxSlots, maxSlots, "Local\\PhoenixVision_ThumbRenderSlots_v66", out createdNew);
                        slotAcquired = slotSem.WaitOne(6500);
                    }
                    catch
                    {
                        slotAcquired = true;
                    }

                    if (!slotAcquired)
                    {
                        return E_FAIL;
                    }

                    if (ext == ".docx" || ext == ".docm")
                    {
                        int pageCount;
                        List<string> dummyItems;
                        rawBitmap = QuickViewDocuments.Render(_filePath, 1, Math.Max(640, renderBox), out pageCount, out dummyItems);
                    }
                    else
                    {
                        rawBitmap = PhoenixConfig.RenderAnyDocumentAutonomous(_filePath, 1, renderBox, false, 12000);
                    }

                    if (rawBitmap != null && cfg.EnableCache && useCache && !string.IsNullOrEmpty(cachedThumb))
                    {
                        try { rawBitmap.Save(cachedThumb, ImageFormat.Jpeg); }
                        catch { }
                    }
                }

                if (rawBitmap == null)
                {
                    PhoenixConfig.LogThumb("ECHEC rendu natif : " + Path.GetFileName(_filePath));
                    return E_FAIL;
                }

                using (rawBitmap)
                {
                    int hr = MakeThumbnailDib(rawBitmap, cx, out phbmp, out pdwAlpha);
                    if (hr == S_OK)
                    {
                        PhoenixConfig.LogThumb("OK (" + ext + ") : " + Path.GetFileName(_filePath));
                    }
                    return hr;
                }
            }
            catch (Exception ex)
            {
                PhoenixConfig.LogThumb("ERR " + Path.GetFileName(_filePath) + " : " + ex.Message);
            }
            finally
            {
                if (slotSem != null)
                {
                    if (slotAcquired)
                    {
                        try { slotSem.Release(); } catch { }
                    }
                    try { slotSem.Dispose(); } catch { }
                }
            }

            return E_FAIL;
        }

        private static IntPtr Create32BitDibSection(Bitmap bmp)
        {
            BITMAPINFO bmi = new BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            bmi.bmiHeader.biWidth = bmp.Width;
            bmi.bmiHeader.biHeight = -bmp.Height;
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = 0;

            IntPtr bits;
            IntPtr hDib = CreateDIBSection(IntPtr.Zero, ref bmi, 0, out bits, IntPtr.Zero, 0);
            if (hDib == IntPtr.Zero || bits == IntPtr.Zero) return IntPtr.Zero;

            Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int rowBytes = bmp.Width * 4;
                byte[] buffer = new byte[rowBytes];
                for (int y = 0; y < bmp.Height; y++)
                {
                    IntPtr srcPtr = new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride);
                    IntPtr dstPtr = new IntPtr(bits.ToInt64() + (long)y * rowBytes);
                    Marshal.Copy(srcPtr, buffer, 0, rowBytes);
                    Marshal.Copy(buffer, 0, dstPtr, rowBytes);
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }

            return hDib;
        }
    }
}
