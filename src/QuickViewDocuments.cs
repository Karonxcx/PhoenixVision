using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace PhoenixVision
{
    // Aperçus locaux des dossiers et des documents Open XML.
    public static class QuickViewDocuments
    {
        private const int FolderWidth = 1120, FolderHeight = 760, FolderItemsPerPage = 12;
        private const int WordWidth = 900, WordHeight = 1180, SheetWidth = 1200, SheetHeight = 850;
        private const int SlideWidth = 1200, SlideHeight = 675;
        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, List<Page>> Cache = new Dictionary<string, List<Page>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Queue<string> CacheOrder = new Queue<string>();

        private sealed class Line
        {
            public string Text;
            public float Y, Size, ImageWidth, ImageHeight;
            public bool Bold;
            public byte[] Image;
        }
        private sealed class Row
        {
            public int Number;
            public Dictionary<int, string> Cells = new Dictionary<int, string>();
        }
        private sealed class Page
        {
            public string Title;
            public bool Sheet, Slide;
            public Color Background = Color.White;
            public int FirstColumn, SlideHeight = 675;
            public List<Line> Lines = new List<Line>();
            public List<Row> Rows = new List<Row>();
            public List<SlideShape> Shapes = new List<SlideShape>();
        }
        private sealed class SlideShape
        {
            public RectangleF Bounds;
            public string Text;
            public float FontSize;
            public bool Bold;
            public byte[] Image;
            public Color Color = Color.FromArgb(30, 39, 52);
        }

        public sealed class FolderStats
        {
            public long TotalBytes;
            public int TotalFiles;
            public int TotalSubfolders;
            public int DirectFiles;
            public int DirectSubfolders;
            public bool Complete;
            public bool Truncated;
            public string TypeBreakdown = "";
            public DateTime Created;
            public DateTime Modified;
        }

        public static FolderStats ComputeFolderStats(string path, Func<bool> isCancelled)
        {
            FolderStats stats = new FolderStats();
            try
            {
                DirectoryInfo root = new DirectoryInfo(path);
                stats.Created = root.CreationTime;
                stats.Modified = root.LastWriteTime;

                int countPdf = 0, countAi = 0, countPsd = 0, countDn = 0, countOffice = 0, countImg = 0, countOther = 0;
                Queue<DirectoryInfo> queue = new Queue<DirectoryInfo>();
                queue.Enqueue(root);

                int scanned = 0;
                long startTick = Environment.TickCount;
                bool isRoot = true;

                while (queue.Count > 0)
                {
                    if (isCancelled != null && isCancelled()) return stats;
                    if (scanned >= 50000 || Math.Abs(Environment.TickCount - startTick) > 3000)
                    {
                        stats.Truncated = true;
                        break;
                    }

                    DirectoryInfo current = queue.Dequeue();
                    try
                    {
                        foreach (FileSystemInfo entry in current.EnumerateFileSystemInfos())
                        {
                            if (isCancelled != null && isCancelled()) return stats;
                            scanned++;
                            if (scanned > 50000 || ((scanned & 127) == 0 &&
                                Math.Abs(Environment.TickCount - startTick) > 3000))
                            { stats.Truncated = true; break; }

                            DirectoryInfo sub = entry as DirectoryInfo;
                            if (sub != null)
                            {
                                stats.TotalSubfolders++;
                                if (isRoot) stats.DirectSubfolders++;
                                // Eviter les boucles sur les liens symboliques / jonctions
                                if ((sub.Attributes & FileAttributes.ReparsePoint) == 0)
                                    queue.Enqueue(sub);
                            }
                            else
                            {
                                FileInfo fi = entry as FileInfo;
                                if (fi != null)
                                {
                                    stats.TotalFiles++;
                                    if (isRoot) stats.DirectFiles++;
                                    try { stats.TotalBytes += fi.Length; } catch { }

                                    string ext = fi.Extension.ToLowerInvariant();
                                    if (ext == ".pdf") countPdf++;
                                    else if (ext == ".ai" || ext == ".eps" || ext == ".svg") countAi++;
                                    else if (ext == ".psd" || ext == ".psb") countPsd++;
                                    else if (ext == ".dn") countDn++;
                                    else if (ext == ".docx" || ext == ".docm" || ext == ".xlsx" || ext == ".xlsm" || ext == ".pptx" || ext == ".pptm") countOffice++;
                                    else if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".bmp" || ext == ".gif" || ext == ".webp" || ext == ".tif" || ext == ".tiff") countImg++;
                                    else countOther++;
                                }
                            }
                        }
                    }
                    catch (UnauthorizedAccessException) { }
                    catch (IOException) { }
                    isRoot = false;
                }

                List<string> parts = new List<string>();
                if (countPdf > 0) parts.Add(countPdf + " PDF");
                if (countAi > 0) parts.Add(countAi + " AI/Vect.");
                if (countPsd > 0) parts.Add(countPsd + " PSD");
                if (countDn > 0) parts.Add(countDn + " Dimension");
                if (countOffice > 0) parts.Add(countOffice + " Office");
                if (countImg > 0) parts.Add(countImg + " Images");
                if (countOther > 0) parts.Add(countOther + " Autres");
                stats.TypeBreakdown = parts.Count > 0 ? string.Join("  •  ", parts.ToArray()) : "Aucun fichier";
                stats.Complete = true;
            }
            catch { }
            return stats;
        }

        public static string GetFolderInfoSummaryText(string path, FolderStats stats)
        {
            if (string.IsNullOrEmpty(path)) return "";
            StringBuilder sb = new StringBuilder();
            string name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar));
            sb.AppendLine("Dossier : " + (string.IsNullOrEmpty(name) ? path : name));
            sb.AppendLine("Chemin  : " + path);
            if (stats != null && stats.Complete)
            {
                sb.AppendLine("Taille  : " + FormatSize(stats.TotalBytes) + (stats.Truncated ? " (partiel)" : ""));
                sb.AppendLine("Contenu : " + stats.TotalSubfolders + " dossier(s), " + stats.TotalFiles + " fichier(s)");
                if (!string.IsNullOrEmpty(stats.TypeBreakdown)) sb.AppendLine("Types   : " + stats.TypeBreakdown);
                sb.AppendLine("Créé le : " + stats.Created.ToString("dd/MM/yyyy HH:mm"));
                sb.AppendLine("Modifié : " + stats.Modified.ToString("dd/MM/yyyy HH:mm"));
            }
            return sb.ToString().TrimEnd();
        }

        public static bool IsOfficeFile(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".docx" || ext == ".docm" || ext == ".xlsx" || ext == ".xlsm" || ext == ".pptx" || ext == ".pptm";
        }

        public static bool IsTextFile(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".txt" || ext == ".md" || ext == ".csv";
        }

        public static bool IsQuickViewPath(string path)
        {
            return IsOfficeFile(path) || IsTextFile(path) || Directory.Exists(path);
        }

        public static string GetPageText(string path, int number)
        {
            try
            {
                if (!IsOfficeFile(path) && !IsTextFile(path)) return "";
                List<Page> pages = GetPages(path);
                if (pages.Count == 0) return "";
                Page page = pages[Math.Max(0, Math.Min(pages.Count - 1, number - 1))];
                StringBuilder result = new StringBuilder();
                if (page.Slide)
                {
                    foreach (SlideShape shape in page.Shapes)
                        if (!string.IsNullOrEmpty(shape.Text)) result.AppendLine(shape.Text);
                }
                else if (!page.Sheet)
                {
                    foreach (Line line in page.Lines) result.AppendLine(line.Text);
                }
                else
                {
                    foreach (Row row in page.Rows)
                    {
                        for (int col = page.FirstColumn; col < page.FirstColumn + 8; col++)
                        {
                            if (col > page.FirstColumn) result.Append('\t');
                            string value;
                            if (row.Cells.TryGetValue(col, out value)) result.Append(value);
                        }
                        result.AppendLine();
                    }
                }
                return result.ToString().TrimEnd();
            }
            catch (IOException) { return ""; }
            catch (InvalidDataException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
            catch (XmlException) { return ""; }
        }

        public static int FolderItemIndex(PointF point, Size imageSize)
        {
            if (imageSize.Width <= 0 || imageSize.Height <= 0) return -1;
            float x = point.X * FolderWidth / imageSize.Width;
            float y = point.Y * FolderHeight / imageSize.Height;
            if (x < 32 || y < 236) return -1;
            int col = (int)((x - 32) / 266), row = (int)((y - 236) / 158);
            if (col >= 4 || row >= 3 || x - 32 - col * 266 >= 254 || y - 236 - row * 158 >= 144) return -1;
            return row * 4 + col;
        }

        public static Bitmap Render(string path, int pageNumber, int maxBox, out int pageCount, out List<string> folderItems)
        {
            return Render(path, pageNumber, maxBox, null, false, out pageCount, out folderItems);
        }

        public static Bitmap Render(string path, int pageNumber, int maxBox, FolderStats stats, bool darkTheme, out int pageCount, out List<string> folderItems)
        {
            pageCount = 1;
            folderItems = null;
            try
            {
                if (Directory.Exists(path))
                    return RenderFolder(path, pageNumber, maxBox, stats, darkTheme, true, out pageCount, out folderItems);
                if (!IsOfficeFile(path) && !IsTextFile(path)) return null;
                List<Page> pages = GetPages(path);
                if (pages == null || pages.Count == 0) return null;
                pageCount = pages.Count;
                Page page = pages[Math.Max(0, Math.Min(pageCount - 1, pageNumber - 1))];
                int width = page.Slide ? SlideWidth : page.Sheet ? SheetWidth : WordWidth;
                int height = page.Slide ? page.SlideHeight : page.Sheet ? SheetHeight : WordHeight;
                Bitmap bitmap = CreateCanvas(width, height, maxBox);
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.ScaleTransform((float)bitmap.Width / width, (float)bitmap.Height / height);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.White);
                    if (page.Slide) DrawSlide(g, page);
                    else if (page.Sheet) DrawSheet(g, page, pageNumber, pageCount);
                    else DrawWord(g, page, pageNumber, pageCount);
                }
                return bitmap;
            }
            catch (IOException) { return null; }
            catch (InvalidDataException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (XmlException) { return null; }
            catch (ArgumentException) { return null; }
        }

        private static Bitmap CreateCanvas(int width, int height, int maxBox)
        {
            int box = Math.Max(640, Math.Min(2000, maxBox));
            float scale = (float)box / Math.Max(width, height);
            return new Bitmap(Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)), PixelFormat.Format32bppArgb);
        }

        private static void Text(Graphics g, string value, float x, float y, float w, float h, float size, Color color, bool bold)
        {
            using (Font font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (Brush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat())
            {
                format.Trimming = StringTrimming.EllipsisCharacter;
                format.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(value ?? "", font, brush, new RectangleF(x, y, w, h), format);
            }
        }

        private static string EntryText(ZipArchive zip, string name)
        {
            ZipArchiveEntry entry = zip.GetEntry(name);
            if (entry == null || entry.Length > 24 * 1024 * 1024) return null;
            using (Stream stream = entry.Open())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
                return reader.ReadToEnd();
        }

        private static XmlDocument LoadXml(ZipArchive zip, string name)
        {
            string text = EntryText(zip, name);
            if (text == null) return null;
            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            doc.LoadXml(text);
            return doc;
        }

        private static List<Page> GetPages(string path)
        {
            FileInfo info = new FileInfo(path);
            string key = info.FullName + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
            lock (CacheLock)
            {
                List<Page> cached;
                if (Cache.TryGetValue(key, out cached)) return cached;
            }
            List<Page> pages;
            if (IsTextFile(path)) pages = ReadPlainText(path);
            else using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                string ext = info.Extension.ToLowerInvariant();
                if (ext == ".docx" || ext == ".docm") pages = ReadWord(zip);
                else if (ext == ".pptx" || ext == ".pptm") pages = ReadPresentation(zip);
                else pages = ReadWorkbook(zip);
            }
            lock (CacheLock)
            {
                if (!Cache.ContainsKey(key))
                {
                    while (CacheOrder.Count >= 3) Cache.Remove(CacheOrder.Dequeue());
                    Cache[key] = pages;
                    CacheOrder.Enqueue(key);
                }
            }
            return pages;
        }

        private static string WordText(XmlNode node)
        {
            StringBuilder text = new StringBuilder();
            XmlNodeList parts = node.SelectNodes(".//*[local-name()='t' or local-name()='tab' or local-name()='br']");
            foreach (XmlNode part in parts)
                text.Append(part.LocalName == "tab" ? "    " : part.LocalName == "br" ? "\n" : part.InnerText);
            return text.ToString();
        }

        private static int FitText(Graphics g, Font font, string text, int start, float width)
        {
            int remaining = text.Length - start;
            int low = 1, high = Math.Min(16, remaining), best = 1;
            while (high < remaining &&
                g.MeasureString(text.Substring(start, high), font, Int32.MaxValue, StringFormat.GenericTypographic).Width <= width)
            {
                best = high;
                low = high + 1;
                high = Math.Min(remaining, high * 2);
            }
            while (low <= high)
            {
                int mid = low + (high - low) / 2;
                if (g.MeasureString(text.Substring(start, mid), font, Int32.MaxValue, StringFormat.GenericTypographic).Width <= width)
                { best = mid; low = mid + 1; }
                else high = mid - 1;
            }
            if (start + best < text.Length && Char.IsHighSurrogate(text[start + best - 1])) best--;
            return Math.Max(1, best);
        }

        private static List<Page> ReadWord(ZipArchive zip)
        {
            List<Page> pages = new List<Page>();
            XmlDocument doc = LoadXml(zip, "word/document.xml");
            if (doc == null) return pages;
            XmlNode body = doc.SelectSingleNode("//*[local-name()='body']");
            if (body == null) return pages;
            Dictionary<string, string> assets = Relationships(zip, "word/document.xml");
            long imageBytes = 0;
            Page page = new Page { Title = "Document Word" };
            pages.Add(page);
            float y = 92;
            int totalChars = 0;
            using (Bitmap measure = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(measure))
            {
                foreach (XmlNode block in body.ChildNodes)
                {
                    if (block.LocalName != "p" && block.LocalName != "tbl") continue;
                    bool table = block.LocalName == "tbl";
                    List<string> texts = new List<string>();
                    if (table)
                    {
                        foreach (XmlNode row in block.SelectNodes("./*[local-name()='tr']"))
                        {
                            List<string> cells = new List<string>();
                            foreach (XmlNode cell in row.SelectNodes("./*[local-name()='tc']")) cells.Add(WordText(cell));
                            texts.Add(string.Join("  |  ", cells.ToArray()));
                        }
                    }
                    else texts.Add(WordText(block));
                    XmlNode style = block.SelectSingleNode("./*[local-name()='pPr']/*[local-name()='pStyle']");
                    string styleName = style == null || style.Attributes == null ? "" : style.Attributes[0].Value;
                    bool heading = styleName.StartsWith("Heading", StringComparison.OrdinalIgnoreCase) || styleName == "Title";
                    float size = heading ? 29 : 20;
                    using (Font font = new Font("Segoe UI", size, heading ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                    {
                        foreach (string raw in texts)
                        {
                            totalChars += raw.Length;
                            if (totalChars > 2000000 || pages.Count >= 500) return pages;
                            string[] paragraphs = raw.Replace("\r", "").Split('\n');
                            foreach (string paragraph in paragraphs)
                            {
                                int start = 0;
                                do
                                {
                                    int count = paragraph.Length == 0 ? 0 : FitText(g, font, paragraph, start, 756);
                                    if (start + count < paragraph.Length)
                                    {
                                        int space = paragraph.LastIndexOf(' ', start + count - 1, count);
                                        if (space > start) count = space - start;
                                    }
                                    if (y + size * 1.5f > 1100)
                                    {
                                        if (pages.Count >= 500) return pages;
                                        page = new Page { Title = "Document Word" };
                                        pages.Add(page);
                                        y = 92;
                                    }
                                    page.Lines.Add(new Line { Text = paragraph.Substring(start, count), Y = y, Size = size, Bold = heading });
                                    y += size * 1.4f;
                                    start += count;
                                    while (start < paragraph.Length && paragraph[start] == ' ') start++;
                                } while (start < paragraph.Length);
                            }
                            y += heading ? 14 : 8;
                        }
                    }
                    foreach (XmlNode blip in block.SelectNodes(".//*[local-name()='blip']"))
                    {
                        string target;
                        if (!assets.TryGetValue(LocalAttribute(blip, "embed") ?? "", out target)) continue;
                        float imageW, imageH;
                        byte[] image = ReadImage(zip, target, ref imageBytes, out imageW, out imageH);
                        if (image == null) continue;
                        float scale = Math.Min(1, Math.Min(756 / imageW, 360 / imageH));
                        imageW *= scale; imageH *= scale;
                        if (y + imageH + 12 > 1100)
                        {
                            if (pages.Count >= 500) return pages;
                            page = new Page { Title = "Document Word" };
                            pages.Add(page);
                            y = 92;
                        }
                        page.Lines.Add(new Line { Image = image, Y = y, ImageWidth = imageW, ImageHeight = imageH });
                        y += imageH + 12;
                    }
                }
            }
            return pages;
        }

        private static void DrawWord(Graphics g, Page page, int number, int count)
        {
            Text(g, page.Title == "Texte" ? "APERÇU TEXTE" : "APERÇU WORD", 72, 32, 400, 28, 15, Color.SlateGray, true);
            using (Pen pen = new Pen(Color.FromArgb(220, 226, 234))) g.DrawLine(pen, 72, 67, 828, 67);
            foreach (Line line in page.Lines)
            {
                if (line.Image != null) DrawImageBytes(g, line.Image, new RectangleF(72, line.Y, line.ImageWidth, line.ImageHeight));
                else Text(g, line.Text, 72, line.Y, 756, line.Size * 1.55f, line.Size, Color.FromArgb(30, 39, 52), line.Bold);
            }
            Text(g, "Page " + number + " / " + count, 72, 1135, 756, 28, 16, Color.SlateGray, false);
        }

        private static List<Page> ReadPlainText(string path)
        {
            char[] buffer = new char[8192];
            StringBuilder content = new StringBuilder();
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
            {
                int length;
                while (content.Length < 2000000 &&
                    (length = reader.Read(buffer, 0, Math.Min(buffer.Length, 2000000 - content.Length))) > 0)
                    content.Append(buffer, 0, length);
            }
            string[] paragraphs = content.ToString().Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "    ").Split('\n');
            List<Page> pages = new List<Page>();
            Page page = new Page { Title = "Texte" };
            pages.Add(page);
            float y = 92;
            using (Bitmap measure = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(measure))
            using (Font font = new Font("Consolas", 19, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                foreach (string paragraph in paragraphs)
                {
                    int start = 0;
                    do
                    {
                        int count = paragraph.Length == 0 ? 0 : FitText(g, font, paragraph, start, 756);
                        if (y + 28 > 1100)
                        {
                            if (pages.Count >= 500) return pages;
                            page = new Page { Title = "Texte" };
                            pages.Add(page);
                            y = 92;
                        }
                        page.Lines.Add(new Line { Text = paragraph.Substring(start, count), Y = y, Size = 19 });
                        y += 27;
                        start += count;
                    } while (start < paragraph.Length);
                }
            }
            return pages;
        }

        private static int ColumnNumber(string reference)
        {
            int col = 0;
            foreach (char c in reference.ToUpperInvariant())
            {
                if (c < 'A' || c > 'Z') break;
                col = col * 26 + c - 'A' + 1;
                if (col > 64) return 65;
            }
            return col;
        }

        private static string ColumnName(int number)
        {
            string name = "";
            while (number > 0) { number--; name = (char)('A' + number % 26) + name; number /= 26; }
            return name;
        }

        private sealed class NumberFormat
        {
            public int Id;
            public string Code;
        }

        private static List<NumberFormat> ReadNumberFormats(ZipArchive zip)
        {
            List<NumberFormat> formats = new List<NumberFormat>();
            XmlDocument styles = LoadXml(zip, "xl/styles.xml");
            if (styles == null) return formats;
            Dictionary<int, string> custom = new Dictionary<int, string>();
            foreach (XmlNode item in styles.SelectNodes("//*[local-name()='numFmts']/*[local-name()='numFmt']"))
            {
                int id;
                if (int.TryParse(LocalAttribute(item, "numFmtId"), out id)) custom[id] = LocalAttribute(item, "formatCode") ?? "";
            }
            foreach (XmlNode item in styles.SelectNodes("//*[local-name()='cellXfs']/*[local-name()='xf']"))
            {
                int id;
                if (!int.TryParse(LocalAttribute(item, "numFmtId"), out id)) id = 0;
                string code;
                custom.TryGetValue(id, out code);
                formats.Add(new NumberFormat { Id = id, Code = code });
            }
            return formats;
        }

        private static string FormatNumber(string value, NumberFormat format, bool date1904)
        {
            double number;
            if (format == null || !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) ||
                double.IsNaN(number) || double.IsInfinity(number)) return value;
            int id = format.Id;
            string code = FormatTokens(format.Code);
            bool percent = id == 9 || id == 10 || code.IndexOf('%') >= 0;
            if (percent)
            {
                int dot = code.IndexOf('.');
                int decimals = id == 10 ? 2 : 0;
                if (dot >= 0)
                {
                    decimals = 0;
                    for (int i = dot + 1; i < code.Length && (code[i] == '0' || code[i] == '#'); i++) decimals++;
                }
                return (number * 100).ToString("F" + Math.Min(6, decimals), CultureInfo.CurrentCulture) + " %";
            }
            bool date = (id >= 14 && id <= 17) || id == 22 || code.IndexOf('y') >= 0 || code.IndexOf('d') >= 0 || code.IndexOf("mmm", StringComparison.Ordinal) >= 0;
            bool time = (id >= 18 && id <= 22) || (id >= 45 && id <= 47) || code.IndexOf('h') >= 0 || code.IndexOf('s') >= 0;
            if (date || time)
            {
                try
                {
                    if (!date1904 && date && number >= 60 && number < 61) return "29/02/1900";
                    DateTime dt = date1904 ? new DateTime(1904, 1, 1).AddDays(number) :
                        DateTime.FromOADate(number < 60 && number >= 0 ? number + 1 : number);
                    return dt.ToString(date && time ? "dd/MM/yyyy HH:mm:ss" : date ? "dd/MM/yyyy" : "HH:mm:ss", CultureInfo.InvariantCulture);
                }
                catch (ArgumentException) { return value; }
                catch (OverflowException) { return value; }
            }
            if (id == 1 || id == 3) return number.ToString(id == 3 ? "N0" : "F0", CultureInfo.CurrentCulture);
            if (id == 2 || id == 4) return number.ToString(id == 4 ? "N2" : "F2", CultureInfo.CurrentCulture);
            return value;
        }

        private static string FormatTokens(string format)
        {
            if (string.IsNullOrEmpty(format)) return "";
            StringBuilder result = new StringBuilder();
            for (int i = 0; i < format.Length; i++)
            {
                char c = format[i];
                if (c == '"')
                {
                    while (++i < format.Length && format[i] != '"') { }
                }
                else if (c == '[')
                {
                    int end = format.IndexOf(']', i + 1);
                    if (end < 0) break;
                    string token = format.Substring(i + 1, end - i - 1).ToLowerInvariant();
                    if (token == "h" || token == "m" || token == "s") result.Append(token);
                    i = end;
                }
                else if (c == '\\' || c == '_' || c == '*') i++;
                else
                {
                    result.Append(char.ToLowerInvariant(c));
                    if (c == ';') break;
                }
            }
            return result.ToString();
        }

        private static Dictionary<string, string> Relationships(ZipArchive zip, string part)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            int slash = part.LastIndexOf('/');
            string relPart = part.Substring(0, slash + 1) + "_rels/" + part.Substring(slash + 1) + ".rels";
            XmlDocument doc = LoadXml(zip, relPart);
            if (doc == null) return result;
            foreach (XmlNode rel in doc.SelectNodes("//*[local-name()='Relationship']"))
            {
                if (rel.Attributes == null || rel.Attributes["Id"] == null || rel.Attributes["Target"] == null) continue;
                Uri uri;
                if (Uri.TryCreate(new Uri("http://local/" + part), rel.Attributes["Target"].Value, out uri) && uri.Host == "local")
                    result[rel.Attributes["Id"].Value] = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
            }
            return result;
        }

        private static byte[] ReadImage(ZipArchive zip, string part, ref long total, out float width, out float height)
        {
            width = height = 0;
            ZipArchiveEntry entry = zip.GetEntry(part);
            if (entry == null || entry.Length > 8 * 1024 * 1024 || total + entry.Length > 48 * 1024 * 1024) return null;
            try
            {
                byte[] bytes;
                using (Stream stream = entry.Open())
                using (MemoryStream memory = new MemoryStream())
                { stream.CopyTo(memory); bytes = memory.ToArray(); }
                using (MemoryStream memory = new MemoryStream(bytes))
                using (Image image = Image.FromStream(memory))
                {
                    if ((long)image.Width * image.Height > 24000000) return null;
                    width = image.Width; height = image.Height;
                }
                total += bytes.Length;
                return bytes;
            }
            catch (ArgumentException) { return null; }
            catch (OutOfMemoryException) { return null; }
        }

        private static void DrawImageBytes(Graphics g, byte[] bytes, RectangleF bounds)
        {
            try
            {
                using (MemoryStream stream = new MemoryStream(bytes))
                using (Image image = Image.FromStream(stream))
                    if ((long)image.Width * image.Height <= 24000000) g.DrawImage(image, bounds);
            }
            catch (ArgumentException) { }
            catch (OutOfMemoryException) { }
        }

        private static string LocalAttribute(XmlNode node, string name)
        {
            if (node != null && node.Attributes != null)
                foreach (XmlAttribute attr in node.Attributes) if (attr.LocalName == name) return attr.Value;
            return null;
        }

        private static string RelationshipId(XmlNode node)
        {
            if (node != null && node.Attributes != null)
                foreach (XmlAttribute attr in node.Attributes)
                    if (attr.LocalName == "id" && attr.NamespaceURI.Length > 0) return attr.Value;
            return null;
        }

        private static Color SlideColor(XmlNode node, Color fallback)
        {
            string value = LocalAttribute(node, "val");
            int rgb;
            if (value != null && value.Length == 6 &&
                int.TryParse(value, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out rgb))
                return Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
            return fallback;
        }

        private static List<Page> ReadPresentation(ZipArchive zip)
        {
            List<Page> pages = new List<Page>();
            XmlDocument presentation = LoadXml(zip, "ppt/presentation.xml");
            if (presentation == null) return pages;
            Dictionary<string, string> slides = Relationships(zip, "ppt/presentation.xml");
            XmlNode size = presentation.SelectSingleNode("//*[local-name()='sldSz']");
            float cx, cy;
            if (!float.TryParse(LocalAttribute(size, "cx"), out cx) || cx <= 0) cx = 12192000;
            if (!float.TryParse(LocalAttribute(size, "cy"), out cy) || cy <= 0) cy = 6858000;
            long imageBytes = 0;
            foreach (XmlNode id in presentation.SelectNodes("//*[local-name()='sldId']"))
            {
                string part;
                if (!slides.TryGetValue(RelationshipId(id) ?? "", out part)) continue;
                XmlDocument slide = LoadXml(zip, part);
                if (slide == null) continue;
                Dictionary<string, string> assets = Relationships(zip, part);
                Page page = new Page { Slide = true, Title = "Diapositive" };
                page.SlideHeight = (int)Math.Max(400, Math.Min(1600, SlideWidth * cy / cx));
                page.Background = SlideColor(slide.SelectSingleNode("//*[local-name()='bg']/*[local-name()='bgPr']/*[local-name()='solidFill']/*[local-name()='srgbClr']"), Color.White);
                XmlNode tree = slide.SelectSingleNode("//*[local-name()='spTree']");
                if (tree != null)
                {
                    int index = 0;
                    foreach (XmlNode node in tree.ChildNodes)
                    {
                        if (node.LocalName != "sp" && node.LocalName != "pic") continue;
                        XmlNode transform = node.SelectSingleNode("./*[local-name()='spPr']/*[local-name()='xfrm']");
                        XmlNode off = transform == null ? null : transform.SelectSingleNode("./*[local-name()='off']");
                        XmlNode ext = transform == null ? null : transform.SelectSingleNode("./*[local-name()='ext']");
                        float x, y, w, h;
                        if (!float.TryParse(LocalAttribute(off, "x"), out x) ||
                            !float.TryParse(LocalAttribute(off, "y"), out y) ||
                            !float.TryParse(LocalAttribute(ext, "cx"), out w) ||
                            !float.TryParse(LocalAttribute(ext, "cy"), out h) || w <= 0 || h <= 0)
                        {
                            x = cx * 0.06f; y = cy * (0.07f + index * 0.12f); w = cx * 0.88f; h = cy * 0.11f;
                        }
                        SlideShape shape = new SlideShape {
                            Bounds = new RectangleF(x * SlideWidth / cx, y * page.SlideHeight / cy, w * SlideWidth / cx, h * page.SlideHeight / cy),
                            FontSize = 25
                        };
                        if (node.LocalName == "pic")
                        {
                            XmlNode blip = node.SelectSingleNode(".//*[local-name()='blip']");
                            string asset;
                            if (assets.TryGetValue(LocalAttribute(blip, "embed") ?? "", out asset))
                            {
                                ZipArchiveEntry entry = zip.GetEntry(asset);
                                if (entry != null && entry.Length <= 8 * 1024 * 1024 && imageBytes + entry.Length <= 48 * 1024 * 1024)
                                {
                                    using (Stream stream = entry.Open())
                                    using (MemoryStream memory = new MemoryStream())
                                    { stream.CopyTo(memory); shape.Image = memory.ToArray(); imageBytes += entry.Length; }
                                }
                            }
                        }
                        else
                        {
                            StringBuilder text = new StringBuilder();
                            foreach (XmlNode paragraph in node.SelectNodes(".//*[local-name()='txBody']/*[local-name()='p']"))
                            {
                                if (text.Length > 0) text.AppendLine();
                                text.Append(WordText(paragraph));
                            }
                            shape.Text = text.ToString();
                            XmlNode style = node.SelectSingleNode(".//*[local-name()='rPr']");
                            float font;
                            if (float.TryParse(LocalAttribute(style, "sz"), out font))
                                shape.FontSize = Math.Max(12, Math.Min(80, font / 100 * 12700 * SlideWidth / cx));
                            shape.Bold = LocalAttribute(style, "b") == "1";
                            shape.Color = SlideColor(node.SelectSingleNode(".//*[local-name()='rPr']/*[local-name()='solidFill']/*[local-name()='srgbClr']"), shape.Color);
                        }
                        if (shape.Image != null || !string.IsNullOrEmpty(shape.Text)) page.Shapes.Add(shape);
                        index++;
                    }
                }
                pages.Add(page);
                if (pages.Count >= 300) break;
            }
            return pages;
        }

        private static void DrawSlide(Graphics g, Page page)
        {
            g.Clear(page.Background);
            foreach (SlideShape shape in page.Shapes)
            {
                if (shape.Image != null)
                {
                    DrawImageBytes(g, shape.Image, shape.Bounds);
                }
                else
                {
                    using (Font font = new Font("Segoe UI", shape.FontSize, shape.Bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                    using (Brush brush = new SolidBrush(shape.Color))
                    using (StringFormat format = new StringFormat())
                    {
                        format.Trimming = StringTrimming.EllipsisWord;
                        g.DrawString(shape.Text, font, brush, shape.Bounds, format);
                    }
                }
            }
        }

        private static List<Page> ReadWorkbook(ZipArchive zip)
        {
            List<Page> pages = new List<Page>();
            XmlDocument workbook = LoadXml(zip, "xl/workbook.xml");
            XmlDocument rels = LoadXml(zip, "xl/_rels/workbook.xml.rels");
            if (workbook == null || rels == null) return pages;
            XmlNode properties = workbook.SelectSingleNode("//*[local-name()='workbookPr']");
            string epoch = LocalAttribute(properties, "date1904");
            bool date1904 = epoch == "1" || epoch == "true";
            List<NumberFormat> formats = ReadNumberFormats(zip);
            Dictionary<string, string> targets = new Dictionary<string, string>();
            foreach (XmlNode rel in rels.SelectNodes("//*[local-name()='Relationship']"))
            {
                if (rel.Attributes == null || rel.Attributes["Id"] == null || rel.Attributes["Target"] == null) continue;
                string target = rel.Attributes["Target"].Value;
                Uri uri;
                if (Uri.TryCreate(new Uri("http://local/xl/workbook.xml"), target, out uri) && uri.Host == "local")
                    targets[rel.Attributes["Id"].Value] = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
            }
            List<string> strings = new List<string>();
            XmlDocument shared = LoadXml(zip, "xl/sharedStrings.xml");
            if (shared != null)
                foreach (XmlNode si in shared.SelectNodes("//*[local-name()='si']")) strings.Add(WordText(si));
            foreach (XmlNode sheet in workbook.SelectNodes("//*[local-name()='sheet']"))
            {
                if (sheet.Attributes == null) continue;
                string title = sheet.Attributes["name"] == null ? "Feuille" : sheet.Attributes["name"].Value;
                string id = null;
                foreach (XmlAttribute attr in sheet.Attributes) if (attr.LocalName == "id") id = attr.Value;
                string target;
                if (id == null || !targets.TryGetValue(id, out target)) continue;
                XmlDocument sheetDoc = LoadXml(zip, target);
                if (sheetDoc == null) continue;
                List<Row> rows = new List<Row>();
                int maxCol = 1, fallbackRow = 0;
                foreach (XmlNode rowNode in sheetDoc.SelectNodes("//*[local-name()='sheetData']/*[local-name()='row']"))
                {
                    fallbackRow++;
                    int number;
                    if (rowNode.Attributes == null || rowNode.Attributes["r"] == null ||
                        !int.TryParse(rowNode.Attributes["r"].Value, out number)) number = fallbackRow;
                    Row row = new Row { Number = number };
                    int fallbackCol = 0;
                    foreach (XmlNode cell in rowNode.SelectNodes("./*[local-name()='c']"))
                    {
                        string reference = cell.Attributes == null || cell.Attributes["r"] == null ? "" : cell.Attributes["r"].Value;
                        int col = reference.Length == 0 ? fallbackCol + 1 : ColumnNumber(reference);
                        fallbackCol = col;
                        if (col < 1 || col > 64) continue;
                        string type = cell.Attributes == null || cell.Attributes["t"] == null ? "" : cell.Attributes["t"].Value;
                        XmlNode v = cell.SelectSingleNode("./*[local-name()='v']");
                        string value = v == null ? "" : v.InnerText;
                        if (type == "s")
                        {
                            int index;
                            value = int.TryParse(value, out index) && index >= 0 && index < strings.Count ? strings[index] : "";
                        }
                        else if (type == "inlineStr") value = WordText(cell);
                        else if (type == "b") value = value == "1" ? "VRAI" : "FAUX";
                        else if ((type == "" || type == "n") && value.Length > 0)
                        {
                            int style;
                            if (int.TryParse(LocalAttribute(cell, "s"), out style) && style >= 0 && style < formats.Count)
                                value = FormatNumber(value, formats[style], date1904);
                        }
                        if (value.Length == 0)
                        {
                            XmlNode formula = cell.SelectSingleNode("./*[local-name()='f']");
                            if (formula != null) value = "=" + formula.InnerText;
                        }
                        if (value.Length > 0)
                        {
                            row.Cells[col] = value.Length > 300 ? value.Substring(0, 300) : value;
                            maxCol = Math.Max(maxCol, col);
                        }
                    }
                    if (row.Cells.Count > 0) rows.Add(row);
                    if (rows.Count >= 5000) break;
                }
                int rowPages = Math.Max(1, (rows.Count + 24) / 25);
                for (int r = 0; r < rowPages; r++)
                    for (int col = 1; col <= maxCol; col += 8)
                    {
                        Page page = new Page { Title = title, Sheet = true, FirstColumn = col };
                        for (int i = r * 25; i < Math.Min(rows.Count, (r + 1) * 25); i++) page.Rows.Add(rows[i]);
                        pages.Add(page);
                        if (pages.Count >= 1600) return pages;
                    }
            }
            return pages;
        }

        private static void DrawSheet(Graphics g, Page page, int number, int count)
        {
            Text(g, "EXCEL  /  " + page.Title, 30, 22, 1100, 38, 26, Color.FromArgb(25, 105, 72), true);
            float left = 64, top = 104, colW = 140, rowH = 27;
            using (Pen grid = new Pen(Color.FromArgb(213, 221, 226)))
            using (Brush header = new SolidBrush(Color.FromArgb(235, 244, 239)))
            {
                g.FillRectangle(header, 26, top, 8 * colW + 38, rowH);
                for (int c = 0; c < 8; c++)
                {
                    float x = left + c * colW;
                    Text(g, ColumnName(page.FirstColumn + c), x + 5, top + 3, colW - 10, rowH, 15, Color.DarkSlateGray, true);
                    g.DrawLine(grid, x, top, x, top + (page.Rows.Count + 1) * rowH);
                }
                for (int r = 0; r < page.Rows.Count; r++)
                {
                    float y = top + (r + 1) * rowH;
                    Row row = page.Rows[r];
                    Text(g, row.Number.ToString(), 29, y + 3, 32, rowH, 14, Color.SlateGray, false);
                    for (int c = 0; c < 8; c++)
                    {
                        string value;
                        if (row.Cells.TryGetValue(page.FirstColumn + c, out value))
                            Text(g, value, left + c * colW + 5, y + 3, colW - 10, rowH, 15, Color.FromArgb(30, 39, 52), false);
                    }
                    g.DrawLine(grid, 26, y, left + 8 * colW, y);
                }
                g.DrawRectangle(grid, 26, top, 8 * colW + 38, (page.Rows.Count + 1) * rowH);
            }
            Text(g, "Vue " + number + " / " + count, 30, 810, 400, 26, 16, Color.SlateGray, false);
        }

        private static GraphicsPath RoundedBox(float x, float y, float w, float h, float r)
        {
            GraphicsPath gp = new GraphicsPath();
            float d = r * 2f;
            gp.AddArc(x, y, d, d, 180, 90);
            gp.AddArc(x + w - d, y, d, d, 270, 90);
            gp.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            gp.AddArc(x, y + h - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        private static void DrawFolderIconVector(Graphics g, float x, float y, float w, float h)
        {
            using (GraphicsPath back = RoundedBox(x, y + h * 0.08f, w, h * 0.88f, 12f))
            using (LinearGradientBrush backBr = new LinearGradientBrush(
                new RectangleF(x, y, w, h),
                Color.FromArgb(245, 192, 66), Color.FromArgb(215, 146, 30), LinearGradientMode.Vertical))
            {
                g.FillPath(backBr, back);
            }
            using (GraphicsPath tab = RoundedBox(x, y, w * 0.44f, h * 0.28f, 8f))
            using (SolidBrush tabBr = new SolidBrush(Color.FromArgb(245, 192, 66)))
            {
                g.FillPath(tabBr, tab);
            }
            using (GraphicsPath front = RoundedBox(x, y + h * 0.24f, w, h * 0.72f, 12f))
            using (LinearGradientBrush frontBr = new LinearGradientBrush(
                new RectangleF(x, y + h * 0.24f, w, h * 0.72f),
                Color.FromArgb(255, 212, 96), Color.FromArgb(228, 158, 36), LinearGradientMode.Vertical))
            {
                g.FillPath(frontBr, front);
            }
            // Reflet discret en haut du dossier
            using (Pen gloss = new Pen(Color.FromArgb(95, 255, 255, 255), 2f))
            {
                g.DrawLine(gloss, x + 12f, y + h * 0.27f, x + w - 12f, y + h * 0.27f);
            }
        }

        public static void WarmFolderPreview()
        {
            // Initialise le dessin et les polices en arrière-plan au démarrage.
            try
            {
                using (Bitmap image = new Bitmap(128, 64))
                using (Graphics graphics = Graphics.FromImage(image))
                {
                    Text(graphics, "Dossier", 0, 0, 120, 32, 17, Color.Black, true);
                    Text(graphics, "Contenu", 0, 32, 120, 32, 13, Color.Black, false);
                    DrawFolderIconVector(graphics, 0, 0, 32, 28);
                }
            }
            catch { }
        }

        // Affiche d'abord les noms et les icônes. Les miniatures sont ajoutées ensuite.
        public static Bitmap RenderFolderFast(string path, int number, int maxBox, FolderStats stats, bool darkTheme, out int count, out List<string> items)
        {
            return RenderFolder(path, number, maxBox, stats, darkTheme, false, out count, out items);
        }

        private sealed class FolderListing
        {
            public List<FileSystemInfo> Entries = new List<FileSystemInfo>();
            public int DirectDirs, DirectFiles;
            public long DirectSize;
            public DateTime Modified, CachedAt;
            public bool Unavailable;
        }

        private static readonly object ListingLock = new object();
        private static readonly Dictionary<string, FolderListing> Listings =
            new Dictionary<string, FolderListing>(StringComparer.OrdinalIgnoreCase);

        private static FolderListing GetFolderListing(DirectoryInfo directory)
        {
            DateTime modified = directory.LastWriteTimeUtc;
            string key = directory.FullName;
            lock (ListingLock)
            {
                FolderListing cached;
                if (Listings.TryGetValue(key, out cached) && cached.Modified == modified &&
                    DateTime.UtcNow - cached.CachedAt < TimeSpan.FromSeconds(3))
                    return cached;
            }
            FolderListing listing = new FolderListing { Modified = modified, CachedAt = DateTime.UtcNow };
            try
            {
                foreach (FileSystemInfo entry in directory.EnumerateFileSystemInfos())
                {
                    listing.Entries.Add(entry);
                    if (entry is DirectoryInfo) listing.DirectDirs++;
                    else
                    {
                        listing.DirectFiles++;
                        FileInfo file = entry as FileInfo;
                        if (file != null) try { listing.DirectSize += file.Length; } catch { }
                    }
                    if (listing.Entries.Count >= 10000) break;
                }
            }
            catch (UnauthorizedAccessException) { listing.Unavailable = true; }
            catch (IOException) { listing.Unavailable = true; }
            listing.Entries.Sort(delegate(FileSystemInfo a, FileSystemInfo b)
            {
                bool ad = a is DirectoryInfo, bd = b is DirectoryInfo;
                if (ad != bd) return ad ? -1 : 1;
                return StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
            });
            if (!listing.Unavailable)
            {
                lock (ListingLock)
                {
                    if (Listings.Count >= 8) Listings.Clear();
                    Listings[key] = listing;
                }
            }
            return listing;
        }

        private static Bitmap RenderFolder(string path, int number, int maxBox, FolderStats stats, bool darkTheme, bool loadThumbnails, out int count, out List<string> items)
        {
            DirectoryInfo dirInfo = new DirectoryInfo(path);
            FolderListing listing = GetFolderListing(dirInfo);
            List<FileSystemInfo> entries = listing.Entries;
            int directDirs = listing.DirectDirs, directFiles = listing.DirectFiles;
            long directSize = listing.DirectSize;
            count = Math.Max(1, (entries.Count + FolderItemsPerPage - 1) / FolderItemsPerPage);
            int safePage = Math.Max(1, Math.Min(number, count));
            int start = (safePage - 1) * FolderItemsPerPage;
            items = new List<string>();
            for (int itemPos = start; itemPos < Math.Min(entries.Count, start + FolderItemsPerPage); itemPos++) items.Add(entries[itemPos].FullName);

            // Chargement parallele des mini-vignettes (3 threads max) pour fluidifier l'affichage
            Bitmap[] itemThumbs = new Bitmap[items.Count];
            if (loadThumbnails && items.Count > 0)
            {
                List<string> pagePaths = items;
                Parallel.For(0, pagePaths.Count, new ParallelOptions { MaxDegreeOfParallelism = 3 }, delegate(int idx)
                {
                    if (!Directory.Exists(pagePaths[idx]))
                    {
                        itemThumbs[idx] = TryThumbnail(pagePaths[idx]);
                    }
                });
            }

            Color bgPage = darkTheme ? Color.FromArgb(17, 17, 20) : Color.FromArgb(245, 246, 250);
            Color bgCard = darkTheme ? Color.FromArgb(28, 28, 34) : Color.White;
            Color bgHero = darkTheme ? Color.FromArgb(24, 24, 30) : Color.White;
            Color borderCol = darkTheme ? Color.FromArgb(48, 48, 60) : Color.FromArgb(218, 224, 234);
            Color textMain = darkTheme ? Color.FromArgb(244, 245, 248) : Color.FromArgb(24, 32, 46);
            Color textSub = darkTheme ? Color.FromArgb(164, 168, 182) : Color.FromArgb(92, 102, 118);
            Color accentRed = Color.FromArgb(229, 9, 20);

            Bitmap bitmap = CreateCanvas(FolderWidth, FolderHeight, maxBox);
            try
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.ScaleTransform((float)bitmap.Width / FolderWidth, (float)bitmap.Height / FolderHeight);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.Clear(bgPage);

                    // --- 1. CARTE D'INFORMATIONS APPLE QUICK LOOK (y=20..218) ---
                    using (GraphicsPath heroPath = RoundedBox(32, 20, 1056, 196, 14))
                    using (SolidBrush heroBr = new SolidBrush(bgHero))
                    using (Pen heroPen = new Pen(borderCol, 1.2f))
                    {
                        g.FillPath(heroBr, heroPath);
                        g.DrawPath(heroPen, heroPath);
                    }
                    // Trait d'accentuation discret en haut de la carte
                    using (SolidBrush accBr = new SolidBrush(accentRed))
                        g.FillRectangle(accBr, 52, 20, 64, 3);

                    DrawFolderIconVector(g, 58, 46, 134, 116);

                    string trimmed = path.TrimEnd(Path.DirectorySeparatorChar);
                    string folderName = Path.GetFileName(trimmed);
                    if (string.IsNullOrEmpty(folderName)) folderName = path;

                    Text(g, folderName, 218, 36, 845, 42, 29, textMain, true);
                    Text(g, path, 218, 78, 845, 22, 13.5f, textSub, false);

                    string sizeLine;
                    string countLine;
                    string typesLine;
                    if (stats != null && stats.Complete)
                    {
                        sizeLine = FormatSize(stats.TotalBytes) + (stats.Truncated ? " +" : "");
                        countLine = string.Format("{0} dossier(s)  •  {1} fichier(s) au total  ({2} élément(s) directs)",
                            stats.TotalSubfolders, stats.TotalFiles, entries.Count);
                        typesLine = stats.TypeBreakdown;
                    }
                    else
                    {
                        sizeLine = FormatSize(directSize) + (directDirs > 0 ? "  (calcul taille totale...)" : "");
                        countLine = string.Format("{0} dossier(s)  •  {1} fichier(s) directs", directDirs, directFiles);
                        typesLine = directDirs > 0 ? "Analyse des sous-dossiers en cours..." : "Contenu direct prêt";
                    }

                    // Pilule taille totale + metadonnees Apple
                    Text(g, "Taille : " + sizeLine, 218, 110, 420, 26, 17, accentRed, true);
                    Text(g, "Modifié : " + dirInfo.LastWriteTime.ToString("dd/MM/yyyy  HH:mm") +
                            "   •   Créé : " + dirInfo.CreationTime.ToString("dd/MM/yyyy"),
                        640, 113, 430, 24, 13.5f, textSub, false);

                    Text(g, countLine, 218, 144, 845, 24, 15, textMain, false);
                    Text(g, typesLine, 218, 174, 845, 24, 13.5f, textSub, false);

                    // --- 2. GRILLE DE CONTENU 4x3 (y=236..710) ---
                    if (entries.Count == 0)
                    {
                        Text(g, listing.Unavailable ? "Ce dossier est inaccessible." : "Ce dossier est vide.", 32, 260, 700, 36, 20, textSub, false);
                    }
                    else
                    {
                        using (Brush cardBr = new SolidBrush(bgCard))
                        using (Pen borderPen = new Pen(borderCol, 1f))
                        {
                            for (int cardIdx = 0; cardIdx < items.Count; cardIdx++)
                            {
                                int x = 32 + (cardIdx % 4) * 266;
                                int y = 236 + (cardIdx / 4) * 158;
                                using (GraphicsPath cPath = RoundedBox(x, y, 254, 144, 10))
                                {
                                    g.FillPath(cardBr, cPath);
                                    g.DrawPath(borderPen, cPath);
                                }

                                bool isSubFolder = entries[start + cardIdx] is DirectoryInfo;
                                string ext = isSubFolder ? "" : Path.GetExtension(items[cardIdx]).TrimStart('.').ToUpperInvariant();
                                Bitmap thumb = itemThumbs[cardIdx];
                                if (thumb != null)
                                {
                                    float scale = Math.Min(72f / thumb.Width, 72f / thumb.Height);
                                    float tw = thumb.Width * scale, th = thumb.Height * scale;
                                    g.DrawImage(thumb, x + 12 + (72f - tw) / 2f, y + 18 + (72f - th) / 2f, tw, th);
                                }
                                else if (isSubFolder)
                                {
                                    DrawFolderIconVector(g, x + 14, y + 26, 66, 56);
                                }
                                else
                                {
                                    Color badgeCol = GetExtensionAccent(ext);
                                    using (GraphicsPath bPath = RoundedBox(x + 14, y + 26, 66, 56, 8))
                                    using (SolidBrush iconBr = new SolidBrush(badgeCol))
                                        g.FillPath(iconBr, bPath);
                                    Text(g, ext.Length == 0 ? "FICH." : ext, x + 18, y + 43, 58, 26, ext.Length > 4 ? 12 : 14, Color.White, true);
                                }

                                Text(g, Path.GetFileName(items[cardIdx]), x + 90, y + 22, 154, 28, 15.5f, textMain, true);
                                Text(g, isSubFolder ? "Dossier" : (ext.Length > 0 ? ext + "  •  Fichier" : "Fichier"),
                                    x + 90, y + 52, 154, 24, 13, textSub, false);

                                try
                                {
                                    FileSystemInfo entry = entries[start + cardIdx];
                                    string detail = isSubFolder
                                        ? "Modifié " + entry.LastWriteTime.ToString("dd/MM/yyyy")
                                        : FormatSize(((FileInfo)entry).Length) + "  •  " + entry.LastWriteTime.ToString("dd/MM/yy");
                                    Text(g, detail, x + 12, y + 112, 230, 22, 12.5f, textSub, false);
                                }
                                catch (IOException) { }
                                catch (UnauthorizedAccessException) { }
                            }
                        }
                    }

                    Text(g, "Page " + safePage + " / " + count + "   •   Double-clic : ouvrir   •   Entrée : ouvrir dans l'Explorateur   •   Ctrl+C : copier les infos",
                        32, 724, 1050, 24, 13.5f, textSub, false);
                }
            }
            finally
            {
                for (int tIdx = 0; tIdx < itemThumbs.Length; tIdx++)
                {
                    if (itemThumbs[tIdx] != null) try { itemThumbs[tIdx].Dispose(); } catch { }
                }
            }
            return bitmap;
        }

        private static Color GetExtensionAccent(string extUpper)
        {
            if (extUpper == "PDF") return Color.FromArgb(204, 28, 36);
            if (extUpper == "AI" || extUpper == "EPS") return Color.FromArgb(224, 122, 18);
            if (extUpper == "PSD" || extUpper == "PSB") return Color.FromArgb(34, 124, 206);
            if (extUpper == "DN") return Color.FromArgb(62, 156, 56);
            if (extUpper == "DOCX" || extUpper == "DOCM" || extUpper == "DOC") return Color.FromArgb(40, 96, 184);
            if (extUpper == "XLSX" || extUpper == "XLSM" || extUpper == "CSV") return Color.FromArgb(34, 134, 78);
            if (extUpper == "PPTX" || extUpper == "PPTM") return Color.FromArgb(208, 76, 44);
            return Color.FromArgb(88, 106, 136);
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 1024L) return bytes + " o";
            if (bytes < 1024L * 1024L) return (bytes / 1024.0).ToString("0.#") + " Ko";
            if (bytes < 1024L * 1024L * 1024L) return (bytes / (1024.0 * 1024.0)).ToString("0.##") + " Mo";
            return (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.##") + " Go";
        }

        private static Bitmap TryThumbnail(string path)
        {
            try
            {
                FileInfo file = new FileInfo(path);
                if (file.Length > 64 * 1024 * 1024) return null;
                string ext = file.Extension.ToLowerInvariant();
                if (ext == ".webp")
                {
                    using (Bitmap webp = PhoenixConfig.TryLoadRasterPreview(path))
                        return webp == null ? null : MakeThumbnail(webp);
                }
                if (ext == ".psd" || ext == ".psb")
                {
                    using (Bitmap psd = PhoenixConfig.TryExtractPsdEmbeddedThumbnail(path))
                        return psd == null ? null : MakeThumbnail(psd);
                }
                if (ext == ".dn")
                {
                    using (Bitmap dn = PhoenixConfig.TryExtractDimensionPreview(path, false))
                        return dn == null ? null : MakeThumbnail(dn);
                }
                if (IsOfficeFile(path))
                {
                    using (Bitmap wt = PhoenixConfig.TryExtractWordEmbeddedThumbnail(path))
                        if (wt != null) return MakeThumbnail(wt);
                }
                if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".bmp" && ext != ".gif") return null;
                using (FileStream stream = file.OpenRead())
                using (Image image = Image.FromStream(stream)) return MakeThumbnail(image);
            }
            catch (IOException) { return null; }
            catch (InvalidDataException) { return null; }
            catch (ArgumentException) { return null; }
            catch (OutOfMemoryException) { return null; }
        }

        private static Bitmap MakeThumbnail(Image image)
        {
            if ((long)image.Width * image.Height > 24000000) return null;
            float scale = Math.Min(144f / image.Width, 144f / image.Height);
            Bitmap result = new Bitmap(Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)));
            using (Graphics g = Graphics.FromImage(result))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(image, 0, 0, result.Width, result.Height);
            }
            return result;
        }
    }
}
