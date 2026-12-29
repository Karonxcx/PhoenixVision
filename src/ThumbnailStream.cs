using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace PhoenixVision
{
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("b824b49d-22ac-4161-ac8a-9916e8fa3f7f")]
    public interface IInitializeWithStream
    {
        [PreserveSig]
        int Initialize(IStream stream, uint mode);
    }

    internal static class ThumbnailStream
    {
        internal sealed class ReadStream : Stream
        {
            private readonly IStream source;
            private IntPtr scratch = Marshal.AllocCoTaskMem(8);
            public ReadStream(IStream source) { this.source = source; }
            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return true; } }
            public override bool CanWrite { get { return false; } }
            public override long Length
            {
                get { System.Runtime.InteropServices.ComTypes.STATSTG stat; source.Stat(out stat, 1); return stat.cbSize; }
            }
            public override long Position
            {
                get { return Seek(0, SeekOrigin.Current); }
                set { Seek(value, SeekOrigin.Begin); }
            }
            public override int Read(byte[] buffer, int offset, int count)
            {
                if (count == 0) return 0;
                byte[] target = offset == 0 ? buffer : new byte[count];
                Marshal.WriteInt32(scratch, 0);
                source.Read(target, count, scratch);
                int read = Marshal.ReadInt32(scratch);
                if (read < 0 || read > count) throw new IOException("Lecture de flux invalide.");
                if (offset != 0) Buffer.BlockCopy(target, 0, buffer, offset, read);
                return read;
            }
            public override long Seek(long offset, SeekOrigin origin)
            {
                source.Seek(offset, (int)origin, scratch);
                return Marshal.ReadInt64(scratch);
            }
            public override void Flush() { }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
            protected override void Dispose(bool disposing)
            {
                if (scratch != IntPtr.Zero) { Marshal.FreeCoTaskMem(scratch); scratch = IntPtr.Zero; }
                base.Dispose(disposing);
            }
        }

        internal static string DetectExtensionFromStream(IStream stream)
        {
            try
            {
                System.Runtime.InteropServices.ComTypes.STATSTG stat;
                stream.Stat(out stat, 0);
                string ext = Path.GetExtension(stat.pwcsName ?? "").ToLowerInvariant();
                if (ext == ".pdf" || ext == ".ai" || ext == ".eps" || ext == ".svg" ||
                    ext == ".psd" || ext == ".psb" || ext == ".dn" || ext == ".docx" || ext == ".docm")
                    return ext;
            }
            catch { }

            try
            {
                using (ReadStream rs = new ReadStream(stream))
                {
                    rs.Position = 0;
                    int toRead = (int)Math.Min(65536L, Math.Max(0L, rs.Length));
                    if (toRead <= 0) return null;
                    byte[] head = new byte[toRead];
                    int length = 0, r;
                    while (length < head.Length && (r = rs.Read(head, length, head.Length - length)) > 0) length += r;
                    rs.Position = 0;
                    return ClassifyHeaderBytes(head, length, rs);
                }
            }
            catch { return null; }
        }

        private static string ClassifyHeaderBytes(byte[] head, int length, Stream seekableStream)
        {
            if (length >= 4)
            {
                if (head[0] == 0xC5 && head[1] == 0xD0 && head[2] == 0xD3 && head[3] == 0xC6) return ".eps";
                if (head[0] == '8' && head[1] == 'B' && head[2] == 'P' && head[3] == 'S')
                    return length > 5 && head[5] == 2 ? ".psb" : ".psd";
                if (head[0] == 'P' && head[1] == 'K')
                {
                    return ClassifyZipStream(seekableStream);
                }
            }
            for (int i = 0; i + 5 <= length; i++)
                if (head[i] == '%' && head[i + 1] == 'P' && head[i + 2] == 'D' && head[i + 3] == 'F' && head[i + 4] == '-') return ".pdf";
            string text = Encoding.UTF8.GetString(head, 0, Math.Min(length, 4096));
            if (text.IndexOf("<svg", StringComparison.OrdinalIgnoreCase) >= 0) return ".svg";
            if (text.StartsWith("%!PS", StringComparison.Ordinal)) return ".eps";
            return null;
        }

        private static string ClassifyZipStream(Stream stream)
        {
            try
            {
                stream.Position = 0;
                using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read, true))
                {
                    if (zip.GetEntry("word/document.xml") != null) return ".docx";
                    if (zip.GetEntry("xl/workbook.xml") != null) return ".xlsx";
                    if (zip.GetEntry("ppt/presentation.xml") != null) return ".pptx";
                }
                return ".dn";
            }
            catch { return ".dn"; }
            finally { try { stream.Position = 0; } catch { } }
        }

        private static string Extension(string path, IStream stream)
        {
            try
            {
                System.Runtime.InteropServices.ComTypes.STATSTG stat;
                stream.Stat(out stat, 0);
                string ext = Path.GetExtension(stat.pwcsName ?? "").ToLowerInvariant();
                if (ext == ".pdf" || ext == ".ai" || ext == ".eps" || ext == ".svg" ||
                    ext == ".psd" || ext == ".psb" || ext == ".dn" || ext == ".docx" || ext == ".docm") return ext;
            }
            catch { }
            using (FileStream file = File.OpenRead(path))
            {
                byte[] head = new byte[Math.Min(65536, (int)Math.Min(Int32.MaxValue, file.Length))];
                int length = 0, read;
                while (length < head.Length && (read = file.Read(head, length, head.Length - length)) > 0) length += read;
                return ClassifyHeaderBytes(head, length, file);
            }
        }

        internal static string CopyToTemp(IStream stream, long maxBytes)
        {
            string temp = Path.Combine(Path.GetTempPath(), "PhoenixThumb_" + Guid.NewGuid().ToString("N") + ".tmp");
            IntPtr count = Marshal.AllocCoTaskMem(4);
            try
            {
                try { stream.Seek(0, 0, IntPtr.Zero); } catch { }
                byte[] buffer = new byte[65536];
                long total = 0;
                using (FileStream file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    while (true)
                    {
                        Marshal.WriteInt32(count, 0);
                        stream.Read(buffer, buffer.Length, count);
                        int read = Marshal.ReadInt32(count);
                        if (read <= 0) break;
                        if (read > buffer.Length || (maxBytes > 0 && total + read > maxBytes)) throw new IOException("Flux trop volumineux.");
                        file.Write(buffer, 0, read);
                        total += read;
                    }
                }
                string ext = Extension(temp, stream);
                if (ext == null) return null;
                string result = Path.ChangeExtension(temp, ext);
                File.Move(temp, result);
                return result;
            }
            finally
            {
                Marshal.FreeCoTaskMem(count);
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            }
        }
    }
}
