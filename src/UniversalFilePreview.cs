using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;

namespace PhoenixVision
{
    public enum PreviewContentKind
    {
        None,
        Folder,
        FileInfo,
        Archive,
        Text,
        Office,
        Document,
        Image
    }

    public static class PreviewCapabilities
    {
        public static bool SupportsZoom(PreviewContentKind kind)
        {
            return kind == PreviewContentKind.Image ||
                kind == PreviewContentKind.Document ||
                kind == PreviewContentKind.Office ||
                kind == PreviewContentKind.Text;
        }

        public static bool SupportsTranslation(PreviewContentKind kind)
        {
            return kind == PreviewContentKind.Image ||
                kind == PreviewContentKind.Document ||
                kind == PreviewContentKind.Office ||
                kind == PreviewContentKind.Text;
        }

        public static bool SupportsLiveText(PreviewContentKind kind)
        {
            return SupportsTranslation(kind);
        }

        public static bool SupportsAutoOcr(PreviewContentKind kind)
        {
            return kind == PreviewContentKind.Image || kind == PreviewContentKind.Document;
        }

        public static bool SupportsRotation(PreviewContentKind kind)
        {
            return kind == PreviewContentKind.Image || kind == PreviewContentKind.Document;
        }

        public static PreviewContentKind ClassifyPathHint(string path, PhoenixConfig config)
        {
            if (string.IsNullOrWhiteSpace(path)) return PreviewContentKind.None;
            try { if (Directory.Exists(path)) return PreviewContentKind.Folder; } catch { }
            if (QuickViewDocuments.IsOfficeFile(path)) return PreviewContentKind.Office;
            if (QuickViewDocuments.IsTextFile(path)) return PreviewContentKind.Text;
            string ext = "";
            try { ext = (Path.GetExtension(path) ?? "").ToLowerInvariant(); } catch { }
            if (ext == ".pdf") return PreviewContentKind.Document;
            if (ext == ".ai" || ext == ".eps" || ext == ".psd" || ext == ".psb" || ext == ".dn")
                return (config == null || config.IsPreviewFileExtensionEnabled(path)) ? PreviewContentKind.Document : PreviewContentKind.FileInfo;
            if (ext == ".svg")
                return (config == null || config.IsPreviewFileExtensionEnabled(path)) ? PreviewContentKind.Document : PreviewContentKind.Text;
            if (PhoenixConfig.IsRasterPreviewFormat(path) || UniversalFilePreview.IsExtendedImageExtension(ext))
                return PreviewContentKind.Image;
            if (ext == ".tar" || UniversalFilePreview.IsZipArchiveExtension(ext))
                return PreviewContentKind.Archive;
            if (UniversalFilePreview.IsKnownTextExtension(ext))
                return PreviewContentKind.Text;
            return PreviewContentKind.FileInfo;
        }
    }

    // Aperçus locaux limités et fiche commune pour les formats sans moteur de rendu.
    public static class UniversalFilePreview
    {
        private static readonly Dictionary<string, string> Types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".pdf", "Document PDF|application/pdf" }, { ".txt", "Texte brut|text/plain" },
            { ".md", "Markdown|text/markdown" }, { ".csv", "Tableau CSV|text/csv" },
            { ".json", "Données JSON|application/json" }, { ".xml", "Document XML|application/xml" },
            { ".html", "Page HTML|text/html" }, { ".htm", "Page HTML|text/html" }, { ".css", "Feuille de style|text/css" },
            { ".js", "JavaScript|text/javascript" }, { ".ts", "TypeScript|text/plain" }, { ".py", "Python|text/plain" },
            { ".cs", "C#|text/plain" }, { ".cpp", "C++|text/plain" }, { ".java", "Java|text/plain" },
            { ".zip", "Archive ZIP|application/zip" }, { ".7z", "Archive 7-Zip|application/x-7z-compressed" },
            { ".rar", "Archive RAR|application/vnd.rar" }, { ".gz", "Archive GZIP|application/gzip" },
            { ".tar", "Archive TAR|application/x-tar" }, { ".epub", "Livre EPUB|application/epub+zip" },
            { ".docx", "Document Word|application/vnd.openxmlformats-officedocument.wordprocessingml.document" },
            { ".xlsx", "Classeur Excel|application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" },
            { ".pptx", "Présentation PowerPoint|application/vnd.openxmlformats-officedocument.presentationml.presentation" },
            { ".jpg", "Image JPEG|image/jpeg" }, { ".jpeg", "Image JPEG|image/jpeg" }, { ".png", "Image PNG|image/png" },
            { ".gif", "Image GIF|image/gif" }, { ".bmp", "Image BMP|image/bmp" }, { ".tif", "Image TIFF|image/tiff" },
            { ".tiff", "Image TIFF|image/tiff" }, { ".webp", "Image WebP|image/webp" }, { ".svg", "Image SVG|image/svg+xml" },
            { ".heic", "Image HEIC|image/heic" }, { ".avif", "Image AVIF|image/avif" }, { ".ico", "Icône Windows|image/vnd.microsoft.icon" },
            { ".mp3", "Audio MP3|audio/mpeg" }, { ".wav", "Audio WAV|audio/wav" }, { ".flac", "Audio FLAC|audio/flac" },
            { ".m4a", "Audio MPEG-4|audio/mp4" }, { ".ogg", "Audio Ogg|audio/ogg" },
            { ".mp4", "Vidéo MPEG-4|video/mp4" }, { ".mkv", "Vidéo Matroska|video/x-matroska" },
            { ".avi", "Vidéo AVI|video/x-msvideo" }, { ".mov", "Vidéo QuickTime|video/quicktime" },
            { ".webm", "Vidéo WebM|video/webm" }, { ".exe", "Application Windows|application/vnd.microsoft.portable-executable" },
            { ".dll", "Bibliothèque Windows|application/vnd.microsoft.portable-executable" },
            { ".psd", "Document Photoshop|image/vnd.adobe.photoshop" }, { ".ai", "Document Illustrator|application/postscript" },
            { ".eps", "Document EPS|application/postscript" },
            { ".doc", "Document Word classique|application/msword" }, { ".xls", "Classeur Excel classique|application/vnd.ms-excel" },
            { ".ppt", "Présentation PowerPoint classique|application/vnd.ms-powerpoint" }, { ".rtf", "Document RTF|application/rtf" },
            { ".odt", "Document OpenDocument|application/vnd.oasis.opendocument.text" },
            { ".ods", "Classeur OpenDocument|application/vnd.oasis.opendocument.spreadsheet" },
            { ".odp", "Présentation OpenDocument|application/vnd.oasis.opendocument.presentation" },
            { ".jar", "Archive Java|application/java-archive" }, { ".apk", "Application Android|application/vnd.android.package-archive" },
            { ".bz2", "Archive BZIP2|application/x-bzip2" }, { ".xz", "Archive XZ|application/x-xz" },
            { ".iso", "Image disque ISO|application/x-iso9660-image" }, { ".cbz", "Archive de bande dessinée|application/vnd.comicbook+zip" },
            { ".psb", "Document Photoshop grand format|" },
            { ".stl", "Modèle 3D STL|model/stl" }, { ".obj", "Modèle 3D OBJ|model/obj" },
            { ".gltf", "Modèle 3D glTF|model/gltf+json" }, { ".glb", "Modèle 3D GLB|model/gltf-binary" },
            { ".blend", "Projet Blender|" }, { ".dwg", "Dessin CAO DWG|image/vnd.dwg" },
            { ".dxf", "Dessin CAO DXF|image/vnd.dxf" }, { ".step", "Modèle CAO STEP|model/step" },
            { ".sqlite", "Base SQLite|application/vnd.sqlite3" }, { ".db", "Base de données|" },
            { ".mid", "Musique MIDI|audio/midi" }, { ".midi", "Musique MIDI|audio/midi" },
            { ".m4v", "Vidéo M4V|video/mp4" }, { ".mpeg", "Vidéo MPEG|video/mpeg" }, { ".flv", "Vidéo Flash|video/x-flv" },
            { ".yaml", "Données YAML|application/yaml" }, { ".yml", "Données YAML|application/yaml" },
            { ".toml", "Configuration TOML|application/toml" }, { ".ini", "Configuration INI|text/plain" },
            { ".log", "Journal texte|text/plain" }, { ".ps1", "Script PowerShell|text/plain" }
        };
        private static readonly HashSet<string> TextExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".txt", ".md", ".csv", ".tsv", ".json", ".jsonl", ".xml", ".yaml", ".yml", ".toml", ".ini", ".log",
            ".html", ".htm", ".css", ".scss", ".js", ".jsx", ".ts", ".tsx", ".cs", ".cpp", ".c", ".h", ".hpp",
            ".py", ".java", ".kt", ".go", ".rs", ".rb", ".php", ".sql", ".sh", ".ps1", ".bat", ".cmd",
            ".config", ".conf", ".properties", ".svg", ".tex", ".srt", ".vtt", ".env", ".gitignore"
        };
        private static readonly HashSet<string> ImageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".heic", ".heif", ".avif", ".jxl", ".ico", ".cur", ".tga", ".dds", ".exr", ".hdr", ".ppm",
            ".pgm", ".pbm", ".pcx", ".xpm", ".xbm", ".jp2", ".j2k"
        };
        private static readonly HashSet<string> ZipExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".zip", ".jar", ".epub", ".odt", ".ods", ".odp", ".xpi", ".cbz", ".apk" };

        public static bool IsKnownTextExtension(string ext) { return !string.IsNullOrEmpty(ext) && TextExtensions.Contains(ext); }
        public static bool IsExtendedImageExtension(string ext) { return !string.IsNullOrEmpty(ext) && ImageExtensions.Contains(ext); }
        public static bool IsZipArchiveExtension(string ext) { return !string.IsNullOrEmpty(ext) && ZipExtensions.Contains(ext); }

        private static string Extension(string path)
        {
            try { return (Path.GetExtension(path) ?? "").ToLowerInvariant(); } catch { return ""; }
        }
        private static string Name(string path)
        {
            try { return Path.GetFileName(path) ?? path; } catch { return path; }
        }
        private static byte[] ReadPrefix(string path, int limit)
        {
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] bytes = new byte[(int)Math.Min(limit, stream.Length)];
                int read = 0, n;
                while (read < bytes.Length && (n = stream.Read(bytes, read, bytes.Length - read)) > 0) read += n;
                if (read != bytes.Length) Array.Resize(ref bytes, read);
                return bytes;
            }
        }
        private static bool Starts(byte[] b, params byte[] prefix)
        {
            if (b == null || b.Length < prefix.Length) return false;
            for (int i = 0; i < prefix.Length; i++) if (b[i] != prefix[i]) return false;
            return true;
        }
        private static bool AsciiAt(byte[] b, int offset, string text)
        {
            if (b == null || offset < 0 || offset + text.Length > b.Length) return false;
            for (int i = 0; i < text.Length; i++) if (b[offset + i] != (byte)text[i]) return false;
            return true;
        }
        private static int BigEndian32(byte[] bytes, int offset)
        {
            if (offset < 0 || offset + 4 > bytes.Length) return 0;
            uint value = ((uint)bytes[offset] << 24) | ((uint)bytes[offset + 1] << 16) |
                ((uint)bytes[offset + 2] << 8) | bytes[offset + 3];
            return value > int.MaxValue ? 0 : (int)value;
        }
        private static string Signature(byte[] b)
        {
            if (Starts(b, 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a)) return "PNG";
            if (Starts(b, 0xff, 0xd8, 0xff)) return "JPEG";
            if (AsciiAt(b, 0, "GIF87a") || AsciiAt(b, 0, "GIF89a")) return "GIF";
            if (AsciiAt(b, 0, "BM")) return "BMP";
            if (Starts(b, 0x49, 0x49, 0x2a, 0) || Starts(b, 0x4d, 0x4d, 0, 0x2a)) return "TIFF";
            if (AsciiAt(b, 0, "RIFF") && AsciiAt(b, 8, "WEBP")) return "WebP";
            if (AsciiAt(b, 0, "RIFF") && AsciiAt(b, 8, "WAVE")) return "WAV";
            if (AsciiAt(b, 0, "RIFF") && AsciiAt(b, 8, "AVI ")) return "AVI";
            if (AsciiAt(b, 0, "%PDF-")) return "PDF";
            if (Starts(b, 0x50, 0x4b, 0x03, 0x04) || Starts(b, 0x50, 0x4b, 0x05, 0x06)) return "ZIP";
            if (Starts(b, 0x37, 0x7a, 0xbc, 0xaf, 0x27, 0x1c)) return "7-Zip";
            if (Starts(b, 0x52, 0x61, 0x72, 0x21, 0x1a, 0x07)) return "RAR";
            if (Starts(b, 0x1f, 0x8b)) return "GZIP";
            if (AsciiAt(b, 0, "fLaC")) return "FLAC";
            if (AsciiAt(b, 0, "OggS")) return "Ogg";
            if (AsciiAt(b, 0, "ID3")) return "Audio avec balise ID3";
            if (AsciiAt(b, 4, "ftyp")) return "Conteneur ISO Base Media";
            if (AsciiAt(b, 257, "ustar")) return "TAR";
            if (AsciiAt(b, 0, "8BPS")) return "Photoshop";
            if (Starts(b, 0xd0, 0xcf, 0x11, 0xe0, 0xa1, 0xb1, 0x1a, 0xe1)) return "Document composé Office";
            if (Starts(b, 0x4d, 0x5a)) return "Exécutable Windows";
            return "";
        }
        private static string DecodeText(byte[] bytes, bool knownText)
        {
            if (bytes == null || bytes.Length == 0) return knownText ? "" : null;
            try
            {
                if (Starts(bytes, 0xff, 0xfe, 0, 0)) return new UTF32Encoding(false, true).GetString(bytes, 4, (bytes.Length - 4) / 4 * 4);
                if (Starts(bytes, 0, 0, 0xfe, 0xff)) return new UTF32Encoding(true, true).GetString(bytes, 4, (bytes.Length - 4) / 4 * 4);
                if (Starts(bytes, 0xff, 0xfe)) return Encoding.Unicode.GetString(bytes, 2, (bytes.Length - 2) / 2 * 2);
                if (Starts(bytes, 0xfe, 0xff)) return Encoding.BigEndianUnicode.GetString(bytes, 2, (bytes.Length - 2) / 2 * 2);
                int start = Starts(bytes, 0xef, 0xbb, 0xbf) ? 3 : 0;
                int bad = 0;
                for (int i = start; i < bytes.Length; i++)
                {
                    if (bytes[i] == 0) return null;
                    if (bytes[i] < 32 && bytes[i] != 9 && bytes[i] != 10 && bytes[i] != 12 && bytes[i] != 13) bad++;
                }
                if (!knownText && bad > Math.Max(1, bytes.Length / 100)) return null;
                for (int trim = 0; trim <= 3 && bytes.Length - start - trim >= 0; trim++)
                {
                    try { return new UTF8Encoding(false, true).GetString(bytes, start, bytes.Length - start - trim); }
                    catch (DecoderFallbackException) { }
                }
                return knownText ? Encoding.GetEncoding(1252).GetString(bytes, start, bytes.Length - start) : null;
            }
            catch { return null; }
        }
        private static string[] TypeDescription(string path)
        {
            string ext = Extension(path), value;
            if (Types.TryGetValue(ext, out value)) return value.Split('|');
            return new string[] { ext.Length == 0 ? "Fichier sans extension" : "Fichier " + ext.ToUpperInvariant().TrimStart('.'), "" };
        }
        private static void Add(List<KeyValuePair<string, string>> facts, string label, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) facts.Add(new KeyValuePair<string, string>(label, value.Trim()));
        }
        public static List<KeyValuePair<string, string>> ReadFacts(string path)
        {
            var facts = new List<KeyValuePair<string, string>>();
            string[] type = TypeDescription(path);
            Add(facts, "Format", type[0]);
            Add(facts, "Extension", Extension(path).Length == 0 ? "Aucune" : Extension(path));
            Add(facts, "Type MIME", type[1]);
            try
            {
                FileInfo info = new FileInfo(path);
                Add(facts, "Taille", QuickViewDocuments.FormatSize(info.Length) + " (" + info.Length.ToString("N0", CultureInfo.CurrentCulture) + " octets)");
                Add(facts, "Création", info.CreationTime.ToString("g"));
                Add(facts, "Modification", info.LastWriteTime.ToString("g"));
                Add(facts, "Dernier accès", info.LastAccessTime.ToString("g"));
                Add(facts, "Attributs", info.Attributes.ToString());
            }
            catch { Add(facts, "État", "Propriétés du fichier indisponibles"); }
            try
            {
                byte[] bytes = ReadPrefix(path, 8192);
                string signature = Signature(bytes);
                if (signature.Length > 0) Add(facts, "Signature", signature);
                else if (DecodeText(bytes, false) != null && bytes.Length > 0) Add(facts, "Contenu détecté", "Texte");
                if (signature == "PNG")
                {
                    int width = BigEndian32(bytes, 16), height = BigEndian32(bytes, 20);
                    if (width > 0 && height > 0) Add(facts, "Dimensions", width + " × " + height + " px");
                }
                if (signature == "WAV")
                {
                    for (int offset = 12; offset + 8 <= bytes.Length;)
                    {
                        int size = BitConverter.ToInt32(bytes, offset + 4);
                        if (size < 0) break;
                        if (AsciiAt(bytes, offset, "fmt ") && size >= 16 && offset + 24 <= bytes.Length)
                        {
                            int channels = BitConverter.ToUInt16(bytes, offset + 10);
                            int rate = BitConverter.ToInt32(bytes, offset + 12);
                            int bits = BitConverter.ToUInt16(bytes, offset + 22);
                            if (channels > 0) Add(facts, "Canaux", channels.ToString());
                            if (rate > 0) Add(facts, "Fréquence", rate + " Hz");
                            if (bits > 0) Add(facts, "Résolution audio", bits + " bits");
                        }
                        if (AsciiAt(bytes, offset, "data")) break;
                        long next = (long)offset + 8 + size + (size & 1);
                        if (next > bytes.Length || next <= offset) break;
                        offset = (int)next;
                    }
                }
            }
            catch { }
            if (Extension(path) == ".exe" || Extension(path) == ".dll")
            {
                try
                {
                    FileVersionInfo version = FileVersionInfo.GetVersionInfo(path);
                    Add(facts, "Description", version.FileDescription);
                    Add(facts, "Éditeur", version.CompanyName);
                    Add(facts, "Produit", version.ProductName);
                    Add(facts, "Version", version.FileVersion);
                }
                catch { }
            }
            Add(facts, "Emplacement", path);
            return facts;
        }
        public static string FactsText(string path)
        {
            StringBuilder text = new StringBuilder(Name(path)).AppendLine();
            foreach (var fact in ReadFacts(path)) text.Append(fact.Key).Append(" : ").AppendLine(fact.Value);
            return text.ToString();
        }
        private static Bitmap Canvas(int maxBox)
        {
            int width = Math.Max(640, Math.Min(1600, maxBox));
            return new Bitmap(width, (int)(width * 0.68), PixelFormat.Format32bppArgb);
        }
        private static void DrawText(Graphics g, string text, Font font, Color color, RectangleF rect)
        {
            using (Brush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat())
            {
                format.Trimming = StringTrimming.EllipsisCharacter;
                format.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text ?? "", font, brush, rect, format);
            }
        }
        public static Bitmap RenderFacts(string path, int maxBox, bool dark,
            List<KeyValuePair<string, string>> extra, Bitmap thumbnail)
        {
            var facts = ReadFacts(path);
            if (extra != null) facts.AddRange(extra);
            Bitmap image = Canvas(maxBox);
            try
            {
                using (Graphics g = Graphics.FromImage(image))
                using (Font title = new Font("Segoe UI", 24, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font label = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font body = new Font("Segoe UI", 15, FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    g.ScaleTransform(image.Width / 1000f, image.Height / 680f);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(dark ? Color.FromArgb(20, 20, 25) : Color.FromArgb(245, 246, 250));
                    Color fg = dark ? Color.White : Color.FromArgb(28, 35, 48);
                    Color muted = dark ? Color.FromArgb(165, 170, 184) : Color.FromArgb(88, 98, 115);
                    using (Brush panel = new SolidBrush(dark ? Color.FromArgb(34, 34, 42) : Color.White))
                        g.FillRectangle(panel, 24, 24, 952, 632);
                    using (Brush accent = new SolidBrush(Color.FromArgb(229, 9, 20))) g.FillRectangle(accent, 24, 24, 72, 4);
                    DrawText(g, Name(path), title, fg, new RectangleF(48, 45, 900, 38));
                    DrawText(g, "Informations du fichier", label, muted, new RectangleF(48, 87, 900, 24));
                    int y = 130;
                    int left = 48;
                    if (thumbnail != null)
                    {
                        float scale = Math.Min(245f / thumbnail.Width, 200f / thumbnail.Height);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(thumbnail, 48, 134, thumbnail.Width * scale, thumbnail.Height * scale);
                        left = 315;
                    }
                    int maxRows = Math.Min(facts.Count, 15);
                    for (int i = 0; i < maxRows; i++)
                    {
                        var fact = facts[i];
                        DrawText(g, fact.Key, label, muted, new RectangleF(left, y, 148, 25));
                        DrawText(g, fact.Value, body, fg, new RectangleF(left + 150, y, 958 - left - 150, 25));
                        y += 33;
                    }
                }
                return image;
            }
            catch { image.Dispose(); return null; }
        }
        private static Bitmap RenderLines(string path, int maxBox, bool dark, string heading, List<string> lines)
        {
            Bitmap image = Canvas(maxBox);
            try
            {
                using (Graphics g = Graphics.FromImage(image))
                using (Font title = new Font("Segoe UI", 23, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font mono = new Font("Consolas", 15, FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    g.ScaleTransform(image.Width / 1000f, image.Height / 680f);
                    g.Clear(dark ? Color.FromArgb(22, 23, 29) : Color.FromArgb(250, 250, 252));
                    Color fg = dark ? Color.FromArgb(230, 232, 240) : Color.FromArgb(30, 37, 49);
                    DrawText(g, Name(path), title, fg, new RectangleF(32, 22, 930, 34));
                    DrawText(g, heading, mono, Color.FromArgb(210, 65, 65), new RectangleF(32, 62, 930, 24));
                    for (int i = 0; i < lines.Count && i < 23; i++)
                        DrawText(g, lines[i].Replace("\t", "    "), mono, fg, new RectangleF(32, 102 + 24 * i, 930, 23));
                }
                return image;
            }
            catch { image.Dispose(); return null; }
        }
        private static Bitmap RenderTar(string path, int page, int maxBox, bool dark, out int pages)
        {
            pages = 1;
            var entries = new List<string>();
            using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] header = new byte[512];
                while (entries.Count < 5000 && file.Position + 512 <= file.Length)
                {
                    int read = 0, n;
                    while (read < 512 && (n = file.Read(header, read, 512 - read)) > 0) read += n;
                    if (read != 512 || header[0] == 0) break;
                    string name = Encoding.UTF8.GetString(header, 0, 100).TrimEnd('\0');
                    string prefix = Encoding.UTF8.GetString(header, 345, 155).TrimEnd('\0');
                    if (prefix.Length > 0) name = prefix + "/" + name;
                    string octal = Encoding.ASCII.GetString(header, 124, 12).Trim('\0', ' ');
                    long size = 0;
                    try { if (octal.Length > 0) size = Convert.ToInt64(octal, 8); } catch { return null; }
                    if (size < 0 || size > file.Length - file.Position) return null;
                    entries.Add((header[156] == (byte)'5' ? "[Dossier] " : "") + name + "   " + QuickViewDocuments.FormatSize(size));
                    long skip = checked(((size + 511) / 512) * 512);
                    if (skip > file.Length - file.Position) break;
                    file.Seek(skip, SeekOrigin.Current);
                }
            }
            if (entries.Count == 0) return null;
            pages = Math.Max(1, (entries.Count + 22) / 23);
            int start = (Math.Max(1, Math.Min(page, pages)) - 1) * 23;
            return RenderLines(path, maxBox, dark, "Contenu de l’archive TAR", entries.GetRange(start, Math.Min(23, entries.Count - start)));
        }
        public static Bitmap TryRenderLocal(string path, int page, int maxBox, bool dark, out int pages)
        {
            PreviewContentKind kind;
            return TryRenderLocal(path, page, maxBox, dark, out pages, out kind);
        }
        public static Bitmap TryRenderLocal(string path, int page, int maxBox, bool dark, out int pages, out PreviewContentKind kind)
        {
            pages = 1;
            kind = PreviewContentKind.None;
            string ext = Extension(path);
            try
            {
                byte[] prefix = ReadPrefix(path, 65536);
                string signature = Signature(prefix);
                if (ext == ".tar" || signature == "TAR")
                {
                    Bitmap tar = RenderTar(path, page, maxBox, dark, out pages);
                    if (tar != null) kind = PreviewContentKind.Archive;
                    return tar;
                }
                if (ZipExtensions.Contains(ext) || signature == "ZIP")
                {
                    using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read))
                    {
                        if (stream.Length > 512L * 1024 * 1024) return null;
                        int total = Math.Min(5000, zip.Entries.Count);
                        pages = Math.Max(1, (total + 22) / 23);
                        int start = (Math.Max(1, Math.Min(page, pages)) - 1) * 23;
                        var lines = new List<string>();
                        for (int i = start; i < Math.Min(total, start + 23); i++)
                        {
                            ZipArchiveEntry entry = zip.Entries[i];
                            lines.Add((entry.FullName.EndsWith("/") ? "[Dossier] " : "") + entry.FullName +
                                "   " + (entry.FullName.EndsWith("/") ? "" : QuickViewDocuments.FormatSize(entry.Length)));
                        }
                        if (lines.Count == 0) lines.Add("Archive vide");
                        Bitmap zipBmp = RenderLines(path, maxBox, dark, "Contenu de l’archive", lines);
                        if (zipBmp != null) kind = PreviewContentKind.Archive;
                        return zipBmp;
                    }
                }
                if (signature == "PDF")
                {
                    pages = Math.Max(1, NativeWindowsPdfEngine.GetPageCount(path));
                    Bitmap pdf = NativeWindowsPdfEngine.RenderPageToBitmap(path, Math.Max(1, Math.Min(page, pages)), maxBox, 6000);
                    if (pdf != null) kind = PreviewContentKind.Document;
                    return pdf;
                }
                if (signature == "PNG" || signature == "JPEG" || signature == "GIF" || signature == "BMP" ||
                    signature == "TIFF" || signature == "WebP")
                {
                    Bitmap raster = WindowsRasterDecoder.TryLoad(path, maxBox);
                    if (raster != null) { kind = PreviewContentKind.Image; return raster; }
                }
                if (ImageExtensions.Contains(ext))
                {
                    Bitmap raster = WindowsRasterDecoder.TryLoad(path, maxBox);
                    if (raster != null) { kind = PreviewContentKind.Image; return raster; }
                    Bitmap doc = PhoenixConfig.RenderAnyDocumentAutonomous(path, 1, maxBox, false, 4500, true);
                    if (doc != null) kind = PreviewContentKind.Image;
                    return doc;
                }
                if (signature.Length > 0 && !TextExtensions.Contains(ext)) return null;
                string content = DecodeText(prefix, TextExtensions.Contains(ext));
                if (content == null) return null;
                string[] raw = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                pages = Math.Max(1, (raw.Length + 22) / 23);
                int first = (Math.Max(1, Math.Min(page, pages)) - 1) * 23;
                var result = new List<string>();
                for (int i = first; i < Math.Min(raw.Length, first + 23); i++)
                    result.Add((i + 1).ToString().PadLeft(4) + "  " + (raw[i].Length > 240 ? raw[i].Substring(0, 240) : raw[i]));
                Bitmap textBmp = RenderLines(path, maxBox, dark, "Aperçu du texte · jusqu’à 64 Ko", result);
                if (textBmp != null) kind = PreviewContentKind.Text;
                return textBmp;
            }
            catch { return null; }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSize { public int Width, Height; }
        [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(NativeSize size, uint flags, out IntPtr bitmap);
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
        private static void Release(object value)
        {
            if (value != null && Marshal.IsComObject(value)) try { Marshal.ReleaseComObject(value); } catch { }
        }
        private static void SaveShellThumbnail(string path, string output)
        {
            IShellItemImageFactory factory = null;
            IntPtr handle = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factory) < 0 || factory == null) return;
                if (factory.GetImage(new NativeSize { Width = 1000, Height = 700 }, 8 | 1, out handle) < 0 || handle == IntPtr.Zero) return;
                using (Bitmap image = Image.FromHbitmap(handle)) image.Save(output, ImageFormat.Png);
            }
            catch { }
            finally { if (handle != IntPtr.Zero) DeleteObject(handle); Release(factory); }
        }
        public static void RunShellWorker(string path, string directory)
        {
            Directory.CreateDirectory(directory);
            object shell = null, folder = null, item = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic app = shell;
                folder = app.Namespace(Path.GetDirectoryName(path));
                if (folder == null) throw new InvalidOperationException();
                dynamic ns = folder;
                item = ns.ParseName(Name(path));
                if (item == null) throw new InvalidOperationException();
                dynamic file = item;
                string[,] properties = {
                    { "System.ItemTypeText", "Type Windows" }, { "System.MIMEType", "Type MIME Windows" },
                    { "System.Title", "Titre" }, { "System.Author", "Auteur" }, { "System.Subject", "Sujet" },
                    { "System.FileDescription", "Description" }, { "System.Music.Artist", "Artiste" },
                    { "System.Music.AlbumTitle", "Album" }, { "System.Media.Duration", "Durée" },
                    { "System.Video.FrameWidth", "Largeur vidéo" }, { "System.Video.FrameHeight", "Hauteur vidéo" },
                    { "System.Image.HorizontalSize", "Largeur image" }, { "System.Image.VerticalSize", "Hauteur image" },
                    { "System.Photo.DateTaken", "Date de prise de vue" }, { "System.Document.PageCount", "Pages" },
                    { "System.Document.WordCount", "Mots" }
                };
                using (XmlWriter writer = XmlWriter.Create(Path.Combine(directory, "properties.xml")))
                {
                    writer.WriteStartElement("properties");
                    for (int i = 0; i < properties.GetLength(0); i++)
                    {
                        try
                        {
                            object value = file.ExtendedProperty(properties[i, 0]);
                            string text = value is string[] ? string.Join(", ", (string[])value) :
                                value is DateTime ? ((DateTime)value).ToString("g") : Convert.ToString(value, CultureInfo.CurrentCulture);
                            if (properties[i, 0] == "System.Media.Duration" && value != null)
                            {
                                long ticks;
                                if (long.TryParse(text, out ticks) && ticks > 0) text = TimeSpan.FromTicks(ticks).ToString(@"hh\:mm\:ss");
                            }
                            if (string.IsNullOrWhiteSpace(text) || text == "0") continue;
                            writer.WriteStartElement("property");
                            writer.WriteAttributeString("name", properties[i, 1]);
                            writer.WriteString(text.Length > 500 ? text.Substring(0, 500) : text);
                            writer.WriteEndElement();
                        }
                        catch { }
                    }
                    writer.WriteEndElement();
                }
            }
            catch { }
            finally { Release(item); Release(folder); Release(shell); }
            SaveShellThumbnail(path, Path.Combine(directory, "thumbnail.png"));
        }
        public static Bitmap TryShellEnrichment(string executable, string path, int maxBox, bool dark, Func<bool> cancelled)
        {
            string directory = Path.Combine(Path.GetTempPath(), "PhoenixPreview_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(directory);
                ProcessStartInfo start = new ProcessStartInfo(executable,
                    "/file-details \"" + path + "\" \"" + directory + "\"")
                { UseShellExecute = false, CreateNoWindow = true };
                using (Process process = Process.Start(start))
                {
                    Stopwatch timer = Stopwatch.StartNew();
                    while (!process.WaitForExit(100))
                    {
                        if ((cancelled != null && cancelled()) || timer.ElapsedMilliseconds > 5000)
                        {
                            try { process.Kill(); process.WaitForExit(1000); } catch { }
                            if (cancelled != null && cancelled()) return null;
                            break;
                        }
                    }
                }
                if (cancelled != null && cancelled()) return null;
                var extra = new List<KeyValuePair<string, string>>();
                string xml = Path.Combine(directory, "properties.xml");
                if (File.Exists(xml) && new FileInfo(xml).Length <= 65536)
                {
                    try
                    {
                        XmlDocument doc = new XmlDocument();
                        doc.XmlResolver = null;
                        doc.Load(xml);
                        foreach (XmlElement element in doc.SelectNodes("/properties/property"))
                            extra.Add(new KeyValuePair<string, string>(element.GetAttribute("name"), element.InnerText));
                    }
                    catch (XmlException) { }
                }
                Bitmap thumb = null;
                try
                {
                    string png = Path.Combine(directory, "thumbnail.png");
                    if (File.Exists(png) && new FileInfo(png).Length < 16000000)
                        using (Image image = Image.FromFile(png)) thumb = new Bitmap(image);
                    if (thumb == null && extra.Count == 0) return null;
                    return RenderFacts(path, maxBox, dark, extra, thumb);
                }
                finally { if (thumb != null) thumb.Dispose(); }
            }
            catch { return null; }
            finally { try { if (Directory.Exists(directory)) Directory.Delete(directory, true); } catch { } }
        }
    }
}
