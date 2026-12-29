using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using PhoenixVision;

internal static class FolderPreviewTests
{
    private static int failures;
    private static void Check(bool ok, string name)
    {
        Console.WriteLine((ok ? "OK   " : "FAIL ") + name);
        if (!ok) failures++;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        string folder = Path.Combine(args[0], "dossier-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            for (int i = 0; i < 30; i++) File.WriteAllText(Path.Combine(folder, "fichier-" + i.ToString("D2") + ".txt"), "Test");
            for (int i = 0; i < 3; i++) Directory.CreateDirectory(Path.Combine(folder, "dossier-" + i));
            using (Bitmap sample = new Bitmap(80, 60))
            using (Graphics g = Graphics.FromImage(sample))
            {
                g.Clear(Color.Crimson);
                sample.Save(Path.Combine(folder, "image.png"), ImageFormat.Png);
            }
            int pages;
            List<string> items;
            QuickViewDocuments.WarmFolderPreview();
            Stopwatch clock = Stopwatch.StartNew();
            long firstMs;
            using (Bitmap fast = QuickViewDocuments.RenderFolderFast(folder, 1, 800, null, false, out pages, out items))
            {
                firstMs = clock.ElapsedMilliseconds;
                Check(fast != null && pages == 3 && items.Count == 12, "Premier affichage et pagination");
            }
            Console.WriteLine("Premier affichage : " + firstMs + " ms");
            clock.Restart();
            long repeatMs;
            using (Bitmap fastAgain = QuickViewDocuments.RenderFolderFast(folder, 1, 800, null, false, out pages, out items))
            {
                repeatMs = clock.ElapsedMilliseconds;
                Check(fastAgain != null, "Affichage répété");
            }
            Console.WriteLine("Affichage répété : " + repeatMs + " ms");
            Check(Directory.Exists(items[0]), "Dossiers en premier");
            var stats = QuickViewDocuments.ComputeFolderStats(folder, () => false);
            Check(stats.Complete && stats.TotalFiles == 31 && stats.TotalSubfolders == 3, "Statistiques");
            using (Bitmap full = QuickViewDocuments.Render(folder, 3, 800, stats, false, out pages, out items))
                Check(full != null && pages == 3 && items.Count == 10, "Dernière page enrichie");
            File.WriteAllText(Path.Combine(folder, "nouveau.txt"), "Nouveau");
            Directory.SetLastWriteTimeUtc(folder, DateTime.UtcNow.AddSeconds(2));
            using (Bitmap updated = QuickViewDocuments.RenderFolderFast(folder, 3, 800, null, false, out pages, out items))
                Check(updated != null && items.Count == 11, "Actualisation du contenu");
            bool cancelled = false;
            var partial = QuickViewDocuments.ComputeFolderStats(folder, () => { cancelled = true; return true; });
            Check(cancelled && !partial.Complete, "Annulation du calcul");
        }
        finally { Directory.Delete(folder, true); }
        return failures == 0 ? 0 : 1;
    }
}
