using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Text;
using PhoenixVision;

internal static class UniversalPreviewTests
{
    private static int failures;
    private static void Check(bool ok, string name)
    {
        Console.WriteLine((ok ? "OK   " : "FAIL ") + name);
        if (!ok) failures++;
    }
    private static void MakeTar(string path)
    {
        using (FileStream file = File.Create(path))
        {
            for (int i = 0; i < 25; i++)
            {
                byte[] header = new byte[512];
                byte[] name = Encoding.ASCII.GetBytes("fichier-" + i + ".txt");
                Array.Copy(name, header, name.Length);
                Array.Copy(Encoding.ASCII.GetBytes("00000000000\0"), 0, header, 124, 12);
                header[156] = (byte)'0';
                Array.Copy(Encoding.ASCII.GetBytes("ustar"), 0, header, 257, 5);
                for (int j = 148; j < 156; j++) header[j] = 32;
                int sum = 0;
                foreach (byte value in header) sum += value;
                Array.Copy(Encoding.ASCII.GetBytes(Convert.ToString(sum, 8).PadLeft(6, '0') + "\0 "), 0, header, 148, 8);
                file.Write(header, 0, header.Length);
            }
            file.Write(new byte[1024], 0, 1024);
        }
    }
    [STAThread]
    private static int Main(string[] args)
    {
        string root = Path.Combine(args[0], "formats-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            int pages;
            PreviewContentKind kind;
            string json = Path.Combine(root, "données.json");
            File.WriteAllText(json, "{\n  \"nom\": \"Élodie\"\n}", Encoding.UTF8);
            using (Bitmap image = UniversalFilePreview.TryRenderLocal(json, 1, 800, false, out pages, out kind))
                Check(image != null && pages == 1 && kind == PreviewContentKind.Text &&
                    PreviewCapabilities.SupportsZoom(kind) && PreviewCapabilities.SupportsTranslation(kind), "JSON");
            string plain = Path.Combine(root, "sans-extension");
            string[] lines = new string[50];
            for (int i = 0; i < lines.Length; i++) lines[i] = "Ligne " + i;
            File.WriteAllLines(plain, lines, Encoding.Unicode);
            using (Bitmap image = UniversalFilePreview.TryRenderLocal(plain, 2, 800, true, out pages, out kind))
                Check(image != null && pages == 3 && kind == PreviewContentKind.Text, "Texte UTF-16 sans extension et pagination");
            string binary = Path.Combine(root, "inconnu");
            File.WriteAllBytes(binary, new byte[] { 0, 1, 2, 3, 255, 0, 128 });
            using (Bitmap image = UniversalFilePreview.TryRenderLocal(binary, 1, 800, false, out pages, out kind))
                Check(image == null && kind == PreviewContentKind.None, "Binaire inconnu sans aperçu visuel");
            List<KeyValuePair<string, string>> facts = UniversalFilePreview.ReadFacts(binary);
            Check(facts.Exists(p => p.Key == "Taille") && facts.Exists(p => p.Key == "Extension" && p.Value == "Aucune"),
                "Informations sans extension");
            using (Bitmap card = UniversalFilePreview.RenderFacts(binary, 800, false, null, null))
                Check(card != null, "Fiche de secours");
            string disguised = Path.Combine(root, "image.dat");
            using (Bitmap sample = new Bitmap(32, 24)) sample.Save(disguised, ImageFormat.Png);
            using (Bitmap image = UniversalFilePreview.TryRenderLocal(disguised, 1, 800, false, out pages, out kind))
                Check(image != null && image.Width == 32 && image.Height == 24 && kind == PreviewContentKind.Image &&
                    PreviewCapabilities.SupportsZoom(kind) && PreviewCapabilities.SupportsTranslation(kind),
                    "Image détectée sans extension correcte");
            string zipPath = Path.Combine(root, "archive.dat");
            using (FileStream stream = File.Create(zipPath))
            using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create))
                for (int i = 0; i < 30; i++) using (Stream entry = zip.CreateEntry("fichier-" + i + ".txt").Open()) { }
            using (Bitmap image = UniversalFilePreview.TryRenderLocal(zipPath, 2, 800, false, out pages, out kind))
                Check(image != null && pages == 2 && kind == PreviewContentKind.Archive &&
                    !PreviewCapabilities.SupportsZoom(kind) && !PreviewCapabilities.SupportsTranslation(kind),
                    "Archive ZIP détectée et paginée sans zoom ni traduction");
            string tarPath = Path.Combine(root, "tar.dat");
            MakeTar(tarPath);
            using (Bitmap image = UniversalFilePreview.TryRenderLocal(tarPath, 2, 800, false, out pages, out kind))
                Check(image != null && pages == 2 && kind == PreviewContentKind.Archive &&
                    !PreviewCapabilities.SupportsZoom(kind) && !PreviewCapabilities.SupportsTranslation(kind),
                    "Archive TAR détectée et paginée sans zoom ni traduction");
            string broken = Path.Combine(root, "illisible.zip");
            File.WriteAllBytes(broken, new byte[] { 0x50, 0x4b, 0x03, 0x04, 0 });
            using (Bitmap image = UniversalFilePreview.TryRenderLocal(broken, 1, 800, false, out pages))
                Check(image == null, "Archive endommagée");
            using (Bitmap card = UniversalFilePreview.RenderFacts(broken, 800, true, null, null))
                Check(card != null, "Fiche pour fichier endommagé");

            PhoenixConfig cfg = new PhoenixConfig();
            Check(PreviewCapabilities.ClassifyPathHint(root, cfg) == PreviewContentKind.Folder, "Classification dossier");
            Check(!PreviewCapabilities.SupportsZoom(PreviewContentKind.Folder) && !PreviewCapabilities.SupportsTranslation(PreviewContentKind.Folder), "Dossier sans zoom ni traduction");
            Check(!PreviewCapabilities.SupportsZoom(PreviewContentKind.FileInfo) && !PreviewCapabilities.SupportsTranslation(PreviewContentKind.FileInfo), "Fiche fichier sans zoom ni traduction");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "app.exe"), cfg) == PreviewContentKind.FileInfo, "Classification exécutable");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "video.mp4"), cfg) == PreviewContentKind.FileInfo, "Classification vidéo");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "audio.mp3"), cfg) == PreviewContentKind.FileInfo, "Classification audio");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "pack.rar"), cfg) == PreviewContentKind.FileInfo, "Classification RAR");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "pack.zip"), cfg) == PreviewContentKind.Archive, "Classification ZIP");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "doc.pdf"), cfg) == PreviewContentKind.Document, "Classification PDF");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "art.ai"), cfg) == PreviewContentKind.Document, "Classification AI");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "design.psd"), cfg) == PreviewContentKind.Document, "Classification PSD");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "photo.jpg"), cfg) == PreviewContentKind.Image, "Classification image");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "rapport.docx"), cfg) == PreviewContentKind.Office, "Classification Office");
            Check(PreviewCapabilities.ClassifyPathHint(Path.Combine(root, "notes.txt"), cfg) == PreviewContentKind.Text, "Classification texte");
        }
        finally { Directory.Delete(root, true); }
        return failures == 0 ? 0 : 1;
    }
}
