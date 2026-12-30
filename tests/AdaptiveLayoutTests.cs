using System;
using System.Drawing;
using System.IO;
using PhoenixVision;

internal static class AdaptiveLayoutTests
{
    private static int _failures;

    private static void Check(bool condition, string name)
    {
        Console.WriteLine((condition ? "OK   " : "FAIL ") + name);
        if (!condition) _failures++;
    }

    public static void Run(Action<bool, string> check, string tempDir)
    {
        // 1. Petits ecrans & ecrans portables avec mise a l'echelle Windows (125% / 150%)
        Rectangle[] smallScreens = new Rectangle[]
        {
            new Rectangle(0, 0, 800, 560),     // 800x600
            new Rectangle(0, 0, 1024, 728),    // 1024x768
            new Rectangle(0, 0, 1093, 582),    // 1366x768 @ 125% DPI
            new Rectangle(0, 0, 1280, 680),    // 1280x720 / 1080p @ 150% DPI
            new Rectangle(0, 0, 1366, 728),    // 1366x768 @ 100%
            new Rectangle(0, 0, 1536, 824)     // 1080p @ 125% DPI
        };

        for (int i = 0; i < smallScreens.Length; i++)
        {
            Rectangle wa = smallScreens[i];
            Rectangle preview = AdaptiveWindowLayout.ComputePreviewBounds(wa, true, false, 0, 0);
            check(preview.Width < wa.Width && preview.Height < wa.Height,
                string.Format("Apercu laisse de la marge sur {0}x{1} -> {2}x{3}", wa.Width, wa.Height, preview.Width, preview.Height));
            check(preview.Width <= (int)Math.Ceiling(wa.Width * 0.72) && preview.Height <= (int)Math.Ceiling(wa.Height * 0.72),
                string.Format("Apercu ne prend pas tout l'ecran sur {0}x{1} ({2}% x {3}%)",
                    wa.Width, wa.Height,
                    (int)Math.Round(preview.Width * 100.0 / wa.Width),
                    (int)Math.Round(preview.Height * 100.0 / wa.Height)));
            check(preview.Left >= wa.Left + 20 && preview.Right <= wa.Right - 20 &&
                  preview.Top >= wa.Top + 20 && preview.Bottom <= wa.Bottom - 20,
                string.Format("Apercu centre avec marges visibles sur {0}x{1}", wa.Width, wa.Height));

            Rectangle settings = AdaptiveWindowLayout.ComputeAdaptiveSettingsBounds(wa);
            check(settings.Width <= wa.Width - 20 && settings.Height <= wa.Height - 20,
                string.Format("Parametres tiennent dans l'ecran {0}x{1} -> {2}x{3}", wa.Width, wa.Height, settings.Width, settings.Height));
            check(settings.Left >= wa.Left && settings.Right <= wa.Right &&
                  settings.Top >= wa.Top && settings.Bottom <= wa.Bottom,
                string.Format("Parametres ne debordent pas sur {0}x{1}", wa.Width, wa.Height));
        }

        // 2. Grands ecrans, Ultrawide 21:9 et ecran vertical (Portrait)
        Rectangle wa1080 = new Rectangle(0, 0, 1920, 1040);
        Rectangle prev1080 = AdaptiveWindowLayout.ComputePreviewBounds(wa1080, true, false, 0, 0);
        check(prev1080.Width >= 1000 && prev1080.Width <= 1160 && prev1080.Height >= 660 && prev1080.Height <= 740,
            string.Format("Apercu confortable sur 1080p -> {0}x{1}", prev1080.Width, prev1080.Height));

        Rectangle waUltrawide = new Rectangle(0, 0, 3440, 1400);
        Rectangle prevUW = AdaptiveWindowLayout.ComputePreviewBounds(waUltrawide, false, false, 0, 0);
        check(prevUW.Width <= 1320 && prevUW.Height <= 860,
            string.Format("Apercu equilibre sur Ultrawide -> {0}x{1}", prevUW.Width, prevUW.Height));

        Rectangle waPortrait = new Rectangle(0, 0, 1080, 1880);
        Rectangle prevPortrait = AdaptiveWindowLayout.ComputePreviewBounds(waPortrait, false, false, 0, 0);
        check(prevPortrait.Width <= (int)Math.Round(1080 * 0.68) && prevPortrait.Height <= 920,
            string.Format("Apercu equilibre sur ecran portrait -> {0}x{1}", prevPortrait.Width, prevPortrait.Height));

        // 3. Multi-ecrans avec coordonnees negatives (ecran secondaire a gauche)
        Rectangle leftMonitor = new Rectangle(-1366, 0, 1366, 728);
        Rectangle prevLeft = AdaptiveWindowLayout.ComputePreviewBounds(leftMonitor, true, false, 0, 0);
        check(prevLeft.Left >= leftMonitor.Left && prevLeft.Right <= leftMonitor.Right &&
              prevLeft.Top >= leftMonitor.Top && prevLeft.Bottom <= leftMonitor.Bottom,
            string.Format("Centre correctement sur ecran secondaire a gauche ({0},{1} {2}x{3})",
                prevLeft.X, prevLeft.Y, prevLeft.Width, prevLeft.Height));

        // 4. Taille personnalisee memorisee sur grand ecran -> bornee proprement sur petit ecran
        Rectangle waSmall = new Rectangle(0, 0, 1280, 680);
        Rectangle clampedCustom = AdaptiveWindowLayout.ComputePreviewBounds(waSmall, true, true, 1600, 1000);
        Size maxFloatSmall = AdaptiveWindowLayout.ComputePreviewMaxFloatingSize(waSmall);
        check(clampedCustom.Width == maxFloatSmall.Width && clampedCustom.Height == maxFloatSmall.Height &&
              clampedCustom.Width <= (int)Math.Round(waSmall.Width * 0.85) &&
              clampedCustom.Height <= (int)Math.Round(waSmall.Height * 0.85),
            string.Format("Taille personnalisee bornee sur petit ecran -> {0}x{1}", clampedCustom.Width, clampedCustom.Height));

        // Taille personnalisee moderee respectee telle quelle
        Rectangle keptCustom = AdaptiveWindowLayout.ComputePreviewBounds(wa1080, true, true, 900, 600);
        check(keptCustom.Width == 900 && keptCustom.Height == 600,
            "Taille personnalisee raisonnable conservee");

        // 5. Restauration hors plein ecran / changement d'affichage (ClampBoundsToWorkingArea)
        Rectangle offScreen = new Rectangle(2200, 1200, 1500, 950);
        Size minSmall = AdaptiveWindowLayout.ComputePreviewMinimumSize(waSmall);
        Rectangle clamped = AdaptiveWindowLayout.ClampBoundsToWorkingArea(offScreen, waSmall, minSmall, maxFloatSmall);
        check(clamped.Left >= waSmall.Left && clamped.Right <= waSmall.Right &&
              clamped.Top >= waSmall.Top && clamped.Bottom <= waSmall.Bottom &&
              clamped.Width <= maxFloatSmall.Width && clamped.Height <= maxFloatSmall.Height,
            string.Format("Fenetre hors-ecran recadree dans l'ecran actif -> {0},{1} {2}x{3}",
                clamped.X, clamped.Y, clamped.Width, clamped.Height));

        // 6. Migration douce settings.ini (ancien defaut 1080x730 -> mode adaptatif automatique)
        if (!string.IsNullOrEmpty(tempDir))
        {
            Directory.CreateDirectory(tempDir);
            string legacyIni = Path.Combine(tempDir, "legacy_default.ini");
            string customIni = Path.Combine(tempDir, "legacy_custom.ini");
            string modernIni = Path.Combine(tempDir, "modern_auto.ini");
            try
            {
                File.WriteAllText(legacyIni, "RememberWindowSize=1\r\nWindowWidth=1080\r\nWindowHeight=730\r\n");
                PhoenixConfig cLegacy = PhoenixConfig.LoadFromPath(legacyIni);
                check(!cLegacy.WindowSizeCustom && cLegacy.WindowWidth == 0 && cLegacy.WindowHeight == 0,
                    "Migration ancien defaut 1080x730 vers taille adaptative auto");

                File.WriteAllText(customIni, "RememberWindowSize=1\r\nWindowWidth=920\r\nWindowHeight=610\r\n");
                PhoenixConfig cCustom = PhoenixConfig.LoadFromPath(customIni);
                check(cCustom.WindowSizeCustom && cCustom.WindowWidth == 920 && cCustom.WindowHeight == 610,
                    "Conservation d'une ancienne taille manuelle personnalisee");

                File.WriteAllText(modernIni, "RememberWindowSize=1\r\nWindowSizeCustom=0\r\nWindowWidth=920\r\nWindowHeight=610\r\n");
                PhoenixConfig cModern = PhoenixConfig.LoadFromPath(modernIni);
                check(!cModern.WindowSizeCustom && cModern.WindowWidth == 0 && cModern.WindowHeight == 0,
                    "WindowSizeCustom=0 reste en mode adaptatif auto");
            }
            finally
            {
                if (File.Exists(legacyIni)) File.Delete(legacyIni);
                if (File.Exists(customIni)) File.Delete(customIni);
                if (File.Exists(modernIni)) File.Delete(modernIni);
            }
        }
    }

    private static int Main(string[] args)
    {
        string tempDir = (args != null && args.Length > 0) ? args[0] : Path.Combine(Path.GetTempPath(), "PhoenixAdaptiveTests");
        Run(Check, tempDir);
        return _failures == 0 ? 0 : 1;
    }
}
