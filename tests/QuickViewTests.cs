using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;
using PhoenixVision;

internal static class QuickViewTests
{
    private static void Entry(ZipArchive zip, string name, string xml)
    {
        using (Stream stream = zip.CreateEntry(name).Open())
        using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(xml);
    }

    private static void Word(string path)
    {
        using (ZipArchive zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create))
        {
            StringBuilder xml = new StringBuilder("<w:document xmlns:w='http://schemas.openxmlformats.org/wordprocessingml/2006/main' xmlns:a='urn:a' xmlns:r='urn:r'><w:body>");
            xml.Append("<w:p><w:pPr><w:pStyle w:val='Heading1'/></w:pPr><w:r><w:t>Rapport français</w:t></w:r></w:p>");
            xml.Append("<w:p><w:r><a:blip r:embed='image1'/></w:r></w:p>");
            for (int i = 0; i < 150; i++)
                xml.Append("<w:p><w:r><w:t>Paragraphe de test مرحبا ").Append(i).Append("</w:t></w:r></w:p>");
            xml.Append("<w:tbl><w:tr><w:tc><w:p><w:r><w:t>Colonne A</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>Colonne B</w:t></w:r></w:p></w:tc></w:tr></w:tbl>");
            xml.Append("</w:body></w:document>");
            Entry(zip, "word/document.xml", xml.ToString());
            Entry(zip, "word/_rels/document.xml.rels", "<Relationships><Relationship Id='image1' Target='media/image.png'/></Relationships>");
            using (Stream stream = zip.CreateEntry("word/media/image.png").Open())
            using (Bitmap image = new Bitmap(100, 60))
            {
                using (Graphics g = Graphics.FromImage(image)) g.Clear(Color.Red);
                image.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }

    private static void Excel(string path)
    {
        using (ZipArchive zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create))
        {
            Entry(zip, "xl/workbook.xml", "<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Ventes' r:id='rId1'/><sheet name='Résumé' r:id='rId2'/></sheets></workbook>");
            Entry(zip, "xl/_rels/workbook.xml.rels", "<Relationships><Relationship Id='rId1' Target='worksheets/sheet1.xml'/><Relationship Id='rId2' Target='/xl/worksheets/sheet2.xml'/></Relationships>");
            Entry(zip, "xl/sharedStrings.xml", "<sst><si><t>Produit</t></si></sst>");
            Entry(zip, "xl/styles.xml", "<styleSheet><cellXfs><xf numFmtId='0'/><xf numFmtId='14'/><xf numFmtId='10'/></cellXfs></styleSheet>");
            StringBuilder sheet = new StringBuilder("<worksheet><sheetData>");
            for (int i = 1; i <= 30; i++)
                sheet.Append("<row r='").Append(i).Append("'><c r='A").Append(i).Append("' t='s'><v>0</v></c><c r='I").Append(i).Append("'><f>1+2</f><v>3</v></c></row>");
            sheet.Append("</sheetData></worksheet>");
            Entry(zip, "xl/worksheets/sheet1.xml", sheet.ToString());
            Entry(zip, "xl/worksheets/sheet2.xml", "<worksheet><sheetData><row r='1'><c r='A1' t='inlineStr'><is><t>Total</t></is></c><c r='B1' t='b'><v>1</v></c><c r='C1' s='1'><v>45292</v></c><c r='D1' s='2'><v>0.125</v></c></row></sheetData></worksheet>");
        }
    }

    private static void PowerPoint(string path)
    {
        using (ZipArchive zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create))
        {
            Entry(zip, "ppt/presentation.xml", "<p:presentation xmlns:p='urn:p' xmlns:r='urn:r'><p:sldIdLst><p:sldId id='256' r:id='rId1'/><p:sldId id='257' r:id='rId2'/></p:sldIdLst><p:sldSz cx='12192000' cy='9144000'/></p:presentation>");
            Entry(zip, "ppt/_rels/presentation.xml.rels", "<Relationships><Relationship Id='rId1' Target='slides/slide1.xml'/><Relationship Id='rId2' Target='slides/slide2.xml'/></Relationships>");
            string slide = "<p:sld xmlns:p='urn:p' xmlns:a='urn:a'><p:cSld><p:spTree><p:sp><p:spPr><a:xfrm><a:off x='100000' y='100000'/><a:ext cx='8000000' cy='1500000'/></a:xfrm></p:spPr><p:txBody><a:p><a:r><a:rPr sz='2400' b='1'/><a:t>Présentation</a:t></a:r></a:p></p:txBody></p:sp></p:spTree></p:cSld></p:sld>";
            Entry(zip, "ppt/slides/slide1.xml", slide);
            Entry(zip, "ppt/slides/slide2.xml", slide.Replace("Présentation", "Conclusion"));
        }
    }

    public static void Run(Action<bool, string> check, string root)
    {
        string dir = Path.Combine(root, "quickview");
        Directory.CreateDirectory(dir);
        try
        {
            string word = Path.Combine(dir, "rapport.docx");
            string excel = Path.Combine(dir, "ventes.xlsx");
            string broken = Path.Combine(dir, "incomplet.docx");
            Word(word);
            Excel(excel);
            File.WriteAllText(broken, "fichier incomplet");
            int count;
            System.Collections.Generic.List<string> items;
            using (Bitmap image = QuickViewDocuments.Render(word, 1, 800, out count, out items))
            {
                check(image != null && count > 1 && items == null, "Word multipage");
                bool red = false;
                if (image != null)
                    for (int y = 0; y < image.Height && !red; y += 4)
                        for (int x = 0; x < image.Width; x += 4)
                        {
                            Color pixel = image.GetPixel(x, y);
                            if (pixel.R > 240 && pixel.G < 20 && pixel.B < 20) { red = true; break; }
                        }
                check(red, "Image intégrée Word");
            }
            check(QuickViewDocuments.GetPageText(word, 1).Contains("Rapport français"), "Word texte Unicode");
            check(QuickViewDocuments.GetPageText(word, count).Contains("Colonne A"), "Word tableau");
            using (Bitmap image = QuickViewDocuments.Render(excel, 1, 800, out count, out items))
                check(image != null && count == 5, "Excel feuilles et pagination");
            check(QuickViewDocuments.GetPageText(excel, 1).Contains("Produit"), "Excel chaînes partagées");
            check(QuickViewDocuments.GetPageText(excel, 2).Contains("3"), "Excel colonne et valeur calculée");
            check(QuickViewDocuments.GetPageText(excel, 5).Contains("Total") &&
                QuickViewDocuments.GetPageText(excel, 5).Contains("VRAI"), "Excel feuille secondaire");
            check(QuickViewDocuments.GetPageText(excel, 5).Contains("01/01/2024") &&
                QuickViewDocuments.GetPageText(excel, 5).Contains("%"), "Excel dates et pourcentages");
            using (Bitmap image = QuickViewDocuments.Render(broken, 1, 800, out count, out items))
                check(image == null, "Document incomplet");
            string ppt = Path.Combine(dir, "slides.pptx");
            string txt = Path.Combine(dir, "notes.txt");
            PowerPoint(ppt);
            File.WriteAllText(txt, "Bonjour\nمرحبا\nFin", Encoding.UTF8);
            using (Bitmap image = QuickViewDocuments.Render(ppt, 2, 800, out count, out items))
                check(image != null && count == 2 && Math.Abs((double)image.Width / image.Height - 4.0 / 3.0) < 0.01, "PowerPoint diapositives");
            check(QuickViewDocuments.GetPageText(ppt, 2).Contains("Conclusion"), "PowerPoint ordre et texte");
            using (Bitmap image = QuickViewDocuments.Render(txt, 1, 800, out count, out items))
                check(image != null && count == 1 && QuickViewDocuments.GetPageText(txt, 1).Contains("مرحبا"), "Texte Unicode");
            File.Delete(ppt);
            File.Delete(txt);
            Directory.CreateDirectory(Path.Combine(dir, "Sous-dossier"));
            for (int i = 0; i < 16; i++) File.WriteAllText(Path.Combine(dir, "fichier" + i + ".txt"), "test");
            QuickViewDocuments.FolderStats stats = QuickViewDocuments.ComputeFolderStats(dir, null);
            check(stats != null && stats.Complete && stats.TotalSubfolders >= 1 && stats.TotalFiles >= 16 && stats.TotalBytes > 0, "Statistiques récursives dossier");
            check(QuickViewDocuments.GetFolderInfoSummaryText(dir, stats).Contains("Taille"), "Résumé texte dossier Apple Quick Look");
            using (Bitmap image = QuickViewDocuments.Render(dir, 1, 800, stats, true, out count, out items))
            {
                check(image != null && count == 2 && items.Count == 12 && Directory.Exists(items[0]), "Dossier trié et paginé (4x3)");
                check(QuickViewDocuments.FolderItemIndex(new PointF(40 * image.Width / 1120f, 245 * image.Height / 760f), image.Size) == 0,
                    "Navigation dossier");
            }
            using (Bitmap image = QuickViewDocuments.Render(dir, 2, 800, stats, false, out count, out items))
                check(image != null && items.Count == 8, "Seconde page du dossier");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
