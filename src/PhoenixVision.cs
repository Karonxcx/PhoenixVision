using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Phoenix Vision")]
[assembly: AssemblyDescription("Visionneuse rapide, vignettes Explorateur, OCR Arabe/Multilingue et traduction sur image & PDF")]
[assembly: AssemblyCompany("AMRANI Hani")]
[assembly: AssemblyProduct("Phoenix Vision")]
[assembly: AssemblyCopyright("Copyright (c) 2026 AMRANI Hani")]
[assembly: AssemblyVersion("7.2.0.0")]
[assembly: AssemblyFileVersion("7.2.0.0")]

namespace PhoenixVision
{
    static class AppBrand
    {
        public const string Name = "Phoenix Vision";
        public const string Version = "7.2";
        public const string Publisher = "AMRANI Hani";

        public static bool IsLight = false;

        // Palette calibree : Obsidian Sombre & Crimson / Clair Windows
        public static Color BgWindow = Color.FromArgb(17, 17, 20);
        public static Color BgSidebar = Color.FromArgb(22, 22, 26);
        public static Color BgCard = Color.FromArgb(30, 30, 36);
        public static Color BgHeader = Color.FromArgb(24, 24, 29);
        public static Color BgControl = Color.FromArgb(40, 40, 48);
        public static Color BgHover = Color.FromArgb(50, 50, 60);
        public static Color BorderHairline = Color.FromArgb(46, 46, 56);
        public static Color TextPrimary = Color.FromArgb(244, 244, 246);
        public static Color TextSecondary = Color.FromArgb(166, 168, 179);
        public static Color TextMuted = Color.FromArgb(114, 117, 130);

        public static readonly Color Crimson = Color.FromArgb(229, 9, 20);
        public static readonly Color CrimsonDark = Color.FromArgb(176, 10, 18);
        public static Color CrimsonTint = Color.FromArgb(52, 20, 26);
        public static readonly Color GreenOk = Color.FromArgb(42, 194, 110);
        public static readonly Color AmberWarn = Color.FromArgb(238, 166, 38);
        public static readonly Color BlueTranslate = Color.FromArgb(44, 138, 238);

        private static Image _logoImage;
        private static Icon _appIcon;

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS
        {
            public int cxLeftWidth;
            public int cxRightWidth;
            public int cyTopHeight;
            public int cyBottomHeight;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

        public static void ApplyPaletteFromConfig(PhoenixConfig cfg)
        {
            IsLight = (cfg != null) ? cfg.ResolveIsLightTheme() : false;
            if (IsLight)
            {
                BgWindow = Color.FromArgb(245, 246, 249);
                BgSidebar = Color.FromArgb(236, 238, 243);
                BgCard = Color.FromArgb(255, 255, 255);
                BgHeader = Color.FromArgb(240, 242, 246);
                BgControl = Color.FromArgb(230, 233, 240);
                BgHover = Color.FromArgb(221, 224, 233);
                BorderHairline = Color.FromArgb(212, 216, 226);
                TextPrimary = Color.FromArgb(22, 23, 28);
                TextSecondary = Color.FromArgb(76, 80, 92);
                TextMuted = Color.FromArgb(124, 128, 142);
                CrimsonTint = Color.FromArgb(252, 230, 232);
            }
            else
            {
                BgWindow = Color.FromArgb(17, 17, 20);
                BgSidebar = Color.FromArgb(22, 22, 26);
                BgCard = Color.FromArgb(30, 30, 36);
                BgHeader = Color.FromArgb(24, 24, 29);
                BgControl = Color.FromArgb(40, 40, 48);
                BgHover = Color.FromArgb(50, 50, 60);
                BorderHairline = Color.FromArgb(46, 46, 56);
                TextPrimary = Color.FromArgb(244, 244, 246);
                TextSecondary = Color.FromArgb(166, 168, 179);
                TextMuted = Color.FromArgb(114, 117, 130);
                CrimsonTint = Color.FromArgb(52, 20, 26);
            }
        }

        public static void ApplyModernWindowChrome(IntPtr handle)
        {
            try
            {
                int cornerPref = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(handle, 33, ref cornerPref, sizeof(int));

                int darkMode = IsLight ? 0 : 1;
                DwmSetWindowAttribute(handle, 20, ref darkMode, sizeof(int));

                MARGINS margins = new MARGINS { cxLeftWidth = 1, cxRightWidth = 1, cyTopHeight = 1, cyBottomHeight = 1 };
                DwmExtendFrameIntoClientArea(handle, ref margins);
            }
            catch { }
        }

        public static Image GetLogoImage()
        {
            if (_logoImage != null) return _logoImage;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("PhoenixEye.png"))
                {
                    if (s != null)
                    {
                        using (Image tmp = Image.FromStream(s))
                        {
                            _logoImage = new Bitmap(tmp);
                            return _logoImage;
                        }
                    }
                }
            }
            catch { }

            try
            {
                Icon ic = GetAppIcon();
                if (ic != null) _logoImage = ic.ToBitmap();
            }
            catch { }
            return _logoImage;
        }

        public static Icon GetAppIcon()
        {
            if (_appIcon != null) return _appIcon;
            try
            {
                _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }
            if (_appIcon == null) _appIcon = SystemIcons.Application;
            return _appIcon;
        }

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public static class AdaptiveWindowLayout
    {
        public const int DefaultPreviewMinWidth = 520;
        public const int DefaultPreviewMinHeight = 360;
        public const int DefaultSettingsPreferredWidth = 890;
        public const int DefaultSettingsPreferredHeight = 646;
        public const int DefaultSettingsMinWidth = 640;
        public const int DefaultSettingsMinHeight = 420;

        public static Rectangle NormalizeWorkingArea(Rectangle workingArea)
        {
            if (workingArea.Width <= 0 || workingArea.Height <= 0)
                return new Rectangle(0, 0, 1280, 720);
            return workingArea;
        }

        public static Screen ResolveScreenForHandleOrCursor(IntPtr windowHandle)
        {
            try
            {
                if (windowHandle != IntPtr.Zero)
                {
                    Screen fromHandle = Screen.FromHandle(windowHandle);
                    if (fromHandle != null) return fromHandle;
                }
            }
            catch { }

            try
            {
                Screen fromCursor = Screen.FromPoint(Cursor.Position);
                if (fromCursor != null) return fromCursor;
            }
            catch { }

            return Screen.PrimaryScreen;
        }

        public static Rectangle GetWorkingAreaOrFallback(Screen screen)
        {
            if (screen != null) return NormalizeWorkingArea(screen.WorkingArea);
            try
            {
                if (Screen.PrimaryScreen != null)
                    return NormalizeWorkingArea(Screen.PrimaryScreen.WorkingArea);
            }
            catch { }
            return new Rectangle(0, 0, 1280, 720);
        }

        public static Size ComputePreviewMinimumSize(Rectangle workingArea)
        {
            Rectangle wa = NormalizeWorkingArea(workingArea);
            int maxW = Math.Max(320, wa.Width - 36);
            int maxH = Math.Max(240, wa.Height - 36);
            return new Size(Math.Min(DefaultPreviewMinWidth, maxW), Math.Min(DefaultPreviewMinHeight, maxH));
        }

        public static Size ComputePreviewMaxFloatingSize(Rectangle workingArea)
        {
            Rectangle wa = NormalizeWorkingArea(workingArea);
            Size minSize = ComputePreviewMinimumSize(wa);
            int marginX = Math.Max(32, Math.Min(96, wa.Width / 16));
            int marginY = Math.Max(32, Math.Min(96, wa.Height / 14));
            int maxW = Math.Min(wa.Width - marginX * 2, (int)Math.Round(wa.Width * 0.84));
            int maxH = Math.Min(wa.Height - marginY * 2, (int)Math.Round(wa.Height * 0.84));
            maxW = Math.Max(minSize.Width, Math.Min(Math.Max(minSize.Width, wa.Width - 20), maxW));
            maxH = Math.Max(minSize.Height, Math.Min(Math.Max(minSize.Height, wa.Height - 20), maxH));
            return new Size(maxW, maxH);
        }

        public static Size ComputeAdaptivePreviewSize(Rectangle workingArea)
        {
            Rectangle wa = NormalizeWorkingArea(workingArea);
            Size minSize = ComputePreviewMinimumSize(wa);
            Size maxFloating = ComputePreviewMaxFloatingSize(wa);

            double widthRatio = (wa.Width <= 1440) ? 0.64 : ((wa.Width <= 2000) ? 0.60 : 0.52);
            double heightRatio = (wa.Height <= 860) ? 0.68 : ((wa.Height <= 1150) ? 0.68 : 0.60);

            int targetW = (int)Math.Round(wa.Width * widthRatio);
            int targetH = (int)Math.Round(wa.Height * heightRatio);

            int capW = (wa.Width >= 2400) ? 1320 : 1140;
            int capH = (wa.Height >= 1300) ? 860 : 740;
            if (targetW > capW) targetW = capW;
            if (targetH > capH) targetH = capH;

            if (wa.Width >= wa.Height)
            {
                int maxAspectW = (int)Math.Round(targetH * 1.68);
                if (targetW > maxAspectW) targetW = maxAspectW;
            }
            else
            {
                int maxAspectH = (int)Math.Round(targetW * 1.30);
                if (targetH > maxAspectH) targetH = maxAspectH;
            }

            targetW = Clamp(targetW, minSize.Width, maxFloating.Width);
            targetH = Clamp(targetH, minSize.Height, maxFloating.Height);
            return new Size(targetW, targetH);
        }

        public static Rectangle ComputePreviewBounds(Rectangle workingArea, bool rememberWindowSize, bool hasCustomSize, int savedWidth, int savedHeight)
        {
            Rectangle wa = NormalizeWorkingArea(workingArea);
            Size minSize = ComputePreviewMinimumSize(wa);
            Size maxFloating = ComputePreviewMaxFloatingSize(wa);
            Size size;

            if (rememberWindowSize && hasCustomSize && savedWidth > 0 && savedHeight > 0)
            {
                int w = Clamp(savedWidth, minSize.Width, maxFloating.Width);
                int h = Clamp(savedHeight, minSize.Height, maxFloating.Height);
                size = new Size(w, h);
            }
            else
            {
                size = ComputeAdaptivePreviewSize(wa);
            }

            return CenterSizeInWorkingArea(size, wa);
        }

        public static Size ComputeSettingsMinimumSize(Rectangle workingArea)
        {
            Rectangle wa = NormalizeWorkingArea(workingArea);
            int maxW = Math.Max(460, wa.Width - 36);
            int maxH = Math.Max(340, wa.Height - 36);
            return new Size(Math.Min(DefaultSettingsMinWidth, maxW), Math.Min(DefaultSettingsMinHeight, maxH));
        }

        public static Rectangle ComputeAdaptiveSettingsBounds(Rectangle workingArea)
        {
            Rectangle wa = NormalizeWorkingArea(workingArea);
            Size minSize = ComputeSettingsMinimumSize(wa);

            int safeMaxW = Math.Max(minSize.Width, wa.Width - 20);
            int safeMaxH = Math.Max(minSize.Height, wa.Height - 20);
            int targetMaxW = Math.Min(wa.Width - 40, (int)Math.Round(wa.Width * 0.78));
            int targetMaxH = Math.Min(wa.Height - 40, (int)Math.Round(wa.Height * 0.78));

            int w = Clamp(Math.Min(DefaultSettingsPreferredWidth, targetMaxW), minSize.Width, safeMaxW);
            int h = Clamp(Math.Min(DefaultSettingsPreferredHeight, targetMaxH), minSize.Height, safeMaxH);
            return CenterSizeInWorkingArea(new Size(w, h), wa);
        }

        public static Rectangle ClampBoundsToWorkingArea(Rectangle bounds, Rectangle workingArea, Size minSize, Size maxSize)
        {
            Rectangle wa = NormalizeWorkingArea(workingArea);
            int limMaxW = Math.Max(minSize.Width, Math.Min(maxSize.Width, wa.Width));
            int limMaxH = Math.Max(minSize.Height, Math.Min(maxSize.Height, wa.Height));

            int w = Clamp(bounds.Width, minSize.Width, limMaxW);
            int h = Clamp(bounds.Height, minSize.Height, limMaxH);

            int x = Clamp(bounds.X, wa.Left, Math.Max(wa.Left, wa.Right - w));
            int y = Clamp(bounds.Y, wa.Top, Math.Max(wa.Top, wa.Bottom - h));
            return new Rectangle(x, y, w, h);
        }

        public static Rectangle CenterSizeInWorkingArea(Size size, Rectangle workingArea)
        {
            Rectangle wa = NormalizeWorkingArea(workingArea);
            int w = Math.Min(size.Width, wa.Width);
            int h = Math.Min(size.Height, wa.Height);
            int x = wa.Left + Math.Max(0, (wa.Width - w) / 2);
            int y = wa.Top + Math.Max(0, (wa.Height - h) / 2);
            return new Rectangle(x, y, w, h);
        }

        private static int Clamp(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }

    public class PhoenixMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return AppBrand.BgCard; } }
        public override Color ImageMarginGradientBegin { get { return AppBrand.BgCard; } }
        public override Color ImageMarginGradientMiddle { get { return AppBrand.BgCard; } }
        public override Color ImageMarginGradientEnd { get { return AppBrand.BgCard; } }
        public override Color MenuBorder { get { return AppBrand.BorderHairline; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return AppBrand.CrimsonTint; } }
        public override Color SeparatorDark { get { return AppBrand.BorderHairline; } }
        public override Color SeparatorLight { get { return AppBrand.BorderHairline; } }
    }

    static class Program
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int VK_SPACE = 0x20;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);
        public static readonly int WM_SHOW_SETTINGS = RegisterWindowMessage("PHOENIX_VISION_SHOW_SETTINGS_V6");

        private static LowLevelKeyboardProc _proc = HookCallback;
        private static IntPtr _hookID = IntPtr.Zero;
        private static bool _spaceIsHeld = false;
        private static long _lastSpaceTick = 0;

        private static PreviewForm _previewForm;
        private static SettingsForm _settingsForm;
        private static SignalWindow _signalWindow;
        private static NotifyIcon _trayIcon;
        private static MenuItem _toggleSpaceMenuItem;
        private static Mutex _singleInstanceMutex;
        private static System.Windows.Forms.Timer _hookWatchdog;

        public static PhoenixConfig Config;
        public static string LastLog = "Aucun appui sur Espace detecte pour le moment.";

        private static void ShowThumbnailCheck()
        {
            string details;
            bool shellOk = ThumbnailShellCheck.Run(out details);
            bool registered = ThumbnailRegistrar.IsDllRegisteredOk();
            bool ok = shellOk && registered;
            details = "Activation Phoenix Vision 6.6 : " +
                (registered ? "présente" : "absente ou incomplète") + "\n" + details;
            string message = (ok
                ? "Windows a renvoyé les 5 vignettes de contrôle (PDF, AI, PSD, Dimension, Word)."
                : "Windows n’a pas renvoyé toutes les vignettes de contrôle. Copiez les résultats ci-dessous pour le diagnostic.") +
                "\n\n" + details;
            MessageBox.Show(message, "Contrôle des vignettes Phoenix Vision", MessageBoxButtons.OK,
                ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        [STAThread]
        static void Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => PhoenixConfig.LogCrash("UIThread", e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => PhoenixConfig.LogCrash("AppDomain", e.ExceptionObject as Exception);

            if (args != null && args.Length > 0)
            {
                if (args[0].Equals("/file-details", StringComparison.OrdinalIgnoreCase))
                {
                    if (args.Length == 3)
                        try { UniversalFilePreview.RunShellWorker(args[1], args[2]); } catch { }
                    return;
                }
                if (args[0].Equals("/startup-enable", StringComparison.OrdinalIgnoreCase) ||
                    args[0].Equals("/startup-disable", StringComparison.OrdinalIgnoreCase))
                {
                    PhoenixConfig.SyncStartupRegistry(Application.ExecutablePath,
                        args[0].Equals("/startup-enable", StringComparison.OrdinalIgnoreCase), true);
                    return;
                }
                if (args[0].Equals("/repair-thumbs", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        bool silent = args.Length > 1 && args[1].Equals("/silent", StringComparison.OrdinalIgnoreCase);
                        if (silent || MessageBox.Show("Activer les vignettes Explorateur (PDF, Illustrator, PSD, Dimension, Word) et actualiser le cache Windows ?",
                            "Phoenix Vision", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        {
                            ThumbnailRegistrar.Register(!silent);
                            if (silent && !ThumbnailRegistrar.IsDllRegisteredOk())
                                throw new InvalidOperationException("Les vignettes n'ont pas pu être enregistrées.");
                            if (!silent) ShowThumbnailCheck();
                        }
                    }
                    catch (Exception ex)
                    {
                        PhoenixConfig.LogCrash("RepairThumbs", ex);
                        Environment.ExitCode = 1;
                        if (!(args.Length > 1 && args[1].Equals("/silent", StringComparison.OrdinalIgnoreCase)))
                            MessageBox.Show("Erreur lors de l'activation des vignettes : " + ex.Message, "Phoenix Vision", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return;
                }
                if (args[0].Equals("/check-thumbs", StringComparison.OrdinalIgnoreCase))
                {
                    ShowThumbnailCheck();
                    return;
                }
                if (args[0].Equals("/remove-thumbs", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        bool silent = args.Length > 1 && args[1].Equals("/silent", StringComparison.OrdinalIgnoreCase);
                        if (silent || MessageBox.Show("Retirer les vignettes Phoenix Vision ?", "Phoenix Vision",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        {
                            ThumbnailRegistrar.Unregister();
                            if (!silent) MessageBox.Show("Vignettes Phoenix Vision retirées.", "Phoenix Vision");
                        }
                    }
                    catch (Exception ex)
                    {
                        Environment.ExitCode = 1;
                        PhoenixConfig.LogCrash("RemoveThumbs", ex);
                        if (!(args.Length > 1 && args[1].Equals("/silent", StringComparison.OrdinalIgnoreCase)))
                            MessageBox.Show(ex.Message, "Phoenix Vision", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return;
                }
                if (args[0].Equals("/install-ar-ocr", StringComparison.OrdinalIgnoreCase))
                {
                    try { ThumbnailRegistrar.InstallArabicOcrPackAsAdmin(); }
                    catch (Exception ex)
                    {
                        PhoenixConfig.LogCrash("InstallArOcr", ex);
                        MessageBox.Show("Erreur installation OCR Arabe : " + ex.Message, "Phoenix Vision", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return;
                }
            }

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "Global\\PhoenixVision_SingleInstance_v6", out createdNew);
            if (!createdNew)
            {
                PostMessage(HWND_BROADCAST, WM_SHOW_SETTINGS, IntPtr.Zero, IntPtr.Zero);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Config = PhoenixConfig.Load();
            AppBrand.ApplyPaletteFromConfig(Config);

            _signalWindow = new SignalWindow();
            IntPtr sigHandle = _signalWindow.Handle;

            _previewForm = new PreviewForm();
            IntPtr formHandle = _previewForm.Handle;

            SetupTrayIcon();
            ThreadPool.QueueUserWorkItem(_ => QuickViewDocuments.WarmFolderPreview());
            InstallKeyboardHook();

            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            _hookWatchdog = new System.Windows.Forms.Timer();
            _hookWatchdog.Interval = 30000;
            _hookWatchdog.Tick += (s, e) =>
            {
                // Recrée le raccourci si Windows a retiré le hook sans notification.
                if ((GetAsyncKeyState(VK_SPACE) & 0x8000) == 0)
                {
                    _spaceIsHeld = false;
                    UninstallKeyboardHook();
                    InstallKeyboardHook();
                }
            };
            _hookWatchdog.Start();

            bool silentStart = Config.SilentStartup;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i].Equals("/silent", StringComparison.OrdinalIgnoreCase) ||
                        args[i].Equals("--silent", StringComparison.OrdinalIgnoreCase))
                    {
                        silentStart = true;
                    }
                }
            }

            if (!silentStart)
            {
                _trayIcon.ShowBalloonTip(
                    2200,
                    "Phoenix Vision v" + AppBrand.Version,
                    "Espace : Apercu  |  Y : Traduire sur image/PDF  |  T : Texte",
                    ToolTipIcon.Info);
            }

            Application.Run();

            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            if (_hookWatchdog != null) _hookWatchdog.Stop();
            UninstallKeyboardHook();
            if (_trayIcon != null) _trayIcon.Visible = false;
            try { _singleInstanceMutex.ReleaseMutex(); } catch { }
        }

        private static void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume && _signalWindow != null && !_signalWindow.IsDisposed)
            {
                _signalWindow.BeginInvoke(new Action(() =>
                {
                    UninstallKeyboardHook();
                    InstallKeyboardHook();
                }));
            }
        }

        private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (Config != null && Config.ThemeMode == 0 && _signalWindow != null && !_signalWindow.IsDisposed)
            {
                _signalWindow.BeginInvoke(new Action(() => ApplyThemeEverywhere()));
            }
        }

        private static void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_signalWindow != null && !_signalWindow.IsDisposed)
            {
                _signalWindow.BeginInvoke(new Action(() =>
                {
                    if (_previewForm != null && !_previewForm.IsDisposed)
                        _previewForm.HandleDisplaySettingsChanged();
                    if (_settingsForm != null && !_settingsForm.IsDisposed)
                        _settingsForm.HandleDisplaySettingsChanged();
                }));
            }
        }

        public static void ResetPreviewWindowSize()
        {
            if (_previewForm != null && !_previewForm.IsDisposed)
            {
                _previewForm.ResetToAdaptiveSize();
            }
        }

        public static void ApplyThemeEverywhere()
        {
            AppBrand.ApplyPaletteFromConfig(Config);
            if (_previewForm != null && !_previewForm.IsDisposed)
            {
                _previewForm.ApplyTheme();
            }
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.ApplyTheme();
            }
        }

        public static void InstallKeyboardHook()
        {
            if (_hookID != IntPtr.Zero) return;
            _hookID = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, IntPtr.Zero, 0);
        }

        public static void UninstallKeyboardHook()
        {
            if (_hookID != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookID);
                _hookID = IntPtr.Zero;
            }
        }

        public static bool IsHookActive()
        {
            return _hookID != IntPtr.Zero;
        }

        private static void SetupTrayIcon()
        {
            _trayIcon = new NotifyIcon
            {
                Icon = AppBrand.GetAppIcon(),
                Visible = true,
                Text = "Phoenix Vision v" + AppBrand.Version
            };

            ContextMenu menu = new ContextMenu();
            MenuItem header = new MenuItem("Phoenix Vision v" + AppBrand.Version);
            header.Enabled = false;
            menu.MenuItems.Add(header);
            menu.MenuItems.Add("-");

            MenuItem openSettings = new MenuItem("Panneau de Controle...");
            openSettings.DefaultItem = true;
            openSettings.Click += (s, e) => OpenSettingsTab(0);
            menu.MenuItems.Add(openSettings);

            _toggleSpaceMenuItem = new MenuItem("Apercu Barre d'Espace actif");
            _toggleSpaceMenuItem.Checked = Config.SpacebarEnabled;
            _toggleSpaceMenuItem.Click += (s, e) => ToggleSpacebarQuick();
            menu.MenuItems.Add(_toggleSpaceMenuItem);

            menu.MenuItems.Add("Ouvrir un fichier en apercu...", (s, e) => PickAndPreviewFile());
            menu.MenuItems.Add("Ouvrir un dossier en apercu...", (s, e) => PickAndPreviewFolder());

            menu.MenuItems.Add("Vider le cache disque", (s, e) =>
            {
                int n = PreviewCache.Clear();
                _trayIcon.ShowBalloonTip(1800, "Phoenix Vision", n + " fichier(s) supprime(s) du cache.", ToolTipIcon.Info);
                if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
                    _settingsForm.RefreshDashboardStats();
            });

            menu.MenuItems.Add("-");
            menu.MenuItems.Add("Aide, Version & A propos...", (s, e) => OpenSettingsTab(3));
            menu.MenuItems.Add("-");

            menu.MenuItems.Add("Quitter", (s, e) =>
            {
                _trayIcon.Visible = false;
                if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.ForceClose();
                if (_previewForm != null && !_previewForm.IsDisposed) _previewForm.ForceClose();
                Application.Exit();
            });

            _trayIcon.ContextMenu = menu;
            _trayIcon.DoubleClick += (s, e) => OpenSettingsTab(0);
        }

        public static void ToggleSpacebarQuick()
        {
            Config.SpacebarEnabled = !Config.SpacebarEnabled;
            Config.Save(Application.ExecutablePath);
            RefreshTrayState();
            if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
            {
                _settingsForm.ReloadFromConfig();
            }
        }

        public static void PickAndPreviewFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choisir un dossier à prévisualiser";
                dialog.ShowNewFolderButton = false;
                if (dialog.ShowDialog() == DialogResult.OK && Directory.Exists(dialog.SelectedPath))
                    _previewForm.ShowFile(dialog.SelectedPath);
            }
        }

        public static void PickAndPreviewFile()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Phoenix Vision — Choisir un fichier";
                ofd.Filter = "Tous les formats supportes|*.ai;*.eps;*.svg;*.psd;*.psb;*.pdf;*.dn;*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.bmp;*.webp;*.gif;*.docx;*.docm;*.xlsx;*.xlsm;*.pptx;*.pptm;*.txt;*.md;*.csv|Tous les fichiers|*.*";
                if (ofd.ShowDialog() == DialogResult.OK && File.Exists(ofd.FileName))
                {
                    _previewForm.ShowFile(ofd.FileName);
                }
            }
        }

        public static void RefreshTrayState()
        {
            if (_toggleSpaceMenuItem != null)
                _toggleSpaceMenuItem.Checked = Config.SpacebarEnabled;
            if (_trayIcon != null)
            {
                string state = Config.SpacebarEnabled ? "Actif" : "En pause";
                _trayIcon.Text = "Phoenix Vision v" + AppBrand.Version + " (" + state + ")";
            }
        }

        public static void OpenSettings()
        {
            OpenSettingsTab(0);
        }

        public static void OpenSettingsTab(int tabIndex)
        {
            if (_settingsForm == null || _settingsForm.IsDisposed)
            {
                _settingsForm = new SettingsForm();
            }
            _settingsForm.ReloadFromConfig();
            _settingsForm.SelectTabPublic(tabIndex);
            if (!_settingsForm.Visible)
            {
                _settingsForm.AdaptToActiveScreen();
                _settingsForm.Show();
            }
            if (_settingsForm.WindowState == FormWindowState.Minimized)
                _settingsForm.WindowState = FormWindowState.Normal;
            _settingsForm.BringToFront();
            _settingsForm.Activate();
        }

        public static string BuildDiagnosticReport()
        {
            bool gsBundled, imBundled;
            string gsPath = PhoenixConfig.FindGhostscriptExecutable(out gsBundled);
            string imPath = PhoenixConfig.FindMagickExecutable(out imBundled);
            bool winPdfOk = NativeWindowsPdfEngine.IsAvailable();
            string ocrLangs = PhoenixConfig.GetInstalledWindowsOcrLanguages();

            long cacheBytes;
            int cacheCount = PreviewCache.GetStats(out cacheBytes);

            string themeLabel = Config.ThemeMode == 0
                ? ("Auto Windows (" + (AppBrand.IsLight ? "Clair" : "Sombre") + ")")
                : (Config.ThemeMode == 2 ? "Clair Windows" : "Sombre Obsidian");

            string gsState = string.IsNullOrEmpty(gsPath)
                ? "Absent (lancez 0_Embarquer_Moteurs.bat)"
                : (gsBundled ? "EMBARQUÉ (" + gsPath + ")" : "Système (" + gsPath + ")");
            string imState = string.IsNullOrEmpty(imPath)
                ? "Absent (lancez 0_Embarquer_Moteurs.bat)"
                : (imBundled ? "EMBARQUÉ (" + imPath + ")" : "Système (" + imPath + ")");

            return
                "PHOENIX VISION v" + PhoenixConfig.AppVersionString + " (Build " + PhoenixConfig.AppBuildDate + ") — Édition Tout-en-Un\r\n" +
                "Theme actif                  : " + themeLabel + "\r\n" +
                "Cadre d'apercu               : " + Config.PreviewBoxPx + "px max (Affinage zoom 2600px)\r\n" +
                "Ghostscript (AI/PDF/EPS)     : " + gsState + "\r\n" +
                "ImageMagick (PSD/SVG/WebP)   : " + imState + "\r\n" +
                "Moteur natif Windows.Data.Pdf: " + (winPdfOk ? "OK (Repli)" : "Indisponible") + "\r\n" +
                "OCR WinRT Natif              : " + (NativeWindowsOcrEngine.IsAvailable() ? "OK (Direct C#, 0 PowerShell)" : "Indisponible") + "\r\n" +
                "Packs OCR Windows            : " + ocrLangs + "\r\n" +
                "Hook clavier Windows         : " + (IsHookActive() ? "ACTIF (OK)" : "INACTIF") + "\r\n" +
                "Cache disque                 : " + cacheCount + " fichier(s) (" + PreviewCache.FormatBytes(cacheBytes) + " / max " + Config.CacheMaxMB + " Mo)\r\n" +
                "--------------------------------------------------\r\n" +
                ThumbnailRegistrar.GetRegistryDiagnostic() + "\r\n" +
                "--------------------------------------------------\r\n" +
                "Dernier appui Espace :\r\n" + LastLog;
        }

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                Keys key = (Keys)Marshal.ReadInt32(lParam);

                if (msg == WM_KEYUP && key == Keys.Space)
                {
                    _spaceIsHeld = false;
                }
                else if (msg == WM_KEYDOWN)
                {
                    if (_previewForm != null && _previewForm.Visible && IsPreviewInputWindow())
                    {
                        if (key == Keys.Space)
                        {
                            if (!_spaceIsHeld)
                            {
                                _spaceIsHeld = true;
                                _signalWindow.BeginInvoke(new Action(() => _previewForm.HidePreview()));
                            }
                            return (IntPtr)1;
                        }
                        if (key == Keys.Escape)
                        {
                            _signalWindow.BeginInvoke(new Action(() => _previewForm.HidePreview()));
                            return (IntPtr)1;
                        }
                        if (Config.EnableKeyboardNav && key == Keys.Right)
                        {
                            _signalWindow.BeginInvoke(new Action(() => _previewForm.NavigateSibling(1)));
                            return (IntPtr)1;
                        }
                        if (Config.EnableKeyboardNav && key == Keys.Left)
                        {
                            _signalWindow.BeginInvoke(new Action(() => _previewForm.NavigateSibling(-1)));
                            return (IntPtr)1;
                        }
                        if (Config.EnableMultiPageNav && key == Keys.PageDown)
                        {
                            _signalWindow.BeginInvoke(new Action(() => _previewForm.NavigatePage(1)));
                            return (IntPtr)1;
                        }
                        if (Config.EnableMultiPageNav && key == Keys.PageUp)
                        {
                            _signalWindow.BeginInvoke(new Action(() => _previewForm.NavigatePage(-1)));
                            return (IntPtr)1;
                        }
                    }
                    else if (key == Keys.Space && Config.SpacebarEnabled)
                    {
                        long now = Environment.TickCount;
                        if (_spaceIsHeld || (GetAsyncKeyState(0x11) & 0x8000) != 0 ||
                            (GetAsyncKeyState(0x12) & 0x8000) != 0 ||
                            (GetAsyncKeyState(0x10) & 0x8000) != 0 ||
                            (GetAsyncKeyState(0x5B) & 0x8000) != 0 ||
                            (GetAsyncKeyState(0x5C) & 0x8000) != 0)
                        {
                            return CallNextHookEx(_hookID, nCode, wParam, lParam);
                        }

                        IntPtr fg = GetForegroundWindow();
                        string cls = GetWindowClass(fg);
                        if (IsExplorerOrDesktop(cls) && !IsRenamingFile(fg))
                        {
                            _spaceIsHeld = true;
                            _lastSpaceTick = now;
                            _signalWindow.BeginInvoke(new Action(() => TryOpenPreviewForWindow(fg, cls)));
                            return (IntPtr)1;
                        }
                    }
                }
            }
            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }

        private static bool IsPreviewInputWindow()
        {
            IntPtr foreground = GetForegroundWindow();
            if (_previewForm != null && _previewForm.IsHandleCreated && foreground == _previewForm.Handle) return true;
            return IsExplorerOrDesktop(GetWindowClass(foreground)) && !IsRenamingFile(foreground);
        }

        private static string GetWindowClass(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return "";
            StringBuilder cls = new StringBuilder(256);
            GetClassName(hwnd, cls, cls.Capacity);
            return cls.ToString();
        }

        private static bool IsExplorerOrDesktop(string cls)
        {
            return cls == "CabinetWClass" || cls == "ExploreWClass" || cls == "Progman" || cls == "WorkerW";
        }

        private static bool IsRenamingFile(IntPtr hwnd)
        {
            try
            {
                uint threadId = GetWindowThreadProcessId(hwnd, IntPtr.Zero);
                GUITHREADINFO info = new GUITHREADINFO();
                info.cbSize = Marshal.SizeOf(info);
                if (GetGUIThreadInfo(threadId, ref info) && info.hwndFocus != IntPtr.Zero)
                {
                    string focusCls = GetWindowClass(info.hwndFocus);
                    if (focusCls == "Edit" || focusCls == "RichEditD2DPT" || focusCls.Contains("Search"))
                        return true;
                }
            }
            catch { }
            return false;
        }

        private static int _selectionRequestId;
        private static int _selectionWorkers;

        private static void ReleaseShellObject(object value)
        {
            if (value != null && Marshal.IsComObject(value))
                try { Marshal.ReleaseComObject(value); } catch { }
        }

        private static string GetSelectedDesktopFile(out bool available)
        {
            available = false;
            object shellObject = null, windowsObject = null, desktopObject = null;
            object documentObject = null, itemsObject = null, itemObject = null;
            try
            {
                shellObject = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic shell = shellObject;
                windowsObject = shell.Windows();
                dynamic windows = windowsObject;
                object location = 0, root = null;
                int hwnd = 0;
                // SWC_DESKTOP et SWFO_NEEDDISPATCH.
                desktopObject = windows.FindWindowSW(ref location, ref root, 8, ref hwnd, 1);
                if (desktopObject == null) return null;
                dynamic desktop = desktopObject;
                documentObject = desktop.Document;
                dynamic document = documentObject;
                itemsObject = document.SelectedItems();
                dynamic items = itemsObject;
                available = true;
                if (items == null || (int)items.Count == 0) return null;
                itemObject = items.Item(0);
                dynamic item = itemObject;
                return (string)item.Path;
            }
            catch { return null; }
            finally
            {
                ReleaseShellObject(itemObject);
                ReleaseShellObject(itemsObject);
                ReleaseShellObject(documentObject);
                ReleaseShellObject(desktopObject);
                ReleaseShellObject(windowsObject);
                ReleaseShellObject(shellObject);
            }
        }

        private static void TryOpenPreviewForWindow(IntPtr fg, string cls)
        {
            int request = Interlocked.Increment(ref _selectionRequestId);
            if (Interlocked.Increment(ref _selectionWorkers) > 4)
            {
                Interlocked.Decrement(ref _selectionWorkers);
                LastLog = "Sélection de l'Explorateur occupée. Réessayez.";
                return;
            }
            Thread worker = new Thread(() =>
            {
                try
                {
                    string file = null;
                    string method;
                    if (cls == "CabinetWClass" || cls == "ExploreWClass")
                    {
                        method = "Explorateur";
                        file = GetSelectedExplorerFile(fg);
                    }
                    else
                    {
                        method = "Bureau";
                        bool available;
                        file = GetSelectedDesktopFile(out available);
                        if (!available && GetForegroundWindow() == fg && request == _selectionRequestId)
                        {
                            method = "Presse-papiers (secours)";
                            file = GetSelectedFileViaClipboard(fg);
                        }
                    }
                    bool valid = !string.IsNullOrEmpty(file) && Path.IsPathRooted(file);
                    LastLog = string.Format("Fenêtre : {0}\nMéthode : {1}\nÉlément : {2}", cls, method, file ?? "(aucun)");
                    if (!valid || request != _selectionRequestId || GetForegroundWindow() != fg) return;
                    _signalWindow.BeginInvoke(new Action(() =>
                    {
                        if (request == _selectionRequestId && GetForegroundWindow() == fg &&
                            _previewForm != null && !_previewForm.Visible)
                            _previewForm.ShowFile(file, fg);
                    }));
                }
                catch (Exception ex) { LastLog = "Sélection : " + ex.Message; }
                finally { Interlocked.Decrement(ref _selectionWorkers); }
            });
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }
        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IComServiceProvider
        {
            [PreserveSig]
            int QueryService(ref Guid guidService, ref Guid riid, out IntPtr ppvObject);
        }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IComShellBrowser
        {
            [PreserveSig]
            int GetWindow(out IntPtr phwnd);
        }

        private static IntPtr GetShellWindowTabHwnd(object shellWin)
        {
            IntPtr browserPtr = IntPtr.Zero;
            try
            {
                IComServiceProvider sp = shellWin as IComServiceProvider;
                if (sp == null) return IntPtr.Zero;
                Guid sidTopLevelBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
                Guid iidShellBrowser = new Guid("000214E2-0000-0000-C000-000000000046");
                if (sp.QueryService(ref sidTopLevelBrowser, ref iidShellBrowser, out browserPtr) == 0 && browserPtr != IntPtr.Zero)
                {
                    IComShellBrowser browser = (IComShellBrowser)Marshal.GetObjectForIUnknown(browserPtr);
                    IntPtr tabHwnd;
                    if (browser.GetWindow(out tabHwnd) == 0) return tabHwnd;
                }
            }
            catch { }
            finally
            {
                if (browserPtr != IntPtr.Zero) try { Marshal.Release(browserPtr); } catch { }
            }
            return IntPtr.Zero;
        }

        private static string GetSelectedExplorerFile(IntPtr fg)
        {
            object shellObj = null;
            try
            {
                // Sous Windows 11 avec onglets, le premier enfant ShellTabWindowClass correspond a l'onglet actif
                IntPtr activeTab = FindWindowEx(fg, IntPtr.Zero, "ShellTabWindowClass", null);
                if (activeTab == IntPtr.Zero)
                    activeTab = FindWindowEx(fg, IntPtr.Zero, "TabWindowClass", null);

                Type shellType = Type.GetTypeFromProgID("Shell.Application");
                shellObj = Activator.CreateInstance(shellType);
                dynamic shell = shellObj;
                dynamic windows = shell.Windows();
                string fallbackPath = null;

                foreach (dynamic win in windows)
                {
                    try
                    {
                        IntPtr winHwnd = new IntPtr(Convert.ToInt64(win.HWND));
                        if (winHwnd != fg) continue;

                        if (activeTab != IntPtr.Zero)
                        {
                            IntPtr tabHwnd = GetShellWindowTabHwnd((object)win);
                            if (tabHwnd == activeTab)
                            {
                                dynamic activeItems = win.Document.SelectedItems();
                                if (activeItems != null && activeItems.Count > 0)
                                    return (string)activeItems.Item(0).Path;
                                return null;
                            }
                        }

                        if (fallbackPath == null)
                        {
                            dynamic items = win.Document.SelectedItems();
                            if (items != null && items.Count > 0)
                                fallbackPath = (string)items.Item(0).Path;
                        }
                    }
                    catch { }
                }
                return fallbackPath;
            }
            catch { }
            finally
            {
                if (shellObj != null)
                {
                    try { Marshal.ReleaseComObject(shellObj); } catch { }
                }
            }
            return null;
        }

        private static string GetSelectedFileViaClipboard(IntPtr foreground)
        {
            IDataObject oldData = null;
            uint copiedSequence = 0;
            try
            {
                for (int i = 0; i < 8 && (GetAsyncKeyState(VK_SPACE) & 0x8000) != 0; i++)
                    Thread.Sleep(12);
                if (GetForegroundWindow() != foreground) return null;
                try { oldData = Clipboard.GetDataObject(); } catch { return null; }
                uint originalSequence = GetClipboardSequenceNumber();
                SendKeys.SendWait("^c");
                for (int i = 0; i < 12; i++)
                {
                    Thread.Sleep(12);
                    uint sequence = GetClipboardSequenceNumber();
                    if (sequence == originalSequence) continue;
                    copiedSequence = sequence;
                    if (Clipboard.ContainsFileDropList())
                    {
                        StringCollection files = Clipboard.GetFileDropList();
                        return files != null && files.Count > 0 ? files[0] : null;
                    }
                    return null;
                }
            }
            catch { }
            finally
            {
                if (oldData != null && copiedSequence != 0 && GetClipboardSequenceNumber() == copiedSequence)
                    try { Clipboard.SetDataObject(oldData, true); } catch { }
            }
            return null;
        }

        [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
        private class SignalWindow : Control
        {
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_SHOW_SETTINGS)
                {
                    OpenSettings();
                }
                base.WndProc(ref m);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hwndActive;
            public IntPtr hwndFocus;
            public IntPtr hwndCapture;
            public IntPtr hwndMenuOwner;
            public IntPtr hwndMoveSize;
            public IntPtr hwndCaret;
            public Rectangle rcCaret;
        }

        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string windowTitle);
        [DllImport("user32.dll")] static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] static extern int RegisterWindowMessage(string lpString);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);
    }

    static class PreviewCache
    {
        public static readonly string CacheDir = PhoenixConfig.SharedCacheDir;

        public static string GetCachePath(string filePath, int boxPx, int quality, int page)
        {
            if (!Directory.Exists(CacheDir)) Directory.CreateDirectory(CacheDir);
            FileInfo fi = new FileInfo(filePath);
            string key = "pv63|" + filePath.ToLowerInvariant() + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks + "|" + boxPx + "|" + quality + "|p" + page;
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(key));
                string hex = BitConverter.ToString(hash).Replace("-", "");
                return Path.Combine(CacheDir, hex + ".jpg");
            }
        }

        public static string GetOcrCachePath(string filePath, int page, int rotDeg, string lang, int width, int height)
        {
            if (!Directory.Exists(CacheDir)) Directory.CreateDirectory(CacheDir);
            FileInfo fi = new FileInfo(filePath);
            string key = "ocr51|" + filePath.ToLowerInvariant() + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks + "|p" + page + "|r" + rotDeg + "|l" + (lang ?? "auto") + "|" + width + "x" + height;
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(key));
                string hex = BitConverter.ToString(hash).Replace("-", "");
                return Path.Combine(CacheDir, hex + ".ocr.txt");
            }
        }

        public static string GetTranslationCachePath(string filePath, int page, int rotDeg, string ocrLang, string targetLang, int width, int height)
        {
            if (!Directory.Exists(CacheDir)) Directory.CreateDirectory(CacheDir);
            FileInfo fi = new FileInfo(filePath);
            string key = "tr51|" + filePath.ToLowerInvariant() + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks + "|p" + page + "|r" + rotDeg + "|o" + (ocrLang ?? "auto") + "|t" + (targetLang ?? "fr") + "|" + width + "x" + height;
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(key));
                string hex = BitConverter.ToString(hash).Replace("-", "");
                return Path.Combine(CacheDir, hex + ".tr.txt");
            }
        }

        private static readonly ImageCodecInfo JpegCodec = FindJpegCodec();

        private static ImageCodecInfo FindJpegCodec()
        {
            foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
                if (codec.FormatID == ImageFormat.Jpeg.Guid) return codec;
            return null;
        }

        public static void SaveJpeg(Image image, string path, int quality)
        {
            if (JpegCodec == null)
            {
                image.Save(path, ImageFormat.Jpeg);
                return;
            }
            using (EncoderParameters parameters = new EncoderParameters(1))
            {
                parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)Math.Max(65, Math.Min(95, quality)));
                image.Save(path, JpegCodec, parameters);
            }
        }
        public static int GetStats(out long totalBytes)
        {
            totalBytes = 0;
            int count = 0;
            try
            {
                if (!Directory.Exists(CacheDir)) return 0;
                FileInfo[] files = new DirectoryInfo(CacheDir).GetFiles("*.*");
                for (int i = 0; i < files.Length; i++)
                {
                    if (files[i].Name.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase)) continue;
                    count++;
                    totalBytes += files[i].Length;
                }
            }
            catch { }
            return count;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " o";
            if (bytes < 1024 * 1024) return string.Format("{0:0.0} Ko", bytes / 1024.0);
            return string.Format("{0:0.00} Mo", bytes / (1024.0 * 1024.0));
        }

        public static void TrimIfNeeded(int maxMB)
        {
            try
            {
                if (!Directory.Exists(CacheDir)) return;
                DirectoryInfo di = new DirectoryInfo(CacheDir);
                FileInfo[] files = di.GetFiles("*.jpg");
                long maxBytes = (long)Math.Max(20, maxMB) * 1024L * 1024L;
                long total = 0;
                for (int i = 0; i < files.Length; i++) total += files[i].Length;

                if (total <= maxBytes && files.Length <= 240) return;

                Array.Sort(files, (a, b) => a.LastAccessTimeUtc.CompareTo(b.LastAccessTimeUtc));
                long target = (long)(maxBytes * 0.70);
                for (int i = 0; i < files.Length; i++)
                {
                    if (total <= target && (files.Length - i) <= 160) break;
                    try
                    {
                        total -= files[i].Length;
                        files[i].Delete();
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static int Clear()
        {
            int count = 0;
            try
            {
                if (Directory.Exists(CacheDir))
                {
                    string[] files = Directory.GetFiles(CacheDir);
                    for (int i = 0; i < files.Length; i++)
                    {
                        if (files[i].EndsWith(".ps1", StringComparison.OrdinalIgnoreCase)) continue;
                        try { File.Delete(files[i]); count++; } catch { }
                    }
                }
            }
            catch { }
            return count;
        }
    }

    // ---------------------------------------------------------
    // Controles UI calibres (Dark Obsidian & Clair Windows, 0 bordure blanche)
    // ---------------------------------------------------------
    public class PhoenixToggle : Control
    {
        private bool _checked;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public PhoenixToggle()
        {
            this.DoubleBuffered = true;
            this.Size = new Size(44, 22);
            this.Cursor = Cursors.Hand;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            this.Checked = !this.Checked;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(this.Parent != null ? this.Parent.BackColor : AppBrand.BgCard);

            int h = this.Height - 2;
            int w = this.Width - 2;
            Rectangle track = new Rectangle(1, 1, w, h);

            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddArc(track.X, track.Y, h, h, 90, 180);
                path.AddArc(track.Right - h, track.Y, h, h, 270, 180);
                path.CloseFigure();

                Color offColor = AppBrand.IsLight ? Color.FromArgb(196, 200, 212) : Color.FromArgb(58, 58, 70);
                using (SolidBrush bg = new SolidBrush(_checked ? AppBrand.Crimson : offColor))
                {
                    g.FillPath(bg, path);
                }
            }

            int knobSize = h - 4;
            int knobX = _checked ? (track.Right - knobSize - 2) : (track.X + 2);
            Rectangle knob = new Rectangle(knobX, track.Y + 2, knobSize, knobSize);

            using (SolidBrush kb = new SolidBrush(Color.White))
            {
                g.FillEllipse(kb, knob);
            }
        }
    }

    public class PhoenixButton : Control
    {
        private bool _hover = false;
        private bool _down = false;
        private bool _isPrimary = false;

        public bool IsPrimary
        {
            get { return _isPrimary; }
            set { _isPrimary = value; Invalidate(); }
        }

        public PhoenixButton()
        {
            this.DoubleBuffered = true;
            this.Cursor = Cursors.Hand;
            this.Font = new Font("Segoe UI", 8.6f, FontStyle.Bold);
            this.Size = new Size(140, 34);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _down = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(this.Parent != null ? this.Parent.BackColor : AppBrand.BgWindow);

            Rectangle r = new Rectangle(1, 1, this.Width - 2, this.Height - 2);
            Color fill;
            Color fg;
            Color border;

            if (_isPrimary)
            {
                fill = _down ? AppBrand.CrimsonDark : (_hover ? Color.FromArgb(246, 30, 40) : AppBrand.Crimson);
                fg = Color.White;
                border = Color.Transparent;
            }
            else
            {
                fill = _down ? AppBrand.BorderHairline : (_hover ? AppBrand.BgHover : AppBrand.BgControl);
                fg = AppBrand.TextPrimary;
                border = AppBrand.BorderHairline;
            }

            using (GraphicsPath path = AppBrand.RoundedRect(r, 6))
            {
                using (SolidBrush b = new SolidBrush(fill))
                    g.FillPath(b, path);
                if (border != Color.Transparent)
                {
                    using (Pen penBorder = new Pen(border, 1))
                        g.DrawPath(penBorder, path);
                }
            }

            using (SolidBrush tb = new SolidBrush(fg))
            {
                StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(this.Text, this.Font, tb, r, sf);
            }
        }
    }

    // Menu deroulant sur mesure (elimine les bordures blanches Win32 des ComboBox en mode sombre)
    public class PhoenixDropdown : Control
    {
        private List<string> _items = new List<string>();
        private int _selectedIndex = 0;
        private bool _hover = false;

        public event EventHandler SelectedIndexChanged;

        public PhoenixDropdown()
        {
            this.DoubleBuffered = true;
            this.Cursor = Cursors.Hand;
            this.Size = new Size(160, 28);
            this.Font = new Font("Segoe UI", 8.4f, FontStyle.Regular);
        }

        public void SetItems(string[] items)
        {
            _items.Clear();
            if (items != null)
            {
                for (int i = 0; i < items.Length; i++) _items.Add(items[i]);
            }
            if (_selectedIndex >= _items.Count) _selectedIndex = 0;
            Invalidate();
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int clamped = (_items.Count == 0) ? -1 : Math.Max(0, Math.Min(_items.Count - 1, value));
                if (_selectedIndex != clamped)
                {
                    _selectedIndex = clamped;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
                else
                {
                    Invalidate();
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (_items.Count == 0) return;

            ContextMenuStrip cms = new ContextMenuStrip();
            cms.Renderer = new ToolStripProfessionalRenderer(new PhoenixMenuColors());
            cms.ForeColor = AppBrand.TextPrimary;
            cms.Font = this.Font;

            for (int i = 0; i < _items.Count; i++)
            {
                int idx = i;
                ToolStripMenuItem mi = new ToolStripMenuItem(_items[i]);
                mi.ForeColor = AppBrand.TextPrimary;
                mi.Checked = (i == _selectedIndex);
                mi.Click += (s, args) => { this.SelectedIndex = idx; };
                cms.Items.Add(mi);
            }
            cms.Show(this, new Point(0, this.Height + 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(this.Parent != null ? this.Parent.BackColor : AppBrand.BgCard);

            Rectangle r = new Rectangle(1, 1, this.Width - 2, this.Height - 2);
            Color fill = _hover ? AppBrand.BgHover : AppBrand.BgControl;
            Color border = _hover ? AppBrand.Crimson : AppBrand.BorderHairline;

            using (GraphicsPath path = AppBrand.RoundedRect(r, 5))
            {
                using (SolidBrush b = new SolidBrush(fill))
                    g.FillPath(b, path);
                using (Pen p = new Pen(border, 1))
                    g.DrawPath(p, path);
            }

            string txt = (_selectedIndex >= 0 && _selectedIndex < _items.Count) ? _items[_selectedIndex] : "";
            Rectangle textRect = new Rectangle(9, 1, this.Width - 28, this.Height - 2);
            using (SolidBrush tb = new SolidBrush(AppBrand.TextPrimary))
            {
                StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString(txt, this.Font, tb, textRect, sf);
            }

            // Chevron discret a droite
            int cx = this.Width - 15;
            int cy = this.Height / 2;
            using (Pen chev = new Pen(AppBrand.TextSecondary, 1.5f))
            {
                g.DrawLine(chev, cx - 3, cy - 2, cx, cy + 2);
                g.DrawLine(chev, cx, cy + 2, cx + 3, cy - 2);
            }
        }
    }

    public class SidebarNavItem : Control
    {
        private bool _selected = false;
        private bool _hover = false;
        public string Subtitle;

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; Invalidate(); }
        }

        public SidebarNavItem(string title, string subtitle)
        {
            this.DoubleBuffered = true;
            this.Text = title;
            this.Subtitle = subtitle;
            this.Size = new Size(192, 46);
            this.Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(AppBrand.BgSidebar);

            Rectangle r = new Rectangle(6, 2, this.Width - 12, this.Height - 4);
            if (_selected || _hover)
            {
                Color bg = _selected ? AppBrand.CrimsonTint : AppBrand.BgHover;
                using (GraphicsPath path = AppBrand.RoundedRect(r, 6))
                using (SolidBrush b = new SolidBrush(bg))
                {
                    g.FillPath(b, path);
                }
            }

            if (_selected)
            {
                using (SolidBrush bar = new SolidBrush(AppBrand.Crimson))
                    g.FillRectangle(bar, 6, 8, 3, Math.Max(8, this.Height - 16));
            }

            Color titleCol = _selected ? (AppBrand.IsLight ? AppBrand.CrimsonDark : Color.White) : AppBrand.TextPrimary;
            Color subCol = _selected ? (AppBrand.IsLight ? AppBrand.Crimson : Color.FromArgb(228, 165, 170)) : AppBrand.TextMuted;

            bool compactH = this.Height <= 42;
            int textX = (this.Width < 168) ? 14 : 18;
            int textW = Math.Max(40, this.Width - textX - 10);
            Rectangle titleRect = new Rectangle(textX, compactH ? 4 : 7, textW, 18);
            Rectangle subRect = new Rectangle(textX, compactH ? 21 : 25, textW, 15);

            using (Font fTitle = new Font("Segoe UI", this.Width < 168 ? 8.6f : 9.2f, _selected ? FontStyle.Bold : FontStyle.Regular))
            using (Font fSub = new Font("Segoe UI", 7.4f, FontStyle.Regular))
            using (SolidBrush bTitle = new SolidBrush(titleCol))
            using (SolidBrush bSub = new SolidBrush(subCol))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString(this.Text, fTitle, bTitle, titleRect, sf);
                g.DrawString(this.Subtitle, fSub, bSub, subRect, sf);
            }
        }
    }

    // ---------------------------------------------------------
    // Canvas 60 FPS Fluide avec Live Text (Arabe RTL + Multilingue)
    // ET Superposition de Traduction In-Place (multi-lignes adaptatives)
    // ---------------------------------------------------------
    public class ZoomCanvas : Control
    {
        private Image _image;
        private float _zoom = 1.0f;
        private float _baseWidth = 1.0f;
        private bool _fitToWindow = true;
        private bool _zoomEnabled = true;
        private PointF _pan = new PointF(0, 0);
        private bool _panning = false;
        private Point _panDragStart;
        private PointF _panOrigin;
        private int _bgMode = 0;

        private bool _isInteracting = false;
        private System.Windows.Forms.Timer _hqSettleTimer;

        private List<OcrWord> _ocrWords = new List<OcrWord>();
        private HashSet<int> _selectedIndices = new HashSet<int>();
        private bool _textSelectMode = false;
        private bool _selectingWords = false;
        private bool _marqueeSelecting = false;
        private int _anchorWordIndex = -1;
        private Point _marqueeStart;
        private Point _marqueeEnd;

        private List<TranslationBlock> _translationBlocks = new List<TranslationBlock>();
        private bool _showTranslatedOverlay = false;

        public event EventHandler ZoomChanged;
        public event EventHandler SelectionChanged;
        public event Action<int> PageScrollRequested;

        public ZoomCanvas()
        {
            this.DoubleBuffered = true;
            this.BackColor = AppBrand.BgWindow;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            _hqSettleTimer = new System.Windows.Forms.Timer();
            _hqSettleTimer.Interval = 70;
            _hqSettleTimer.Tick += (s, e) =>
            {
                _hqSettleTimer.Stop();
                _isInteracting = false;
                Invalidate();
            };
        }

        private void NotifyFastInteraction()
        {
            _isInteracting = true;
            _hqSettleTimer.Stop();
            _hqSettleTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _hqSettleTimer != null)
            {
                _hqSettleTimer.Dispose();
                _hqSettleTimer = null;
            }
            base.Dispose(disposing);
        }

        public bool ZoomEnabled
        {
            get { return _zoomEnabled; }
            set
            {
                if (_zoomEnabled == value) return;
                _zoomEnabled = value;
                if (!_zoomEnabled)
                {
                    _panning = false;
                    ResetZoom();
                }
            }
        }

        public int BgMode
        {
            get { return _bgMode; }
            set { _bgMode = value % 4; Invalidate(); }
        }

        public bool TextSelectMode
        {
            get { return _textSelectMode; }
            set
            {
                _textSelectMode = value;
                this.Cursor = _textSelectMode ? Cursors.IBeam : Cursors.Default;
                Invalidate();
            }
        }

        public bool ShowTranslatedOverlay
        {
            get { return _showTranslatedOverlay; }
            set
            {
                _showTranslatedOverlay = value;
                Invalidate();
                RaiseSelectionChanged();
            }
        }

        public int TranslationBlockCount { get { return _translationBlocks.Count; } }
        public int WordCount { get { return _ocrWords.Count; } }
        public int SelectedWordCount { get { return _selectedIndices.Count; } }
        public bool HasTextSelection { get { return _selectedIndices.Count > 0; } }

        // Copie directe en memoire (fonctionne meme quand le cache disque est desactive)
        public List<OcrWord> GetOcrWordsCopy()
        {
            List<OcrWord> copy = new List<OcrWord>(_ocrWords.Count);
            for (int i = 0; i < _ocrWords.Count; i++)
            {
                OcrWord w = _ocrWords[i];
                copy.Add(new OcrWord(w.LineIndex, w.Bounds, w.Text));
            }
            return copy;
        }

        public Image Image
        {
            get { return _image; }
            set
            {
                _image = value;
                _baseWidth = (value != null && value.Width > 0) ? (float)value.Width : 1.0f;
                ClearOcrAndTranslationData();
                ResetZoom();
            }
        }

        public void ReplaceImagePreservingView(Image newImage)
        {
            if (newImage == null) return;
            Image old = _image;
            float currentVisualW = (old != null && old.Width > 0) ? (old.Width * GetEffectiveScale()) : newImage.Width;

            if (old != null && old.Width > 0 && old.Height > 0)
            {
                float sx = (float)newImage.Width / old.Width;
                float sy = (float)newImage.Height / old.Height;
                foreach (OcrWord word in _ocrWords) word.Bounds = ScaleBounds(word.Bounds, sx, sy);
                foreach (TranslationBlock block in _translationBlocks) block.Bounds = ScaleBounds(block.Bounds, sx, sy);
            }
            _image = newImage;
            if (!_zoomEnabled)
            {
                _fitToWindow = true;
                _zoom = 1.0f;
                _pan = new PointF(0, 0);
            }
            else if (!_fitToWindow && newImage.Width > 0)
            {
                _zoom = currentVisualW / (float)newImage.Width;
            }
            if (old != null) old.Dispose();
            Invalidate();
            if (ZoomChanged != null) ZoomChanged(this, EventArgs.Empty);
        }

        public static RectangleF ScaleBounds(RectangleF bounds, float sx, float sy)
        {
            return new RectangleF(bounds.X * sx, bounds.Y * sy, bounds.Width * sx, bounds.Height * sy);
        }

        public float PixelUpscaleRatio { get { return GetEffectiveScale(); } }

        public int DisplayZoomPercent
        {
            get
            {
                if (_image == null || _baseWidth <= 0) return 100;
                float visualW = _image.Width * GetEffectiveScale();
                return (int)Math.Round((visualW / _baseWidth) * 100.0f);
            }
        }

        public void SetOcrWords(List<OcrWord> words)
        {
            _ocrWords = words != null ? words : new List<OcrWord>();
            _selectedIndices.Clear();
            _anchorWordIndex = -1;
            Invalidate();
            RaiseSelectionChanged();
        }

        public void SetTranslationBlocks(List<TranslationBlock> blocks, bool showNow)
        {
            _translationBlocks = blocks != null ? blocks : new List<TranslationBlock>();
            _showTranslatedOverlay = showNow && _translationBlocks.Count > 0;
            Invalidate();
            RaiseSelectionChanged();
        }

        public void ClearTranslationData()
        {
            _translationBlocks.Clear();
            _showTranslatedOverlay = false;
            Invalidate();
            RaiseSelectionChanged();
        }

        public void ClearOcrAndTranslationData()
        {
            _ocrWords.Clear();
            _selectedIndices.Clear();
            _anchorWordIndex = -1;
            _selectingWords = false;
            _marqueeSelecting = false;
            _translationBlocks.Clear();
            _showTranslatedOverlay = false;
            Invalidate();
            RaiseSelectionChanged();
        }

        public void ClearSelection()
        {
            if (_selectedIndices.Count == 0) return;
            _selectedIndices.Clear();
            _anchorWordIndex = -1;
            Invalidate();
            RaiseSelectionChanged();
        }

        public void SelectAllText()
        {
            if (_ocrWords.Count == 0) return;
            _selectedIndices.Clear();
            for (int i = 0; i < _ocrWords.Count; i++) _selectedIndices.Add(i);
            Invalidate();
            RaiseSelectionChanged();
        }

        public string GetSelectedText()
        {
            if (_selectedIndices.Count == 0 || _ocrWords.Count == 0) return "";
            List<int> sorted = new List<int>(_selectedIndices);
            sorted.Sort();

            if (_showTranslatedOverlay && _translationBlocks.Count > 0)
            {
                HashSet<int> selLines = new HashSet<int>();
                for (int i = 0; i < sorted.Count; i++)
                {
                    int idx = sorted[i];
                    if (idx >= 0 && idx < _ocrWords.Count)
                        selLines.Add(_ocrWords[idx].LineIndex);
                }
                StringBuilder trSb = new StringBuilder();
                for (int i = 0; i < _translationBlocks.Count; i++)
                {
                    if (selLines.Contains(_translationBlocks[i].LineIndex))
                    {
                        if (trSb.Length > 0) trSb.Append("\r\n");
                        trSb.Append(_translationBlocks[i].TranslatedText);
                    }
                }
                if (trSb.Length > 0) return trSb.ToString();
            }

            return BuildOrderedTextFromIndices(sorted);
        }

        public string GetAllDetectedText()
        {
            if (_ocrWords.Count == 0) return "";
            List<int> all = new List<int>(_ocrWords.Count);
            for (int i = 0; i < _ocrWords.Count; i++) all.Add(i);
            return BuildOrderedTextFromIndices(all);
        }

        public string GetAllTranslatedText()
        {
            if (_translationBlocks.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < _translationBlocks.Count; i++)
            {
                if (i > 0) sb.Append("\r\n");
                sb.Append(_translationBlocks[i].TranslatedText);
            }
            return sb.ToString();
        }

        private string BuildOrderedTextFromIndices(List<int> indices)
        {
            List<int> lineOrder = new List<int>();
            Dictionary<int, List<OcrWord>> byLine = new Dictionary<int, List<OcrWord>>();
            for (int i = 0; i < indices.Count; i++)
            {
                int idx = indices[i];
                if (idx < 0 || idx >= _ocrWords.Count) continue;
                OcrWord w = _ocrWords[idx];
                List<OcrWord> grp;
                if (!byLine.TryGetValue(w.LineIndex, out grp))
                {
                    grp = new List<OcrWord>();
                    byLine[w.LineIndex] = grp;
                    lineOrder.Add(w.LineIndex);
                }
                grp.Add(w);
            }

            StringBuilder sb = new StringBuilder();
            for (int li = 0; li < lineOrder.Count; li++)
            {
                if (li > 0) sb.Append("\r\n");
                List<OcrWord> grp = byLine[lineOrder[li]];
                bool isArabicLine = false;
                for (int k = 0; k < grp.Count; k++)
                {
                    if (PhoenixConfig.ContainsArabicCharacters(grp[k].Text)) { isArabicLine = true; break; }
                }
                if (isArabicLine)
                    grp.Sort((a, b) => b.Bounds.X.CompareTo(a.Bounds.X));
                else
                    grp.Sort((a, b) => a.Bounds.X.CompareTo(b.Bounds.X));

                for (int k = 0; k < grp.Count; k++)
                {
                    if (k > 0) sb.Append(" ");
                    sb.Append(grp[k].Text);
                }
            }
            return sb.ToString();
        }

        public Bitmap RenderCompositeBitmapWithTranslation()
        {
            if (_image == null) return null;
            Bitmap outBmp = new Bitmap(_image.Width, _image.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(outBmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawImage(_image, 0, 0, _image.Width, _image.Height);

                if (_showTranslatedOverlay && _translationBlocks.Count > 0)
                {
                    DrawTranslationBlocksOnGraphics(g, 0f, 0f, 1.0f);
                }
            }
            return outBmp;
        }

        private void RaiseSelectionChanged()
        {
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        public void ResetZoom()
        {
            _fitToWindow = true;
            _zoom = 1.0f;
            _pan = new PointF(0, 0);
            _isInteracting = false;
            Invalidate();
            if (ZoomChanged != null) ZoomChanged(this, EventArgs.Empty);
        }

        public void SetActualSize100()
        {
            if (!_zoomEnabled || _image == null) return;
            _fitToWindow = false;
            _zoom = (_baseWidth > 0) ? (_baseWidth / (float)_image.Width) : 1.0f;
            _pan = new PointF(0, 0);
            Invalidate();
            if (ZoomChanged != null) ZoomChanged(this, EventArgs.Empty);
        }

        public void Rotate90()
        {
            if (_image == null) return;
            _image.RotateFlip(RotateFlipType.Rotate90FlipNone);
            _baseWidth = _image.Width;
            ClearOcrAndTranslationData();
            ResetZoom();
        }

        private float GetFitScale()
        {
            if (_image == null || _image.Width <= 0 || _image.Height <= 0 || this.Width <= 0 || this.Height <= 0)
                return 1.0f;
            int pad = Math.Max(14, Math.Min(36, Math.Min(this.Width, this.Height) / 14));
            float sx = (float)Math.Max(1, this.Width - pad) / _image.Width;
            float sy = (float)Math.Max(1, this.Height - pad) / _image.Height;
            float s = Math.Min(sx, sy);
            return s > 1.0f ? 1.0f : s;
        }

        private float GetEffectiveScale()
        {
            return _fitToWindow ? GetFitScale() : _zoom;
        }

        public bool TryGetImagePoint(Point point, out PointF imagePoint)
        {
            imagePoint = PointF.Empty;
            if (_image == null || !GetImageDrawRect().Contains(point)) return false;
            imagePoint = ScreenToImage(point);
            return true;
        }

        private RectangleF GetImageDrawRect()
        {
            if (_image == null) return RectangleF.Empty;
            float scale = GetEffectiveScale();
            float drawW = _image.Width * scale;
            float drawH = _image.Height * scale;
            float drawX = (this.Width - drawW) / 2.0f + _pan.X;
            float drawY = (this.Height - drawH) / 2.0f + _pan.Y;
            return new RectangleF(drawX, drawY, drawW, drawH);
        }

        private PointF ScreenToImage(Point pt)
        {
            RectangleF dr = GetImageDrawRect();
            float scale = GetEffectiveScale();
            if (scale <= 0.0001f) return PointF.Empty;
            return new PointF((pt.X - dr.X) / scale, (pt.Y - dr.Y) / scale);
        }

        private int HitTestWord(Point screenPt, float padScreenPx)
        {
            if (_image == null || _ocrWords.Count == 0) return -1;
            float scale = GetEffectiveScale();
            if (scale <= 0.0001f) return -1;
            PointF imgPt = ScreenToImage(screenPt);
            float padImg = padScreenPx / scale;

            for (int i = 0; i < _ocrWords.Count; i++)
            {
                RectangleF r = _ocrWords[i].Bounds;
                if (imgPt.X >= r.X - padImg && imgPt.X <= r.Right + padImg &&
                    imgPt.Y >= r.Y - padImg && imgPt.Y <= r.Bottom + padImg)
                {
                    return i;
                }
            }
            return -1;
        }

        private int FindNearestWord(Point screenPt)
        {
            if (_image == null || _ocrWords.Count == 0) return -1;
            PointF imgPt = ScreenToImage(screenPt);
            int bestIdx = -1;
            float bestDist = float.MaxValue;

            for (int i = 0; i < _ocrWords.Count; i++)
            {
                RectangleF r = _ocrWords[i].Bounds;
                float clampedX = Math.Max(r.X, Math.Min(imgPt.X, r.Right));
                float clampedY = Math.Max(r.Y, Math.Min(imgPt.Y, r.Bottom));
                float dx = imgPt.X - clampedX;
                float dy = imgPt.Y - clampedY;
                float dist = dx * dx + (dy * dy * 4.0f);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private void SelectRange(int idxA, int idxB)
        {
            _selectedIndices.Clear();
            if (idxA < 0 || idxB < 0) return;
            int lo = Math.Min(idxA, idxB);
            int hi = Math.Max(idxA, idxB);
            for (int i = lo; i <= hi; i++)
            {
                _selectedIndices.Add(i);
            }
        }

        private void SelectLineOfWord(int wordIdx)
        {
            if (wordIdx < 0 || wordIdx >= _ocrWords.Count) return;
            int targetLine = _ocrWords[wordIdx].LineIndex;
            _selectedIndices.Clear();
            for (int i = 0; i < _ocrWords.Count; i++)
            {
                if (_ocrWords[i].LineIndex == targetLine) _selectedIndices.Add(i);
            }
        }

        private Rectangle GetNormalizedMarquee()
        {
            int mx = Math.Min(_marqueeStart.X, _marqueeEnd.X);
            int my = Math.Min(_marqueeStart.Y, _marqueeEnd.Y);
            int mw = Math.Abs(_marqueeEnd.X - _marqueeStart.X);
            int mh = Math.Abs(_marqueeEnd.Y - _marqueeStart.Y);
            return new Rectangle(mx, my, mw, mh);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_image == null || e.Delta == 0) return;
            if ((Control.ModifierKeys & Keys.Control) != 0 && PageScrollRequested != null)
            {
                PageScrollRequested(e.Delta < 0 ? 1 : -1);
                return;
            }
            if (!_zoomEnabled) return;
            NotifyFastInteraction();

            if (_fitToWindow)
            {
                _zoom = GetFitScale();
                _fitToWindow = false;
            }
            float oldScale = _zoom;
            float factor = e.Delta > 0 ? 1.16f : (1.0f / 1.16f);
            float maxScale = Math.Max(8.0f, (_baseWidth / Math.Max(1.0f, (float)_image.Width)) * 8.0f);
            float newScale = Math.Max(0.12f, Math.Min(maxScale, oldScale * factor));

            float cx = this.Width / 2.0f + _pan.X;
            float cy = this.Height / 2.0f + _pan.Y;
            float dx = e.X - cx;
            float dy = e.Y - cy;
            float ratio = newScale / oldScale;
            _pan = new PointF(_pan.X - dx * (ratio - 1.0f), _pan.Y - dy * (ratio - 1.0f));
            _zoom = newScale;

            Invalidate();
            if (ZoomChanged != null) ZoomChanged(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_image == null) return;

            if (e.Button == MouseButtons.Middle)
            {
                if (_zoomEnabled) StartPanning(e.Location);
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                int hit = HitTestWord(e.Location, 5.0f);

                if (e.Clicks == 2)
                {
                    if (hit >= 0)
                    {
                        SelectLineOfWord(hit);
                        Invalidate();
                        RaiseSelectionChanged();
                    }
                    else if (_zoomEnabled)
                    {
                        ResetZoom();
                    }
                    return;
                }

                if (hit >= 0)
                {
                    _selectingWords = true;
                    _anchorWordIndex = hit;
                    _selectedIndices.Clear();
                    _selectedIndices.Add(hit);
                    this.Cursor = Cursors.IBeam;
                    Invalidate();
                    RaiseSelectionChanged();
                    return;
                }

                if (_textSelectMode && _ocrWords.Count > 0)
                {
                    _marqueeSelecting = true;
                    _marqueeStart = e.Location;
                    _marqueeEnd = e.Location;
                    _selectedIndices.Clear();
                    this.Cursor = Cursors.Cross;
                    Invalidate();
                    RaiseSelectionChanged();
                    return;
                }

                if (_selectedIndices.Count > 0)
                {
                    ClearSelection();
                }
                if (_zoomEnabled) StartPanning(e.Location);
            }
        }

        private void StartPanning(Point loc)
        {
            if (!_zoomEnabled) return;
            if (_fitToWindow)
            {
                _zoom = GetFitScale();
                _fitToWindow = false;
            }
            _panning = true;
            _panDragStart = loc;
            _panOrigin = _pan;
            this.Cursor = Cursors.Hand;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (_selectingWords && _anchorWordIndex >= 0)
            {
                int target = HitTestWord(e.Location, 8.0f);
                if (target < 0) target = FindNearestWord(e.Location);
                if (target >= 0)
                {
                    SelectRange(_anchorWordIndex, target);
                    Invalidate();
                    RaiseSelectionChanged();
                }
                return;
            }

            if (_marqueeSelecting)
            {
                _marqueeEnd = e.Location;
                Rectangle mq = GetNormalizedMarquee();
                RectangleF dr = GetImageDrawRect();
                float sc = GetEffectiveScale();
                _selectedIndices.Clear();
                if (sc > 0.0001f && mq.Width > 3 && mq.Height > 3)
                {
                    RectangleF mqImg = new RectangleF((mq.X - dr.X) / sc, (mq.Y - dr.Y) / sc, mq.Width / sc, mq.Height / sc);
                    for (int i = 0; i < _ocrWords.Count; i++)
                    {
                        if (_ocrWords[i].Bounds.IntersectsWith(mqImg))
                        {
                            _selectedIndices.Add(i);
                        }
                    }
                }
                Invalidate();
                RaiseSelectionChanged();
                return;
            }

            if (_panning)
            {
                NotifyFastInteraction();
                _pan = new PointF(_panOrigin.X + (e.X - _panDragStart.X), _panOrigin.Y + (e.Y - _panDragStart.Y));
                Invalidate();
                return;
            }

            if (_textSelectMode)
            {
                this.Cursor = Cursors.IBeam;
            }
            else if (_ocrWords.Count > 0 && HitTestWord(e.Location, 5.0f) >= 0)
            {
                this.Cursor = Cursors.IBeam;
            }
            else
            {
                this.Cursor = Cursors.Default;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool wasSelecting = _selectingWords || _marqueeSelecting;
            _panning = false;
            _selectingWords = false;
            _marqueeSelecting = false;
            this.Cursor = _textSelectMode ? Cursors.IBeam : Cursors.Default;
            if (wasSelecting)
            {
                Invalidate();
                RaiseSelectionChanged();
            }
        }

        private void DrawTranslationBlocksOnGraphics(Graphics g, float offsetX, float offsetY, float sc)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            for (int i = 0; i < _translationBlocks.Count; i++)
            {
                TranslationBlock tb = _translationBlocks[i];
                if (string.IsNullOrEmpty(tb.TranslatedText)) continue;

                float padX = Math.Max(4.0f, 3.5f * sc);
                float padY = Math.Max(2.5f, 2.5f * sc);
                RectangleF box = new RectangleF(
                    offsetX + tb.Bounds.X * sc - padX,
                    offsetY + tb.Bounds.Y * sc - padY,
                    Math.Max(18.0f, tb.Bounds.Width * sc + padX * 2.0f),
                    Math.Max(15.0f, tb.Bounds.Height * sc + padY * 2.0f));

                StringFormat sfSingle = new StringFormat();
                sfSingle.Alignment = tb.IsRtl ? StringAlignment.Far : StringAlignment.Near;
                sfSingle.LineAlignment = StringAlignment.Center;
                sfSingle.Trimming = StringTrimming.EllipsisCharacter;
                sfSingle.FormatFlags = StringFormatFlags.NoWrap;
                if (tb.IsRtl) sfSingle.FormatFlags |= StringFormatFlags.DirectionRightToLeft;

                // 1. Chercher la taille de police optimale sur 1 ligne (jusqu'a 62% de la taille initiale)
                float maxFontPx = Math.Max(8.5f, Math.Min(38.0f, box.Height * 0.64f));
                float minSinglePx = Math.Max(8.0f, maxFontPx * 0.62f);
                float fontPx = maxFontPx;
                bool fitsSingleLine = false;

                while (fontPx >= minSinglePx)
                {
                    using (Font testFont = new Font("Segoe UI", fontPx, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        SizeF measured = g.MeasureString(tb.TranslatedText, testFont, new SizeF(box.Width * 3.0f, box.Height * 1.5f), sfSingle);
                        if (measured.Width <= box.Width - 2.0f)
                        {
                            fitsSingleLine = true;
                            break;
                        }
                    }
                    fontPx -= 0.8f;
                }

                RectangleF drawBox = box;
                StringFormat activeSf = sfSingle;

                // 2. Si la traduction est beaucoup plus longue que l'original (ex: Arabe -> Francais),
                // passer en retour a la ligne propre sur 2 lignes en agrandissant legerement la hauteur de la bulle
                if (!fitsSingleLine && tb.TranslatedText.Length > 10)
                {
                    fontPx = Math.Max(8.5f, maxFontPx * 0.56f);
                    float neededH = Math.Max(box.Height, fontPx * 2.55f);
                    float deltaH = neededH - box.Height;
                    drawBox = new RectangleF(box.X, box.Y - deltaH * 0.5f, box.Width, neededH);

                    StringFormat sfWrap = new StringFormat();
                    sfWrap.Alignment = tb.IsRtl ? StringAlignment.Far : StringAlignment.Near;
                    sfWrap.LineAlignment = StringAlignment.Center;
                    sfWrap.Trimming = StringTrimming.EllipsisWord;
                    if (tb.IsRtl) sfWrap.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
                    sfSingle.Dispose();
                    activeSf = sfWrap;
                }

                Rectangle intBox = Rectangle.Round(drawBox);
                int radius = Math.Max(4, Math.Min(8, intBox.Height / 4));

                using (GraphicsPath bgPath = AppBrand.RoundedRect(intBox, radius))
                using (SolidBrush patchBrush = new SolidBrush(Color.FromArgb(246, tb.BgColor.R, tb.BgColor.G, tb.BgColor.B)))
                using (Pen subtleBorder = new Pen(Color.FromArgb(65, tb.TextColor.R, tb.TextColor.G, tb.TextColor.B), 1.0f))
                using (Font finalFont = new Font("Segoe UI", Math.Max(7.5f, fontPx), FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush txtBrush = new SolidBrush(tb.TextColor))
                {
                    g.FillPath(patchBrush, bgPath);
                    g.DrawPath(subtleBorder, bgPath);
                    g.DrawString(tb.TranslatedText, finalFont, txtBrush, drawBox, activeSf);
                }
                activeSf.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;

            if (_bgMode == 0)
            {
                g.Clear(AppBrand.BgWindow);
            }
            else if (_bgMode == 2)
            {
                g.Clear(Color.FromArgb(17, 17, 20));
            }
            else if (_bgMode == 3)
            {
                g.Clear(Color.FromArgb(245, 246, 249));
            }
            else
            {
                Color c1 = AppBrand.IsLight ? Color.FromArgb(234, 236, 240) : Color.FromArgb(26, 26, 32);
                Color c2 = AppBrand.IsLight ? Color.FromArgb(220, 223, 230) : Color.FromArgb(36, 36, 44);
                g.Clear(c1);
                int tile = 16;
                using (SolidBrush b2 = new SolidBrush(c2))
                {
                    for (int ty = 0; ty < this.Height; ty += tile)
                    {
                        for (int tx = ((ty / tile) % 2 == 0 ? 0 : tile); tx < this.Width; tx += tile * 2)
                        {
                            g.FillRectangle(b2, tx, ty, tile, tile);
                        }
                    }
                }
            }

            if (_image == null) return;

            if (_isInteracting)
            {
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.SmoothingMode = SmoothingMode.HighSpeed;
            }
            else
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            }

            RectangleF dr = GetImageDrawRect();
            float sc = GetEffectiveScale();

            int shadowAlpha = AppBrand.IsLight ? 28 : 75;
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(shadowAlpha, 0, 0, 0)))
            {
                g.FillRectangle(shadow, dr.X + 3, dr.Y + 4, dr.Width, dr.Height);
            }

            g.DrawImage(_image, dr.X, dr.Y, dr.Width, dr.Height);

            if (_showTranslatedOverlay && _translationBlocks.Count > 0)
            {
                DrawTranslationBlocksOnGraphics(g, dr.X, dr.Y, sc);
            }

            if (_ocrWords.Count > 0)
            {
                using (SolidBrush selFill = new SolidBrush(Color.FromArgb(100, 229, 9, 20)))
                using (Pen selPen = new Pen(Color.FromArgb(215, 229, 9, 20), 1.2f))
                using (SolidBrush hintFill = new SolidBrush(Color.FromArgb(AppBrand.IsLight ? 22 : 28, 229, 9, 20)))
                using (Pen hintPen = new Pen(Color.FromArgb(95, 229, 9, 20), 1.0f))
                {
                    for (int i = 0; i < _ocrWords.Count; i++)
                    {
                        bool isSel = _selectedIndices.Contains(i);
                        if (!isSel && !_textSelectMode) continue;

                        RectangleF wb = _ocrWords[i].Bounds;
                        RectangleF sr = new RectangleF(
                            dr.X + wb.X * sc - 1.5f,
                            dr.Y + wb.Y * sc - 1.0f,
                            wb.Width * sc + 3.0f,
                            wb.Height * sc + 2.0f);

                        if (isSel)
                        {
                            g.FillRectangle(selFill, sr);
                            g.DrawRectangle(selPen, sr.X, sr.Y, sr.Width, sr.Height);
                        }
                        else if (_textSelectMode)
                        {
                            g.FillRectangle(hintFill, sr);
                            g.DrawRectangle(hintPen, sr.X, sr.Y, sr.Width, sr.Height);
                        }
                    }
                }
            }

            if (_marqueeSelecting)
            {
                Rectangle mq = GetNormalizedMarquee();
                if (mq.Width > 2 && mq.Height > 2)
                {
                    using (SolidBrush mqFill = new SolidBrush(Color.FromArgb(40, 229, 9, 20)))
                    using (Pen mqPen = new Pen(AppBrand.Crimson, 1.5f))
                    {
                        mqPen.DashStyle = DashStyle.Dash;
                        g.FillRectangle(mqFill, mq);
                        g.DrawRectangle(mqPen, mq);
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------
    // Visionneuse Fluide v5.0 (Epuree, Sans Repetition, Arabe RTL & Traduction sur Image/PDF)
    // ---------------------------------------------------------
    public class PreviewForm : Form
    {
        private Panel _outerFrame;
        private Panel _innerShell;
        private Panel _header;
        private PictureBox _logoBox;
        private Panel _accentLine;
        private ZoomCanvas _canvas;
        private Label _statusLabel;
        private Label _titleLabel;
        private Panel _infoBar;
        private Label _infoLeft;
        private Label _infoRight;
        private Panel _pageControls;
        private Label _pageLabel;
        private Button _btnPrev;
        private Button _btnNext;
        private Button _btnPgPrev;
        private Button _btnPgNext;
        private Button _btnTranslate;
        private Button _btnTrLang;
        private Button _btnText;
        private Button _btnCopy;
        private Button _btnOpen;
        private Button _btnMore;
        private Button _btnClose;
        private Font _btnFontNormal;
        private Font _btnFontCompact;
        private Font _btnFontUltra;
        private ContextMenuStrip _ctxMenu;
        private ContextMenuStrip _moreMenu;
        private ContextMenuStrip _trLangMenu;
        private ToolStripMenuItem _miCopySel;
        private ToolStripMenuItem _miGoogleSearch;
        private ToolStripMenuItem _miSelectAll;
        private ToolStripMenuItem _miCopyAll;
        private ToolStripMenuItem _miCopyTrAll;
        private ToolStripMenuItem _miToggleTr;
        private ToolStripMenuItem _miSaveTrImg;
        private ToolStripMenuItem _miTextMode;
        private ToolStripSeparator _miSepOcr1;
        private ToolStripSeparator _miSepOcr2;
        private ToolStripSeparator _miSepOcr3;
        private ToolStripMenuItem _miRot;
        private ToolStripMenuItem _miReset;
        private ToolStripMenuItem _mSaveTr;
        private ToolStripSeparator _mSepSaveTr;
        private ToolStripMenuItem _mRot;
        private ToolStripSeparator _mSepZoom;
        private ToolStripMenuItem _mZoom100;
        private ToolStripMenuItem _mFit;

        private System.Windows.Forms.Timer _fadeTimer;
        private System.Windows.Forms.Timer _crispZoomTimer;
        private bool _isCrispUpgraded = false;
        private bool _isUpgradingCrisp = false;

        private string _currentFile;
        private int _currentPage = 1;
        private int _totalPages = 1;
        private QuickViewDocuments.FolderStats _folderStats;
        private bool _currentIsFolder;
        private bool _showingFileFacts;
        private PreviewContentKind _currentContentKind = PreviewContentKind.None;
        private int _folderStatsReqId = 0;

        private bool CanZoomCurrent { get { return PreviewCapabilities.SupportsZoom(_currentContentKind); } }
        private bool CanTranslateCurrent { get { return PreviewCapabilities.SupportsTranslation(_currentContentKind); } }
        private bool CanLiveTextCurrent { get { return PreviewCapabilities.SupportsLiveText(_currentContentKind); } }
        private bool CanRotateCurrent { get { return PreviewCapabilities.SupportsRotation(_currentContentKind); } }

        // Cache RAM LRU (4 bitmaps) pour le prechargement silencieux des fichiers suivant/precedent (<- / -> instantane)
        private readonly object _prefetchLock = new object();
        private readonly Dictionary<string, Bitmap> _prefetchMap = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> _prefetchOrder = new Queue<string>();
        private long _prefetchBytes;
        private const long PrefetchBudget = 12L * 1024 * 1024;
        private readonly SemaphoreSlim _renderSlots = new SemaphoreSlim(2, 2);

        private static long BitmapBytes(Bitmap bitmap)
        {
            return bitmap == null ? 0 : (long)bitmap.Width * bitmap.Height * 4;
        }
        private List<string> _folderItems;
        private int _rotationDeg = 0;
        private bool _isFullScreen = false;
        private Rectangle _restoreBounds;
        private bool _userResizedWindow = false;
        private Size _sizeBeforeResize;
        private int _chromeDensity = -1; // 0 = normal, 1 = compact, 2 = ultra-compact
        private string _infoRightFull = "Espace : Fermer  |  Ctrl+Molette : Pages  |  Y : Traduire  |  T : Texte  |  Ctrl+C : Copier";
        private string _infoRightMedium = "Espace : Fermer  |  Y : Traduire  |  T : Texte";
        private string _infoRightCompact = "Espace : Fermer";

        private bool _ocrScanning = false;
        private bool _translating = false;
        private string _loadedTranslationLang = "";
        private string _ocrFallbackText = "";
        private string _ocrStatusHint = "";
        private int _ocrRequestId = 0;
        private int _trRequestId = 0;
        private Process _activeOcrProcess;
        private readonly object _ocrProcLock = new object();

        private List<string> _siblings = new List<string>();
        private int _siblingIndex = -1;
        private int _requestId = 0;
        private Process _activeProcess;
        private readonly object _procLock = new object();
        private bool _allowClose = false;

        private const int WM_NCHITTEST = 0x84;
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        public PreviewForm()
        {
            this.DoubleBuffered = true;
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.BackColor = AppBrand.BgWindow;
            Rectangle initialWa = AdaptiveWindowLayout.GetWorkingAreaOrFallback(Screen.PrimaryScreen);
            this.MinimumSize = AdaptiveWindowLayout.ComputePreviewMinimumSize(initialWa);
            this.Bounds = AdaptiveWindowLayout.ComputePreviewBounds(
                initialWa,
                Program.Config.RememberWindowSize,
                Program.Config.WindowSizeCustom,
                Program.Config.WindowWidth,
                Program.Config.WindowHeight);
            this.TopMost = Program.Config.TopMost;
            this.ShowInTaskbar = false;
            this.KeyPreview = true;
            this.Icon = AppBrand.GetAppIcon();

            _btnFontNormal = new Font("Segoe UI", 8.4f, FontStyle.Bold);
            _btnFontCompact = new Font("Segoe UI", 8.0f, FontStyle.Bold);
            _btnFontUltra = new Font("Segoe UI", 7.6f, FontStyle.Bold);

            _fadeTimer = new System.Windows.Forms.Timer();
            _fadeTimer.Interval = 14;
            _fadeTimer.Tick += (s, e) =>
            {
                if (this.Opacity < 0.99)
                {
                    this.Opacity = Math.Min(1.0, this.Opacity + 0.18);
                }
                else
                {
                    this.Opacity = 1.0;
                    _fadeTimer.Stop();
                }
            };

            _crispZoomTimer = new System.Windows.Forms.Timer();
            _crispZoomTimer.Interval = 320;
            _crispZoomTimer.Tick += (s, e) =>
            {
                _crispZoomTimer.Stop();
                TriggerCrispVectorUpgradeIfNeeded();
            };

            _outerFrame = new Panel { Dock = DockStyle.Fill, BackColor = AppBrand.BorderHairline, Padding = new Padding(1) };
            _innerShell = new Panel { Dock = DockStyle.Fill, BackColor = AppBrand.BgWindow };

            // --- BARRE SUPERIEURE EPUREE ---
            _header = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = AppBrand.BgHeader };

            _logoBox = new PictureBox
            {
                Image = AppBrand.GetLogoImage(),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(24, 24),
                Location = new Point(12, 9),
                BackColor = Color.Transparent
            };

            _titleLabel = new Label
            {
                Text = "Phoenix Vision",
                ForeColor = AppBrand.TextPrimary,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                Padding = new Padding(42, 0, 6, 0),
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _titleLabel.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left && !_isFullScreen)
                {
                    if (e.Clicks == 2) ToggleFullScreen();
                    else
                    {
                        ReleaseCapture();
                        SendMessage(this.Handle, WM_NCLBUTTONDOWN, 0x2, 0);
                    }
                }
            };

            _pageControls = new Panel { Dock = DockStyle.Right, Width = 100, BackColor = AppBrand.BgHeader, Visible = false };
            _btnPgPrev = MakeHeaderButton("<", 24, AppBrand.TextPrimary, (s, e) => NavigatePage(-1));
            _btnPgNext = MakeHeaderButton(">", 24, AppBrand.TextPrimary, (s, e) => NavigatePage(1));
            _pageLabel = new Label
            {
                Text = "1/1",
                Dock = DockStyle.Fill,
                ForeColor = AppBrand.Crimson,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            _btnPgPrev.Dock = DockStyle.Left;
            _btnPgNext.Dock = DockStyle.Right;
            _pageControls.Controls.Add(_pageLabel);
            _pageControls.Controls.Add(_btnPgPrev);
            _pageControls.Controls.Add(_btnPgNext);

            _btnClose = MakeHeaderButton("✕", 38, AppBrand.Crimson, (s, e) => HidePreview());
            _btnMore = MakeHeaderButton("•••", 36, AppBrand.TextSecondary, (s, e) => ShowMoreMenu());
            _btnOpen = MakeHeaderButton("Ouvrir", 54, AppBrand.TextPrimary, (s, e) => OpenCurrentWithDefaultApp());
            _btnCopy = MakeHeaderButton("Copier", 72, AppBrand.TextSecondary, (s, e) => CopySmart());
            _btnText = MakeHeaderButton("Texte", 58, AppBrand.TextSecondary, (s, e) => ToggleTextMode());
            _btnTrLang = MakeHeaderButton("▾" + (Program.Config.TranslateTarget ?? "fr").ToUpper(), 40, AppBrand.TextSecondary, (s, e) => ShowTranslateLangMenu());
            _btnTranslate = MakeHeaderButton("Traduire", 68, AppBrand.TextSecondary, (s, e) => ToggleOrStartTranslation());
            _btnNext = MakeHeaderButton("›", 28, AppBrand.TextPrimary, (s, e) => NavigateSibling(1));
            _btnPrev = MakeHeaderButton("‹", 28, AppBrand.TextPrimary, (s, e) => NavigateSibling(-1));

            _header.Controls.Add(_titleLabel);
            _header.Controls.Add(_logoBox);
            _logoBox.BringToFront();
            _header.Controls.Add(_pageControls);
            _header.Controls.Add(_btnPrev);
            _header.Controls.Add(_btnNext);
            _header.Controls.Add(_btnTranslate);
            _header.Controls.Add(_btnTrLang);
            _header.Controls.Add(_btnText);
            _header.Controls.Add(_btnCopy);
            _header.Controls.Add(_btnOpen);
            _header.Controls.Add(_btnMore);
            _header.Controls.Add(_btnClose);

            _accentLine = new Panel { Dock = DockStyle.Top, Height = 2, BackColor = AppBrand.Crimson };

            // --- BARRE D'INFORMATIONS BASSE ---
            _infoBar = new Panel { Dock = DockStyle.Bottom, Height = 28, BackColor = AppBrand.BgHeader, Padding = new Padding(12, 0, 20, 0) };
            _infoLeft = new Label
            {
                Text = "",
                ForeColor = AppBrand.TextSecondary,
                Font = new Font("Segoe UI", 8.3f, FontStyle.Regular),
                Dock = DockStyle.Fill,
                AutoSize = false,
                AutoEllipsis = true,
                Padding = new Padding(0, 0, 8, 0),
                TextAlign = ContentAlignment.MiddleLeft
            };
            _infoRight = new Label
            {
                Text = _infoRightFull,
                ForeColor = AppBrand.TextMuted,
                Font = new Font("Segoe UI", 8f, FontStyle.Regular),
                Dock = DockStyle.Right,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleRight
            };
            _infoBar.Controls.Add(_infoLeft);
            _infoBar.Controls.Add(_infoRight);

            MouseEventHandler gripMove = (s, e) =>
            {
                if (_isFullScreen)
                {
                    _infoBar.Cursor = Cursors.Default;
                    return;
                }
                Control ctrl = s as Control;
                Point pt = (ctrl != null && ctrl != _infoBar) ? _infoBar.PointToClient(ctrl.PointToScreen(e.Location)) : e.Location;
                bool inGrip = pt.X >= _infoBar.Width - 20 && pt.Y >= 2;
                _infoBar.Cursor = inGrip ? Cursors.SizeNWSE : Cursors.Default;
            };
            MouseEventHandler gripDown = (s, e) =>
            {
                if (e.Button != MouseButtons.Left || _isFullScreen) return;
                Control ctrl = s as Control;
                Point pt = (ctrl != null && ctrl != _infoBar) ? _infoBar.PointToClient(ctrl.PointToScreen(e.Location)) : e.Location;
                if (pt.X >= _infoBar.Width - 20 && pt.Y >= 2)
                {
                    ReleaseCapture();
                    SendMessage(this.Handle, WM_NCLBUTTONDOWN, HTBOTTOMRIGHT, 0);
                }
            };
            _infoBar.MouseMove += gripMove;
            _infoBar.MouseDown += gripDown;
            _infoRight.MouseMove += gripMove;
            _infoRight.MouseDown += gripDown;

            _infoBar.Paint += (s, e) =>
            {
                using (Pen topLine = new Pen(AppBrand.BorderHairline, 1))
                    e.Graphics.DrawLine(topLine, 0, 0, _infoBar.Width, 0);

                if (_isFullScreen) return;
                using (Pen penGrip = new Pen(AppBrand.TextMuted, 1.3f))
                {
                    int w = _infoBar.Width;
                    int h = _infoBar.Height;
                    e.Graphics.DrawLine(penGrip, w - 12, h - 3, w - 3, h - 12);
                    e.Graphics.DrawLine(penGrip, w - 8, h - 3, w - 3, h - 8);
                }
            };

            _statusLabel = new Label
            {
                Text = "Chargement...",
                ForeColor = AppBrand.TextSecondary,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Regular),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = AppBrand.BgWindow
            };

            _canvas = new ZoomCanvas { Dock = DockStyle.Fill, Visible = false };
            _canvas.BgMode = Program.Config.CanvasBgMode;
            _canvas.ZoomChanged += (s, e) =>
            {
                UpdateInfoBar();
                ScheduleCrispVectorUpgrade();
            };
            _canvas.SelectionChanged += (s, e) => OnCanvasSelectionChanged();
            _canvas.PageScrollRequested += (delta) => NavigatePage(delta);
            _canvas.MouseDoubleClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) OpenFolderItem(e.Location);
            };

            BuildMenus();
            _canvas.ContextMenuStrip = _ctxMenu;

            _innerShell.Controls.Add(_canvas);
            _innerShell.Controls.Add(_statusLabel);
            _innerShell.Controls.Add(_infoBar);
            _innerShell.Controls.Add(_accentLine);
            _innerShell.Controls.Add(_header);
            _outerFrame.Controls.Add(_innerShell);
            this.Controls.Add(_outerFrame);

            this.HandleCreated += (s, e) => AppBrand.ApplyModernWindowChrome(this.Handle);

            this.Deactivate += (s, e) =>
            {
                if (Program.Config.CloseOnDeactivate && this.Visible)
                {
                    HidePreview();
                }
            };

            this.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Space) HidePreview();
                else if (e.KeyCode == Keys.Back) NavigateParentFolder();
                else if (e.KeyCode == Keys.Enter) OpenCurrentWithDefaultApp();
                else if (e.KeyCode == Keys.F || e.KeyCode == Keys.F11) ToggleFullScreen();
                else if (e.KeyCode == Keys.R) RotateCurrent();
                else if (e.KeyCode == Keys.B) CycleBackground();
                else if (e.KeyCode == Keys.T) ToggleTextMode();
                else if (e.KeyCode == Keys.Y) ToggleOrStartTranslation();
                else if (e.KeyCode == Keys.D0 || e.KeyCode == Keys.NumPad0) { if (CanZoomCurrent) _canvas.ResetZoom(); }
                else if (e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1) { if (CanZoomCurrent) _canvas.SetActualSize100(); }
                else if (e.Control && e.KeyCode == Keys.C) CopySmart();
                else if (e.Control && e.KeyCode == Keys.A) SelectAllDetectedText();
                else if (Program.Config.EnableKeyboardNav && e.KeyCode == Keys.Right) NavigateSibling(1);
                else if (Program.Config.EnableKeyboardNav && e.KeyCode == Keys.Left) NavigateSibling(-1);
                else if (Program.Config.EnableMultiPageNav && e.KeyCode == Keys.PageDown) NavigatePage(1);
                else if (Program.Config.EnableMultiPageNav && e.KeyCode == Keys.PageUp) NavigatePage(-1);
            };

            UpdateResponsiveChrome();
            ApplyResponsiveInfoRight();
        }

        public void ApplyTheme()
        {
            this.BackColor = AppBrand.BgWindow;
            _outerFrame.BackColor = AppBrand.BorderHairline;
            _innerShell.BackColor = AppBrand.BgWindow;
            _header.BackColor = AppBrand.BgHeader;
            _pageControls.BackColor = AppBrand.BgHeader;
            _titleLabel.ForeColor = AppBrand.TextPrimary;
            _infoBar.BackColor = AppBrand.BgHeader;
            _infoLeft.ForeColor = AppBrand.TextSecondary;
            _infoRight.ForeColor = AppBrand.TextMuted;
            _statusLabel.BackColor = AppBrand.BgWindow;
            _statusLabel.ForeColor = AppBrand.TextSecondary;

            Button[] stdBtns = new Button[] { _btnPrev, _btnNext, _btnPgPrev, _btnPgNext, _btnMore, _btnTrLang };
            for (int i = 0; i < stdBtns.Length; i++)
            {
                stdBtns[i].BackColor = AppBrand.BgHeader;
                stdBtns[i].ForeColor = AppBrand.TextPrimary;
                stdBtns[i].FlatAppearance.MouseOverBackColor = AppBrand.BgHover;
            }
            _btnOpen.BackColor = AppBrand.BgHeader;
            _btnOpen.ForeColor = AppBrand.TextPrimary;
            _btnOpen.FlatAppearance.MouseOverBackColor = AppBrand.BgHover;

            _btnClose.BackColor = AppBrand.BgHeader;
            _btnClose.ForeColor = AppBrand.Crimson;
            _btnClose.FlatAppearance.MouseOverBackColor = AppBrand.CrimsonTint;

            UpdateActionButtons();
            if (this.IsHandleCreated) AppBrand.ApplyModernWindowChrome(this.Handle);
            _canvas.Invalidate();
            _infoBar.Invalidate();
        }

        private void BuildMenus()
        {
            PhoenixMenuColors colors = new PhoenixMenuColors();

            _trLangMenu = new ContextMenuStrip();
            _trLangMenu.Renderer = new ToolStripProfessionalRenderer(colors);
            _trLangMenu.ForeColor = AppBrand.TextPrimary;
            _trLangMenu.Font = new Font("Segoe UI", 9f);

            AddTargetLangMenuItem("Francais (FR)", "fr");
            AddTargetLangMenuItem("Arabe (AR)", "ar");
            AddTargetLangMenuItem("Anglais (EN)", "en");
            AddTargetLangMenuItem("Espagnol (ES)", "es");
            AddTargetLangMenuItem("Allemand (DE)", "de");
            AddTargetLangMenuItem("Turc (TR)", "tr");

            _ctxMenu = new ContextMenuStrip();
            _ctxMenu.Renderer = new ToolStripProfessionalRenderer(colors);
            _ctxMenu.ForeColor = AppBrand.TextPrimary;
            _ctxMenu.Font = new Font("Segoe UI", 9f);

            _miCopySel = new ToolStripMenuItem("Copier le texte selectionne  (Ctrl+C)");
            _miCopySel.Click += (s, e) => CopySelectedTextOnly();

            _miGoogleSearch = new ToolStripMenuItem("Rechercher sur Google");
            _miGoogleSearch.Click += (s, e) => SearchSelectedTextOnGoogle();

            _miSelectAll = new ToolStripMenuItem("Tout selectionner le texte  (Ctrl+A)");
            _miSelectAll.Click += (s, e) => SelectAllDetectedText();

            _miCopyAll = new ToolStripMenuItem("Copier tout le texte original");
            _miCopyAll.Click += (s, e) => CopyAllDetectedText();

            _miToggleTr = new ToolStripMenuItem("Traduire sur l'image / PDF  (Y)");
            _miToggleTr.Click += (s, e) => ToggleOrStartTranslation();

            _miCopyTrAll = new ToolStripMenuItem("Copier tout le texte traduit");
            _miCopyTrAll.Click += (s, e) => CopyAllTranslatedText();

            _miSaveTrImg = new ToolStripMenuItem("Enregistrer l'image traduite...");
            _miSaveTrImg.Click += (s, e) => SaveTranslatedCompositeImage();

            _miTextMode = new ToolStripMenuItem("Mode selection texte Live Text  (T)");
            _miTextMode.Click += (s, e) => ToggleTextMode();

            ToolStripMenuItem miFileInfo = new ToolStripMenuItem("Informations du fichier");
            miFileInfo.Click += (s, e) => ShowFileInformation();
            ToolStripMenuItem miCopyImg = new ToolStripMenuItem("Copier l'image");
            miCopyImg.Click += (s, e) => CopyImageToClipboard();

            _miRot = new ToolStripMenuItem("Pivoter 90°  (R)");
            _miRot.Click += (s, e) => RotateCurrent();

            ToolStripMenuItem miBg = new ToolStripMenuItem("Changer le fond  (B)");
            miBg.Click += (s, e) => CycleBackground();

            _miReset = new ToolStripMenuItem("Ajuster a la fenetre  (0)");
            _miReset.Click += (s, e) => { if (CanZoomCurrent) _canvas.ResetZoom(); };

            _miSepOcr1 = new ToolStripSeparator();
            _miSepOcr2 = new ToolStripSeparator();
            _miSepOcr3 = new ToolStripSeparator();

            _ctxMenu.Items.Add(_miCopySel);
            _ctxMenu.Items.Add(_miGoogleSearch);
            _ctxMenu.Items.Add(_miSepOcr1);
            _ctxMenu.Items.Add(_miToggleTr);
            _ctxMenu.Items.Add(_miCopyTrAll);
            _ctxMenu.Items.Add(_miSaveTrImg);
            _ctxMenu.Items.Add(_miSepOcr2);
            _ctxMenu.Items.Add(_miSelectAll);
            _ctxMenu.Items.Add(_miCopyAll);
            _ctxMenu.Items.Add(_miTextMode);
            _ctxMenu.Items.Add(_miSepOcr3);
            _ctxMenu.Items.Add(miFileInfo);
            _ctxMenu.Items.Add(miCopyImg);
            _ctxMenu.Items.Add(_miRot);
            _ctxMenu.Items.Add(miBg);
            _ctxMenu.Items.Add(_miReset);

            _ctxMenu.Opening += (s, e) =>
            {
                _ctxMenu.ForeColor = AppBrand.TextPrimary;
                bool canTr = CanTranslateCurrent;
                bool canText = CanLiveTextCurrent;
                bool canZoom = CanZoomCurrent;
                bool canRot = CanRotateCurrent;
                bool hasSel = canText && _canvas.HasTextSelection;
                bool hasWords = canText && _canvas.WordCount > 0;
                bool hasAnyText = canText && (hasWords || !string.IsNullOrEmpty(_ocrFallbackText));
                bool hasTr = canTr && _canvas.TranslationBlockCount > 0;

                _miCopySel.Visible = canText;
                _miGoogleSearch.Visible = canText;
                _miSepOcr1.Visible = canText && canTr;
                _miToggleTr.Visible = canTr;
                _miCopyTrAll.Visible = canTr;
                _miSaveTrImg.Visible = canTr;
                _miSepOcr2.Visible = canTr && canText;
                _miSelectAll.Visible = canText;
                _miCopyAll.Visible = canText;
                _miTextMode.Visible = canText;
                _miSepOcr3.Visible = canText || canTr;
                _miRot.Visible = canRot;
                _miReset.Visible = canZoom;

                _miCopySel.Enabled = hasSel;
                _miGoogleSearch.Enabled = hasSel;
                _miSelectAll.Enabled = hasWords;
                _miCopyAll.Enabled = hasAnyText;
                _miToggleTr.Enabled = canTr;
                _miCopyTrAll.Enabled = hasTr;
                _miSaveTrImg.Enabled = hasTr;
                _miTextMode.Enabled = canText;
                _miRot.Enabled = canRot;
                _miReset.Enabled = canZoom;
                _miToggleTr.Checked = canTr && _canvas.ShowTranslatedOverlay;
                _miTextMode.Checked = canText && _canvas.TextSelectMode;
            };

            _moreMenu = new ContextMenuStrip();
            _moreMenu.Renderer = new ToolStripProfessionalRenderer(colors);
            _moreMenu.ForeColor = AppBrand.TextPrimary;
            _moreMenu.Font = new Font("Segoe UI", 9f);

            _mSaveTr = new ToolStripMenuItem("Enregistrer l'image traduite...");
            _mSaveTr.Click += (s, e) => SaveTranslatedCompositeImage();
            _mSepSaveTr = new ToolStripSeparator();

            _mRot = new ToolStripMenuItem("Pivoter 90°  (R)");
            _mRot.Click += (s, e) => RotateCurrent();

            ToolStripMenuItem mBg = new ToolStripMenuItem("Changer le fond : Auto / Damier / Sombre / Clair  (B)");
            mBg.Click += (s, e) => CycleBackground();

            ToolStripMenuItem mFull = new ToolStripMenuItem("Plein ecran  (F)");
            mFull.Click += (s, e) => ToggleFullScreen();

            ToolStripMenuItem mAdaptSize = new ToolStripMenuItem("Taille fenetre adaptee a l'ecran");
            mAdaptSize.Click += (s, e) => ResetToAdaptiveSize();

            _mSepZoom = new ToolStripSeparator();
            _mZoom100 = new ToolStripMenuItem("Taille reelle 100%  (1)");
            _mZoom100.Click += (s, e) => { if (CanZoomCurrent) _canvas.SetActualSize100(); };

            _mFit = new ToolStripMenuItem("Ajuster a la fenetre  (0)");
            _mFit.Click += (s, e) => { if (CanZoomCurrent) _canvas.ResetZoom(); };

            ToolStripMenuItem mOpts = new ToolStripMenuItem("Parametres & Options...");
            mOpts.Click += (s, e) => Program.OpenSettingsTab(0);

            ToolStripMenuItem mHelp = new ToolStripMenuItem("Aide & A propos...");
            mHelp.Click += (s, e) => Program.OpenSettingsTab(3);

            _moreMenu.Items.Add(_mSaveTr);
            _moreMenu.Items.Add(_mSepSaveTr);
            _moreMenu.Items.Add(_mRot);
            _moreMenu.Items.Add(mBg);
            _moreMenu.Items.Add(mFull);
            _moreMenu.Items.Add(mAdaptSize);
            _moreMenu.Items.Add(_mSepZoom);
            _moreMenu.Items.Add(_mZoom100);
            _moreMenu.Items.Add(_mFit);
            _moreMenu.Items.Add(new ToolStripSeparator());
            _moreMenu.Items.Add(mOpts);
            _moreMenu.Items.Add(mHelp);

            _moreMenu.Opening += (s, e) =>
            {
                _moreMenu.ForeColor = AppBrand.TextPrimary;
                bool canTr = CanTranslateCurrent;
                bool canRot = CanRotateCurrent;
                bool canZoom = CanZoomCurrent;
                _mSaveTr.Visible = canTr;
                _mSaveTr.Enabled = canTr && _canvas.TranslationBlockCount > 0;
                _mSepSaveTr.Visible = canTr;
                _mRot.Visible = canRot;
                _mRot.Enabled = canRot;
                _mSepZoom.Visible = canZoom;
                _mZoom100.Visible = canZoom;
                _mZoom100.Enabled = canZoom;
                _mFit.Visible = canZoom;
                _mFit.Enabled = canZoom;
            };
        }

        private void AddTargetLangMenuItem(string label, string code)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Tag = code;
            item.Click += (s, e) =>
            {
                Program.Config.TranslateTarget = code;
                Program.Config.Save(null);
                _btnTrLang.Text = "▾" + code.ToUpper();
                Interlocked.Increment(ref _trRequestId);
                _translating = false;
                _loadedTranslationLang = "";
                _canvas.ClearTranslationData();
                if (CanTranslateCurrent) StartInPlaceTranslation();
            };
            _trLangMenu.Items.Add(item);
        }

        private void ShowTranslateLangMenu()
        {
            if (!CanTranslateCurrent) return;
            _trLangMenu.ForeColor = AppBrand.TextPrimary;
            string cur = (Program.Config.TranslateTarget ?? "fr").ToLower();
            for (int i = 0; i < _trLangMenu.Items.Count; i++)
            {
                ToolStripMenuItem mi = _trLangMenu.Items[i] as ToolStripMenuItem;
                if (mi != null) mi.Checked = string.Equals(mi.Tag as string, cur, StringComparison.OrdinalIgnoreCase);
            }
            _trLangMenu.Show(_btnTrLang, new Point(0, _btnTrLang.Height));
        }

        private void ShowMoreMenu()
        {
            _moreMenu.ForeColor = AppBrand.TextPrimary;
            _moreMenu.Show(_btnMore, new Point(0, _btnMore.Height));
        }

        protected override void OnResizeBegin(EventArgs e)
        {
            base.OnResizeBegin(e);
            _sizeBeforeResize = this.Size;
        }

        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            if (!_isFullScreen && this.Size != _sizeBeforeResize)
            {
                _userResizedWindow = true;
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateResponsiveChrome();
            ApplyResponsiveInfoRight();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_btnFontNormal != null) { _btnFontNormal.Dispose(); _btnFontNormal = null; }
                if (_btnFontCompact != null) { _btnFontCompact.Dispose(); _btnFontCompact = null; }
                if (_btnFontUltra != null) { _btnFontUltra.Dispose(); _btnFontUltra = null; }
            }
            base.Dispose(disposing);
        }

        private void ApplyAdaptiveBoundsForScreen(Screen targetScreen, bool allowRememberedSize)
        {
            Rectangle wa = AdaptiveWindowLayout.GetWorkingAreaOrFallback(targetScreen);
            this.MinimumSize = AdaptiveWindowLayout.ComputePreviewMinimumSize(wa);

            if (_isFullScreen)
            {
                this.Bounds = wa;
                if (_restoreBounds.Width > 0 && _restoreBounds.Height > 0)
                {
                    Size maxFloat = AdaptiveWindowLayout.ComputePreviewMaxFloatingSize(wa);
                    _restoreBounds = AdaptiveWindowLayout.ClampBoundsToWorkingArea(_restoreBounds, wa, this.MinimumSize, maxFloat);
                }
            }
            else
            {
                this.Bounds = AdaptiveWindowLayout.ComputePreviewBounds(
                    wa,
                    allowRememberedSize && Program.Config.RememberWindowSize,
                    allowRememberedSize && Program.Config.WindowSizeCustom,
                    Program.Config.WindowWidth,
                    Program.Config.WindowHeight);
            }

            UpdateResponsiveChrome();
            ApplyResponsiveInfoRight();
        }

        public void ResetToAdaptiveSize()
        {
            _isFullScreen = false;
            _userResizedWindow = false;
            Program.Config.WindowSizeCustom = false;
            Program.Config.WindowWidth = 0;
            Program.Config.WindowHeight = 0;
            Program.Config.Save(null);

            Screen scr = this.Visible ? Screen.FromControl(this) : AdaptiveWindowLayout.ResolveScreenForHandleOrCursor(IntPtr.Zero);
            ApplyAdaptiveBoundsForScreen(scr, false);
            if (_canvas != null && _canvas.Image != null) _canvas.ResetZoom();
            if (_infoBar != null) _infoBar.Invalidate();
        }

        public void HandleDisplaySettingsChanged()
        {
            if (IsDisposed) return;
            Screen scr = this.Visible ? Screen.FromControl(this) : AdaptiveWindowLayout.ResolveScreenForHandleOrCursor(IntPtr.Zero);
            Rectangle wa = AdaptiveWindowLayout.GetWorkingAreaOrFallback(scr);
            this.MinimumSize = AdaptiveWindowLayout.ComputePreviewMinimumSize(wa);

            if (_isFullScreen)
            {
                this.Bounds = wa;
                if (_restoreBounds.Width > 0 && _restoreBounds.Height > 0)
                {
                    Size maxFloat = AdaptiveWindowLayout.ComputePreviewMaxFloatingSize(wa);
                    _restoreBounds = AdaptiveWindowLayout.ClampBoundsToWorkingArea(_restoreBounds, wa, this.MinimumSize, maxFloat);
                }
            }
            else if (this.Visible)
            {
                Size maxFloat = AdaptiveWindowLayout.ComputePreviewMaxFloatingSize(wa);
                this.Bounds = AdaptiveWindowLayout.ClampBoundsToWorkingArea(this.Bounds, wa, this.MinimumSize, maxFloat);
            }
            else
            {
                ApplyAdaptiveBoundsForScreen(scr, true);
            }

            UpdateResponsiveChrome();
            ApplyResponsiveInfoRight();
            if (_infoBar != null) _infoBar.Invalidate();
        }

        private void UpdateResponsiveChrome()
        {
            if (_header == null || _infoBar == null || _btnClose == null) return;

            int w = this.ClientSize.Width;
            int h = this.ClientSize.Height;
            int density = (w < 600) ? 2 : ((w < 780 || h < 480) ? 1 : 0);
            if (density == _chromeDensity) return;
            _chromeDensity = density;

            Font btnFont = (density == 2) ? _btnFontUltra : ((density == 1) ? _btnFontCompact : _btnFontNormal);
            int headerH = (density == 2) ? 36 : ((density == 1) ? 38 : 42);
            int infoH = (density == 2) ? 24 : ((density == 1) ? 26 : 28);
            int logoSz = (density == 2) ? 20 : ((density == 1) ? 22 : 24);
            int logoX = (density == 2) ? 8 : 12;

            _header.SuspendLayout();
            _header.Height = headerH;
            if (_logoBox != null)
            {
                _logoBox.Size = new Size(logoSz, logoSz);
                _logoBox.Location = new Point(logoX, (headerH - logoSz) / 2);
            }
            if (_titleLabel != null)
            {
                _titleLabel.Padding = new Padding(logoX + logoSz + 6, 0, 4, 0);
            }

            _btnClose.Width = (density == 2) ? 32 : ((density == 1) ? 34 : 38);
            _btnMore.Width = (density == 2) ? 30 : ((density == 1) ? 32 : 36);
            _btnOpen.Width = (density == 2) ? 44 : ((density == 1) ? 48 : 54);
            _btnCopy.Width = (density == 2) ? 50 : ((density == 1) ? 58 : 72);
            _btnText.Width = (density == 2) ? 42 : ((density == 1) ? 46 : 58);
            _btnTrLang.Width = (density == 2) ? 34 : ((density == 1) ? 36 : 40);
            _btnTranslate.Width = (density == 2) ? 46 : ((density == 1) ? 52 : 68);
            _btnNext.Width = (density == 2) ? 22 : ((density == 1) ? 24 : 28);
            _btnPrev.Width = (density == 2) ? 22 : ((density == 1) ? 24 : 28);
            _pageControls.Width = (density == 2) ? 74 : ((density == 1) ? 84 : 100);
            _btnPgPrev.Width = (density == 2) ? 20 : 24;
            _btnPgNext.Width = (density == 2) ? 20 : 24;

            Button[] allBtns = new Button[] { _btnClose, _btnMore, _btnOpen, _btnCopy, _btnText, _btnTrLang, _btnTranslate, _btnNext, _btnPrev, _btnPgPrev, _btnPgNext };
            for (int i = 0; i < allBtns.Length; i++)
            {
                if (allBtns[i] != null && btnFont != null) allBtns[i].Font = btnFont;
            }
            _header.ResumeLayout(true);

            _infoBar.Height = infoH;
            _infoBar.Padding = new Padding(density == 2 ? 8 : 12, 0, 20, 0);
            UpdateActionButtons();
        }

        private void ApplyResponsiveInfoRight()
        {
            if (_infoBar == null || _infoRight == null) return;
            int w = this.ClientSize.Width;
            if (w >= 920)
            {
                _infoRight.Text = _infoRightFull;
                _infoRight.Visible = !string.IsNullOrEmpty(_infoRightFull);
            }
            else if (w >= 700)
            {
                _infoRight.Text = _infoRightMedium;
                _infoRight.Visible = !string.IsNullOrEmpty(_infoRightMedium);
            }
            else if (w >= 560)
            {
                _infoRight.Text = _infoRightCompact;
                _infoRight.Visible = !string.IsNullOrEmpty(_infoRightCompact);
            }
            else
            {
                _infoRight.Visible = false;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && !_isFullScreen)
            {
                int lp = m.LParam.ToInt32();
                int screenX = (short)(lp & 0xffff);
                int screenY = (short)((lp >> 16) & 0xffff);
                Point pos = this.PointToClient(new Point(screenX, screenY));
                int w = this.ClientSize.Width;
                int h = this.ClientSize.Height;

                if (pos.X >= w - 18 && pos.Y >= h - 18)
                {
                    m.Result = (IntPtr)HTBOTTOMRIGHT;
                    return;
                }
                if (pos.X <= 6 && pos.Y >= h - 12)
                {
                    m.Result = (IntPtr)HTBOTTOMLEFT;
                    return;
                }
                if (pos.Y >= h - 6)
                {
                    m.Result = (IntPtr)HTBOTTOM;
                    return;
                }
                if (pos.X <= 6)
                {
                    m.Result = (IntPtr)HTLEFT;
                    return;
                }
                if (pos.X >= w - 6 && pos.Y > (_header != null ? _header.Height : 42))
                {
                    m.Result = (IntPtr)HTRIGHT;
                    return;
                }
            }
            base.WndProc(ref m);
        }

        private Button MakeHeaderButton(string text, int width, Color fg, EventHandler onClick)
        {
            Button btn = new Button
            {
                Text = text,
                Dock = DockStyle.Right,
                Width = width,
                FlatStyle = FlatStyle.Flat,
                ForeColor = fg,
                BackColor = AppBrand.BgHeader,
                Font = _btnFontNormal ?? new Font("Segoe UI", 8.4f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = AppBrand.BgHover;
            btn.Click += onClick;
            return btn;
        }

        private void ToggleTextMode()
        {
            if (!CanLiveTextCurrent) return;
            if (!Program.Config.EnableLiveText)
            {
                ShowTransientInfo("Live Text est desactive dans les options.", AppBrand.AmberWarn);
                return;
            }
            if (_canvas.Image == null) return;

            if (_canvas.WordCount == 0 && !_ocrScanning && string.IsNullOrEmpty(_ocrFallbackText))
            {
                _canvas.TextSelectMode = true;
                UpdateActionButtons();
                StartOcrScanForCurrentImage(false);
                return;
            }

            _canvas.TextSelectMode = !_canvas.TextSelectMode;
            UpdateActionButtons();
            UpdateInfoBar();
        }

        private void ToggleOrStartTranslation()
        {
            if (!CanTranslateCurrent) return;
            if (_canvas.Image == null || _translating) return;

            string targetLang = (Program.Config.TranslateTarget ?? "fr").ToLower();
            if (_canvas.TranslationBlockCount > 0 && string.Equals(_loadedTranslationLang, targetLang, StringComparison.OrdinalIgnoreCase))
            {
                _canvas.ShowTranslatedOverlay = !_canvas.ShowTranslatedOverlay;
                UpdateActionButtons();
                UpdateInfoBar();
                return;
            }

            StartInPlaceTranslation();
        }

        private void StartInPlaceTranslation()
        {
            if (!CanTranslateCurrent) return;
            if (_canvas.Image == null || string.IsNullOrEmpty(_currentFile) || _translating) return;

            if (_canvas.WordCount == 0)
            {
                StartOcrScanForCurrentImage(true);
                return;
            }

            RunTranslationWorkerFromCurrentWords();
        }

        private void RunTranslationWorkerFromCurrentWords()
        {
            if (!CanTranslateCurrent || _canvas.Image == null || _canvas.WordCount == 0) return;

            int trReq = Interlocked.Increment(ref _trRequestId);
            _translating = true;
            UpdateActionButtons();
            UpdateInfoBar();

            Bitmap bmpSnapshot = null;
            try { bmpSnapshot = new Bitmap(_canvas.Image); }
            catch { _translating = false; UpdateActionButtons(); return; }
            int snapshotWidth = bmpSnapshot.Width;
            int snapshotHeight = bmpSnapshot.Height;

            // Lecture directe depuis la memoire du canvas (fonctionne meme sans cache disque)
            List<OcrWord> wordsSnapshot = _canvas.GetOcrWordsCopy();

            string targetFile = _currentFile;
            int targetPage = _currentPage;
            int targetRot = _rotationDeg;
            string ocrLang = Program.Config.OcrLanguage;
            string targetLang = (Program.Config.TranslateTarget ?? "fr").ToLower();
            bool useCache = Program.Config.EnableCache;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    TranslationResult trRes = null;
                    string trCacheFile = null;
                    if (useCache)
                    {
                        try { trCacheFile = PreviewCache.GetTranslationCachePath(targetFile, targetPage, targetRot, ocrLang, targetLang, snapshotWidth, snapshotHeight); }
                        catch { }
                    }

                    if (trCacheFile != null && File.Exists(trCacheFile))
                    {
                        try
                        {
                            string cachedRaw = File.ReadAllText(trCacheFile, Encoding.UTF8);
                            TranslationResult parsed = PhoenixConfig.ParseTranslationBlocks(cachedRaw);
                            if (parsed.Blocks.Count > 0) trRes = parsed;
                        }
                        catch { trRes = null; }
                    }

                    if (trRes == null)
                    {
                        trRes = PhoenixConfig.TranslateOcrWordsInPlace(bmpSnapshot, wordsSnapshot, targetLang);
                        if (trReq != _trRequestId) return;

                        if (trRes.Blocks.Count > 0 && trCacheFile != null)
                        {
                            try
                            {
                                File.WriteAllText(trCacheFile, PhoenixConfig.SerializeTranslationBlocks(trRes.Blocks), Encoding.UTF8);
                            }
                            catch { }
                        }
                    }

                    if (trReq != _trRequestId) return;

                    if (!this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            if (trReq != _trRequestId) return;
                            _translating = false;

                            if (trRes.Blocks.Count > 0)
                            {
                                if (_canvas.Image == null) return;
                                float sx = (float)_canvas.Image.Width / snapshotWidth;
                                float sy = (float)_canvas.Image.Height / snapshotHeight;
                                foreach (TranslationBlock block in trRes.Blocks)
                                    block.Bounds = ZoomCanvas.ScaleBounds(block.Bounds, sx, sy);
                                _loadedTranslationLang = targetLang;
                                _canvas.SetTranslationBlocks(trRes.Blocks, true);
                                _ocrStatusHint = string.Format("Traduit ({0}) : {1} ligne(s)", targetLang.ToUpper(), trRes.Blocks.Count);
                            }
                            else
                            {
                                ShowTransientInfo(!string.IsNullOrEmpty(trRes.ErrorMessage) ? trRes.ErrorMessage : "Impossible de traduire.", AppBrand.AmberWarn);
                            }

                            UpdateActionButtons();
                            UpdateInfoBar();
                        }));
                    }
                }
                catch (Exception ex)
                {
                    PostToUi(() =>
                    {
                        if (trReq != _trRequestId) return;
                        _translating = false;
                        ShowTransientInfo("Erreur de traduction : " + ex.Message, AppBrand.AmberWarn);
                        UpdateActionButtons();
                        UpdateInfoBar();
                    });
                }
                finally
                {
                    if (bmpSnapshot != null)
                    {
                        try { bmpSnapshot.Dispose(); } catch { }
                    }
                }
            });
        }

        private void PostToUi(Action action)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            try { BeginInvoke(action); }
            catch (InvalidOperationException) { }
        }

        private void OnCanvasSelectionChanged()
        {
            UpdateActionButtons();
            UpdateInfoBar();
        }

        private void UpdateActionButtons()
        {
            bool canText = CanLiveTextCurrent;
            bool canTr = CanTranslateCurrent;
            bool compact = (_chromeDensity > 0);
            _btnText.Visible = canText;
            _btnText.Enabled = canText;
            _btnTranslate.Visible = canTr;
            _btnTranslate.Enabled = canTr;
            _btnTrLang.Visible = canTr;
            _btnTrLang.Enabled = canTr;
            _btnTrLang.Text = "▾" + (Program.Config.TranslateTarget ?? "fr").ToUpper();

            if (_translating)
            {
                _btnTranslate.Text = "Trad...";
                _btnTranslate.BackColor = AppBrand.BlueTranslate;
                _btnTranslate.ForeColor = Color.White;
            }
            else if (_canvas.ShowTranslatedOverlay)
            {
                _btnTranslate.Text = compact ? "Orig." : "Original";
                _btnTranslate.BackColor = AppBrand.BlueTranslate;
                _btnTranslate.ForeColor = Color.White;
            }
            else
            {
                _btnTranslate.Text = compact ? "Trad." : "Traduire";
                _btnTranslate.BackColor = AppBrand.BgHeader;
                _btnTranslate.ForeColor = (_canvas.TranslationBlockCount > 0) ? AppBrand.BlueTranslate : AppBrand.TextSecondary;
            }
            _btnTranslate.FlatAppearance.MouseOverBackColor = _canvas.ShowTranslatedOverlay ? AppBrand.BlueTranslate : AppBrand.BgHover;

            if (_canvas.TextSelectMode)
            {
                _btnText.BackColor = AppBrand.CrimsonTint;
                _btnText.ForeColor = AppBrand.IsLight ? AppBrand.CrimsonDark : Color.White;
            }
            else
            {
                _btnText.BackColor = AppBrand.BgHeader;
                _btnText.ForeColor = (_canvas.WordCount > 0) ? AppBrand.GreenOk : AppBrand.TextSecondary;
            }
            _btnText.FlatAppearance.MouseOverBackColor = AppBrand.BgHover;
            _btnText.Text = _ocrScanning ? "OCR..." : "Texte";

            if (_canvas.HasTextSelection)
            {
                _btnCopy.Text = (_chromeDensity == 2) ? "Cop." : (compact ? "Cop. txt" : "Copier txt");
                _btnCopy.BackColor = AppBrand.Crimson;
                _btnCopy.ForeColor = Color.White;
                _btnCopy.FlatAppearance.MouseOverBackColor = AppBrand.CrimsonDark;
            }
            else
            {
                _btnCopy.Text = "Copier";
                _btnCopy.BackColor = AppBrand.BgHeader;
                _btnCopy.ForeColor = AppBrand.TextSecondary;
                _btnCopy.FlatAppearance.MouseOverBackColor = AppBrand.BgHover;
            }
        }

        private void ShowFileInformation()
        {
            string path = _currentFile;
            if (string.IsNullOrEmpty(path)) return;
            bool folder = _currentIsFolder;
            var stats = _folderStats;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string text = folder ? QuickViewDocuments.GetFolderInfoSummaryText(path, stats) :
                    UniversalFilePreview.FactsText(path);
                PostToUi(() =>
                {
                    if (!IsDisposed && string.Equals(_currentFile, path, StringComparison.OrdinalIgnoreCase))
                        MessageBox.Show(this, text, "Informations", MessageBoxButtons.OK, MessageBoxIcon.Information);
                });
            });
        }

        private void CopySmart()
        {
            if (_canvas.HasTextSelection) { CopySelectedTextOnly(); return; }
            if (_showingFileFacts && !string.IsNullOrEmpty(_currentFile))
            {
                try { Clipboard.SetText(UniversalFilePreview.FactsText(_currentFile)); } catch { }
                return;
            }
            if (!string.IsNullOrEmpty(_currentFile) && Directory.Exists(_currentFile))
            {
                try
                {
                    string summary = QuickViewDocuments.GetFolderInfoSummaryText(_currentFile, _folderStats);
                    Clipboard.SetText(string.IsNullOrEmpty(summary) ? _currentFile : summary);
                    ShowTransientInfo("Informations du dossier copiées !", AppBrand.GreenOk);
                }
                catch { }
                return;
            }
            if (!string.IsNullOrEmpty(_currentFile) && (QuickViewDocuments.IsOfficeFile(_currentFile) || QuickViewDocuments.IsTextFile(_currentFile)))
            {
                string text = QuickViewDocuments.GetPageText(_currentFile, _currentPage);
                if (text.Length > 0)
                {
                    try { Clipboard.SetText(text); } catch { }
                    return;
                }
            }
            CopyImageToClipboard();
        }

        private void CopySelectedTextOnly()
        {
            string txt = _canvas.GetSelectedText();
            if (string.IsNullOrEmpty(txt)) return;
            try
            {
                Clipboard.SetText(txt);
                ShowTransientInfo(string.Format("Texte copie ({0} mot(s), {1} caracteres) !", _canvas.SelectedWordCount, txt.Length), AppBrand.GreenOk);
            }
            catch { }
        }

        private void CopyAllDetectedText()
        {
            string txt = _canvas.WordCount > 0 ? _canvas.GetAllDetectedText() : _ocrFallbackText;
            if (string.IsNullOrEmpty(txt))
            {
                ShowTransientInfo("Aucun texte detecte sur cet apercu.", AppBrand.AmberWarn);
                return;
            }
            try
            {
                Clipboard.SetText(txt);
                ShowTransientInfo(string.Format("Tout le texte original copie ({0} caracteres) !", txt.Length), AppBrand.GreenOk);
            }
            catch { }
        }

        private void CopyAllTranslatedText()
        {
            string txt = _canvas.GetAllTranslatedText();
            if (string.IsNullOrEmpty(txt))
            {
                ShowTransientInfo("Aucune traduction disponible sur cet apercu.", AppBrand.AmberWarn);
                return;
            }
            try
            {
                Clipboard.SetText(txt);
                ShowTransientInfo(string.Format("Tout le texte traduit copie ({0} caracteres) !", txt.Length), AppBrand.GreenOk);
            }
            catch { }
        }

        private void SaveTranslatedCompositeImage()
        {
            if (!CanTranslateCurrent || _canvas.Image == null) return;
            if (_canvas.TranslationBlockCount == 0)
            {
                ShowTransientInfo("Cliquez d'abord sur 'Traduire' avant d'enregistrer.", AppBrand.AmberWarn);
                return;
            }

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                string baseName = Path.GetFileNameWithoutExtension(_currentFile ?? "apercu");
                string lang = (Program.Config.TranslateTarget ?? "fr").ToUpper();
                sfd.Title = "Enregistrer l'image traduite";
                sfd.FileName = baseName + "_traduit_" + lang + ".jpg";
                sfd.Filter = "Image JPEG (*.jpg)|*.jpg|Image PNG (*.png)|*.png";
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        using (Bitmap comp = _canvas.RenderCompositeBitmapWithTranslation())
                        {
                            if (comp != null)
                            {
                                string ext = Path.GetExtension(sfd.FileName).ToLower();
                                comp.Save(sfd.FileName, ext == ".png" ? ImageFormat.Png : ImageFormat.Jpeg);
                                ShowTransientInfo("Image traduite enregistree : " + Path.GetFileName(sfd.FileName), AppBrand.GreenOk);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        ShowTransientInfo("Erreur enregistrement : " + ex.Message, AppBrand.AmberWarn);
                    }
                }
            }
        }

        private void SelectAllDetectedText()
        {
            if (!CanLiveTextCurrent) return;
            if (_canvas.WordCount > 0)
            {
                _canvas.SelectAllText();
                ShowTransientInfo(string.Format("{0} mot(s) selectionne(s) — Ctrl+C pour copier.", _canvas.SelectedWordCount), AppBrand.GreenOk);
            }
            else if (!string.IsNullOrEmpty(_ocrFallbackText))
            {
                CopyAllDetectedText();
            }
        }

        private void SearchSelectedTextOnGoogle()
        {
            string txt = _canvas.GetSelectedText().Trim();
            if (string.IsNullOrEmpty(txt)) return;
            try
            {
                string query = Uri.EscapeDataString(txt.Length > 250 ? txt.Substring(0, 250) : txt);
                Process.Start(new ProcessStartInfo { FileName = "https://www.google.com/search?q=" + query, UseShellExecute = true });
            }
            catch { }
        }

        private void ShowTransientInfo(string msg, Color color)
        {
            _infoLeft.ForeColor = color;
            _infoLeft.Text = msg;
        }

        private void ToggleFullScreen()
        {
            Screen scr = Screen.FromControl(this);
            Rectangle wa = AdaptiveWindowLayout.GetWorkingAreaOrFallback(scr);
            if (!_isFullScreen)
            {
                _restoreBounds = this.Bounds;
                this.MinimumSize = AdaptiveWindowLayout.ComputePreviewMinimumSize(wa);
                this.Bounds = wa;
                _isFullScreen = true;
            }
            else
            {
                Size minSize = AdaptiveWindowLayout.ComputePreviewMinimumSize(wa);
                Size maxFloat = AdaptiveWindowLayout.ComputePreviewMaxFloatingSize(wa);
                this.MinimumSize = minSize;
                if (_restoreBounds.Width > 0 && _restoreBounds.Height > 0)
                    this.Bounds = AdaptiveWindowLayout.ClampBoundsToWorkingArea(_restoreBounds, wa, minSize, maxFloat);
                else
                    this.Bounds = AdaptiveWindowLayout.ComputePreviewBounds(wa, false, false, 0, 0);
                _isFullScreen = false;
            }
            UpdateResponsiveChrome();
            ApplyResponsiveInfoRight();
            _infoBar.Invalidate();
            _canvas.ResetZoom();
        }

        private void RotateCurrent()
        {
            if (!CanRotateCurrent || _canvas.Image == null) return;
            Interlocked.Increment(ref _ocrRequestId);
            Interlocked.Increment(ref _trRequestId);
            KillActiveOcrProcess();
            _ocrScanning = false;
            _translating = false;
            _ocrFallbackText = "";
            _ocrStatusHint = "";
            _rotationDeg = (_rotationDeg + 90) % 360;
            _loadedTranslationLang = "";
            _canvas.Rotate90();
            UpdateActionButtons();
            UpdateInfoBar();
            if (Program.Config.EnableLiveText && (Program.Config.AutoDetectText || _canvas.TextSelectMode))
            {
                StartOcrScanForCurrentImage(false);
            }
        }

        private void CycleBackground()
        {
            _canvas.BgMode = (_canvas.BgMode + 1) % 4;
            Program.Config.CanvasBgMode = _canvas.BgMode;
            Program.Config.Save(null);
            UpdateInfoBar();
        }

        private void CopyImageToClipboard()
        {
            if (_canvas.Image == null) return;
            try
            {
                if (_canvas.ShowTranslatedOverlay && _canvas.TranslationBlockCount > 0)
                {
                    using (Bitmap comp = _canvas.RenderCompositeBitmapWithTranslation())
                    {
                        if (comp != null) Clipboard.SetImage(comp);
                    }
                    ShowTransientInfo("Image traduite copiee dans le presse-papiers !", AppBrand.GreenOk);
                }
                else
                {
                    Clipboard.SetImage(_canvas.Image);
                    ShowTransientInfo("Image copiee dans le presse-papiers !", AppBrand.GreenOk);
                }
            }
            catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                HidePreview();
                return;
            }
            base.OnFormClosing(e);
        }

        public void ForceClose()
        {
            _allowClose = true;
            _fadeTimer.Stop();
            _crispZoomTimer.Stop();
            KillActiveProcess();
            Interlocked.Increment(ref _folderStatsReqId);
            KillActiveOcrProcess();
            ClearPrefetchCache();
            DisposeCurrentImage();
            this.Close();
        }

        public void HidePreview()
        {
            _fadeTimer.Stop();
            _crispZoomTimer.Stop();
            if (!_isFullScreen && _userResizedWindow && Program.Config.RememberWindowSize &&
                this.Width >= this.MinimumSize.Width && this.Height >= this.MinimumSize.Height)
            {
                if (!Program.Config.WindowSizeCustom || Program.Config.WindowWidth != this.Width || Program.Config.WindowHeight != this.Height)
                {
                    Program.Config.WindowWidth = this.Width;
                    Program.Config.WindowHeight = this.Height;
                    Program.Config.WindowSizeCustom = true;
                    Program.Config.Save(null);
                }
            }
            _userResizedWindow = false;
            Interlocked.Increment(ref _requestId);
            Interlocked.Increment(ref _ocrRequestId);
            Interlocked.Increment(ref _trRequestId);
            Interlocked.Increment(ref _folderStatsReqId);
            KillActiveProcess();
            KillActiveOcrProcess();
            _ocrScanning = false;
            _translating = false;
            _loadedTranslationLang = "";
            _canvas.TextSelectMode = false;
            this.Hide();
            ClearPrefetchCache();
            DisposeCurrentImage();
        }

        private void OpenCurrentWithDefaultApp()
        {
            if (string.IsNullOrEmpty(_currentFile) || (!File.Exists(_currentFile) && !Directory.Exists(_currentFile))) return;
            try
            {
                Process.Start(new ProcessStartInfo { FileName = _currentFile, UseShellExecute = true });
                HidePreview();
            }
            catch { }
        }

        private string MakePrefetchKey(string path, int boxPx, int page)
        {
            return (path ?? "") + "|" + boxPx + "|p" + page;
        }

        private Bitmap TryTakePrefetched(string path, int boxPx, int page)
        {
            string key = MakePrefetchKey(path, boxPx, page);
            lock (_prefetchLock)
            {
                Bitmap cached;
                if (_prefetchMap.TryGetValue(key, out cached) && cached != null)
                {
                    try { return new Bitmap(cached); }
                    catch { return null; }
                }
            }
            return null;
        }

        private void StorePrefetched(string path, int boxPx, int page, Bitmap bmp)
        {
            if (bmp == null) return;
            long bytes = BitmapBytes(bmp);
            if (bytes > PrefetchBudget) { bmp.Dispose(); return; }
            string key = MakePrefetchKey(path, boxPx, page);
            lock (_prefetchLock)
            {
                if (_prefetchMap.ContainsKey(key))
                {
                    bmp.Dispose();
                    return;
                }
                while (_prefetchOrder.Count > 0 && (_prefetchOrder.Count >= 2 || _prefetchBytes + bytes > PrefetchBudget))
                {
                    string oldest = _prefetchOrder.Dequeue();
                    Bitmap oldBmp;
                    if (_prefetchMap.TryGetValue(oldest, out oldBmp))
                    {
                        _prefetchMap.Remove(oldest);
                        if (oldBmp != null) try { _prefetchBytes -= BitmapBytes(oldBmp); oldBmp.Dispose(); } catch { }
                    }
                }
                _prefetchMap[key] = bmp;
                _prefetchBytes += bytes;
                _prefetchOrder.Enqueue(key);
            }
        }

        private void ClearPrefetchCache()
        {
            lock (_prefetchLock)
            {
                foreach (KeyValuePair<string, Bitmap> kv in _prefetchMap)
                {
                    if (kv.Value != null) try { kv.Value.Dispose(); } catch { }
                }
                _prefetchMap.Clear();
                _prefetchOrder.Clear();
                _prefetchBytes = 0;
            }
        }

        private void PrefetchAdjacentSiblings(int boxPx)
        {
            if (_siblings == null || _siblings.Count <= 1 || _siblingIndex < 0) return;
            List<string> candidates = new List<string>();
            int nextIdx = (_siblingIndex + 1) % _siblings.Count;
            candidates.Add(_siblings[nextIdx]);

            int reqSnap = _requestId;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(180);
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (reqSnap != _requestId || IsDisposed) return;
                    string target = candidates[i];
                    if (string.IsNullOrEmpty(target) || Directory.Exists(target) || !File.Exists(target) ||
                        !PhoenixConfig.IsRasterPreviewFormat(target) ||
                        !Program.Config.IsPreviewFileExtensionEnabled(target)) continue;
                    string key = MakePrefetchKey(target, boxPx, 1);
                    lock (_prefetchLock) { if (_prefetchMap.ContainsKey(key)) continue; }
                    try
                    {
                        Bitmap pre = PhoenixConfig.TryLoadRasterPreview(target, boxPx);
                        if (pre != null)
                        {
                            if (reqSnap != _requestId || IsDisposed) pre.Dispose();
                            else StorePrefetched(target, boxPx, 1, pre);
                        }
                    }
                    catch { }
                }
            });
        }

        private void BuildSiblingList(string filePath)
        {
            _siblings.Clear();
            _siblingIndex = -1;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<string> siblings = new List<string>();
                try
                {
                    string dir = Path.GetDirectoryName(filePath.TrimEnd(Path.DirectorySeparatorChar));
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                    int scanned = 0;
                    foreach (FileSystemInfo item in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                    {
                        if (!string.Equals(_currentFile, filePath, StringComparison.OrdinalIgnoreCase)) return;
                        if (item is DirectoryInfo || item is FileInfo)
                            siblings.Add(item.FullName);
                        if (++scanned >= 20000) break;
                    }
                    if (!siblings.Exists(p => string.Equals(p, filePath, StringComparison.OrdinalIgnoreCase))) siblings.Add(filePath);
                    siblings.Sort(StringComparer.OrdinalIgnoreCase);
                }
                catch (IOException) { return; }
                catch (UnauthorizedAccessException) { return; }
                catch (ArgumentException) { return; }
                PostToUi(() =>
                {
                    if (!string.Equals(_currentFile, filePath, StringComparison.OrdinalIgnoreCase)) return;
                    _siblings = siblings;
                    _siblingIndex = siblings.FindIndex(p => string.Equals(p, filePath, StringComparison.OrdinalIgnoreCase));
                    string name = Path.GetFileName(filePath.TrimEnd(Path.DirectorySeparatorChar));
                    _titleLabel.Text = (string.IsNullOrEmpty(name) ? filePath : name) +
                        (siblings.Count > 1 && _siblingIndex >= 0 ? string.Format("  [{0}/{1}]", _siblingIndex + 1, siblings.Count) : "");
                });
            });
        }

        private void OpenFolderItem(Point point)
        {
            if (_folderItems == null || _canvas.Image == null) return;
            PointF imagePoint;
            if (!_canvas.TryGetImagePoint(point, out imagePoint)) return;
            int index = QuickViewDocuments.FolderItemIndex(imagePoint, _canvas.Image.Size);
            if (index < 0 || index >= _folderItems.Count) return;
            string path = _folderItems[index];
            ShowFileInternal(path, true, 1);
        }

        private void NavigateParentFolder()
        {
            if (string.IsNullOrEmpty(_currentFile)) return;
            try
            {
                string parent = Path.GetDirectoryName(_currentFile.TrimEnd(Path.DirectorySeparatorChar));
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) ShowFileInternal(parent, true, 1);
            }
            catch (ArgumentException) { }
        }


        public void NavigateSibling(int delta)
        {
            if (_siblings.Count <= 1 || _siblingIndex < 0) return;
            int next = (_siblingIndex + delta + _siblings.Count) % _siblings.Count;
            _siblingIndex = next;
            ShowFileInternal(_siblings[next], false, 1);
        }

        public void NavigatePage(int delta)
        {
            if (_totalPages <= 1 || string.IsNullOrEmpty(_currentFile)) return;
            int nextPage = _currentPage + delta;
            if (nextPage < 1) nextPage = _totalPages;
            if (nextPage > _totalPages) nextPage = 1;
            if (nextPage == _currentPage) return;
            ShowFileInternal(_currentFile, false, nextPage);
        }

        public void ShowFile(string filePath)
        {
            ShowFileInternal(filePath, true, 1, IntPtr.Zero);
        }

        public void ShowFile(string filePath, IntPtr sourceWindowHandle)
        {
            ShowFileInternal(filePath, true, 1, sourceWindowHandle);
        }

        private void ShowFileInternal(string filePath, bool rebuildList, int pageNum)
        {
            ShowFileInternal(filePath, rebuildList, pageNum, IntPtr.Zero);
        }

        private void ShowFileInternal(string filePath, bool rebuildList, int pageNum, IntPtr sourceWindowHandle)
        {
            _crispZoomTimer.Stop();
            int currentReq = Interlocked.Increment(ref _requestId);
            Interlocked.Increment(ref _ocrRequestId);
            Interlocked.Increment(ref _trRequestId);
            KillActiveProcess();
            KillActiveOcrProcess();
            DisposeCurrentImage();
            _folderItems = null;
            Interlocked.Increment(ref _folderStatsReqId);

            bool isNewFile = !string.Equals(_currentFile, filePath, StringComparison.OrdinalIgnoreCase);
            _currentFile = filePath;
            _currentIsFolder = false;
            _showingFileFacts = false;
            _currentContentKind = PreviewCapabilities.ClassifyPathHint(filePath, Program.Config);
            _currentPage = pageNum;
            _rotationDeg = 0;
            _isCrispUpgraded = false;
            _isUpgradingCrisp = false;
            _ocrScanning = false;
            _translating = false;
            _loadedTranslationLang = "";
            _ocrFallbackText = "";
            _ocrStatusHint = "";
            if (isNewFile) { _totalPages = 1; _folderStats = null; }
            if (rebuildList) BuildSiblingList(filePath);

            this.TopMost = Program.Config.TopMost;
            _infoBar.Visible = Program.Config.ShowInfoBar;
            _canvas.BgMode = Program.Config.CanvasBgMode;
            _canvas.ZoomEnabled = CanZoomCurrent;
            _canvas.TextSelectMode = false;

            _pageControls.Visible = (_totalPages > 1);
            _pageLabel.Text = _currentPage + "/" + _totalPages;
            UpdateActionButtons();

            string counter = (_siblings.Count > 1 && _siblingIndex >= 0)
                ? string.Format("  [{0}/{1}]", _siblingIndex + 1, _siblings.Count)
                : "";
            string displayName = Path.GetFileName(filePath.TrimEnd(Path.DirectorySeparatorChar));
            _titleLabel.Text = (string.IsNullOrEmpty(displayName) ? filePath : displayName) + counter;
            _statusLabel.Text = "Chargement de l'apercu...";
            _canvas.Visible = false;
            _statusLabel.Visible = true;
            _infoLeft.Text = "";

            if (!this.Visible)
            {
                _userResizedWindow = false;
                Screen targetScreen = AdaptiveWindowLayout.ResolveScreenForHandleOrCursor(sourceWindowHandle);
                ApplyAdaptiveBoundsForScreen(targetScreen, true);
                if (Program.Config.SmoothFadeIn)
                {
                    this.Opacity = 0.15;
                    this.Show();
                    _fadeTimer.Start();
                }
                else
                {
                    this.Opacity = 1.0;
                    this.Show();
                }
            }
            else
            {
                UpdateResponsiveChrome();
                ApplyResponsiveInfoRight();
            }
            this.Activate();

            int boxPx = Program.Config.PreviewBoxPx;
            int jpgQ = Program.Config.JpegQuality;
            bool useCache = Program.Config.EnableCache;
            int maxCacheMB = Program.Config.CacheMaxMB;
            bool checkMultiPage = isNewFile && Program.Config.EnableMultiPageNav;

            ThreadPool.QueueUserWorkItem(_ => LoadPreviewImage(filePath, currentReq, boxPx, jpgQ, pageNum, useCache, maxCacheMB, checkMultiPage, false));
        }

        private void ScheduleCrispVectorUpgrade()
        {
            if (_isCrispUpgraded || _isUpgradingCrisp || !CanUpgradePreview()) return;
            if (_canvas.Image == null || !_canvas.Visible) return;

            if (_canvas.PixelUpscaleRatio > 1.15f)
            {
                _crispZoomTimer.Stop();
                _crispZoomTimer.Start();
            }
        }

        private void TriggerCrispVectorUpgradeIfNeeded()
        {
            if (_isCrispUpgraded || _isUpgradingCrisp || !CanUpgradePreview()) return;
            if (_canvas.Image == null || !_canvas.Visible || _canvas.PixelUpscaleRatio <= 1.15f) return;

            int CrispBoxPx = PhoenixConfig.IsRasterPreviewFormat(_currentFile) ? 3200 : 2600;
            if (Program.Config.PreviewBoxPx >= CrispBoxPx)
            {
                _isCrispUpgraded = true;
                return;
            }

            _isUpgradingCrisp = true;
            int reqId = Interlocked.Increment(ref _requestId);
            KillActiveProcess();
            UpdateInfoBar();

            string file = _currentFile;
            int pageNum = _currentPage;
            int jpgQ = Math.Min(92, Program.Config.JpegQuality + 4);
            bool useCache = Program.Config.EnableCache;
            int maxCacheMB = Program.Config.CacheMaxMB;

            ThreadPool.QueueUserWorkItem(_ => LoadPreviewImage(file, reqId, CrispBoxPx, jpgQ, pageNum, useCache, maxCacheMB, false, true));
        }

        private bool CanUpgradePreview()
        {
            if (!CanZoomCurrent || string.IsNullOrEmpty(_currentFile)) return false;
            return PhoenixConfig.IsRasterPreviewFormat(_currentFile) ||
                (Program.Config.VectorCrispZoom && PhoenixConfig.IsVectorFormat(_currentFile));
        }

        private void StartOcrScanForCurrentImage(bool chainTranslationAfter)
        {
            if (!CanLiveTextCurrent || (chainTranslationAfter && !CanTranslateCurrent)) return;
            if (_canvas.Image == null || string.IsNullOrEmpty(_currentFile)) return;

            int ocrReq = Interlocked.Increment(ref _ocrRequestId);
            KillActiveOcrProcess();

            Bitmap bmpCopy = null;
            try { bmpCopy = new Bitmap(_canvas.Image); }
            catch { return; }

            string targetFile = _currentFile;
            int targetPage = _currentPage;
            int targetRot = _rotationDeg;
            int imgW = _canvas.Image.Width;
            int imgH = _canvas.Image.Height;
            string langPref = Program.Config.OcrLanguage;
            bool useCache = Program.Config.EnableCache;

            _ocrScanning = true;
            _ocrStatusHint = chainTranslationAfter ? "Detection & traduction..." : "Analyse texte (FR/EN/AR)...";
            UpdateActionButtons();
            UpdateInfoBar();

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    OcrScanResult scan = null;
                    string ocrCacheFile = null;
                    if (useCache)
                    {
                        try { ocrCacheFile = PreviewCache.GetOcrCachePath(targetFile, targetPage, targetRot, langPref, imgW, imgH); }
                        catch { }
                    }

                    if (ocrCacheFile != null && File.Exists(ocrCacheFile))
                    {
                        try
                        {
                            string cachedRaw = File.ReadAllText(ocrCacheFile, Encoding.UTF8);
                            List<OcrWord> parsed = PhoenixConfig.ParseOcrWordsFromText(cachedRaw, 1.0f);
                            if (parsed.Count > 0)
                            {
                                scan = new OcrScanResult();
                                scan.Words = parsed;
                            }
                        }
                        catch { scan = null; }
                    }

                    if (scan == null)
                    {
                        Process ocrProcess = null;
                        scan = PhoenixConfig.RunWindowsOcrOnBitmap(bmpCopy, langPref, (proc) =>
                        {
                            ocrProcess = proc;
                            lock (_ocrProcLock)
                            {
                                if (ocrReq == _ocrRequestId) _activeOcrProcess = proc;
                                else { try { proc.Kill(); } catch { } }
                            }
                        });
                        lock (_ocrProcLock) { if (_activeOcrProcess == ocrProcess) _activeOcrProcess = null; }

                        if (ocrReq != _ocrRequestId) return;

                        // OCR natif Windows 10/11 (0 dependance externe)

                        if (scan.Words.Count > 0 && ocrCacheFile != null && string.IsNullOrEmpty(scan.ErrorMessage))
                        {
                            try
                            {
                                File.WriteAllText(ocrCacheFile, PhoenixConfig.SerializeOcrWords(scan.Words), Encoding.UTF8);
                            }
                            catch { }
                        }
                    }

                    if (ocrReq != _ocrRequestId) return;

                    if (!this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            if (ocrReq != _ocrRequestId) return;
                            _ocrScanning = false;
                            _ocrFallbackText = scan.FallbackPlainText ?? "";

                            if (scan.Words.Count > 0)
                            {
                                if (_canvas.Image == null) return;
                                float sx = (float)_canvas.Image.Width / imgW;
                                float sy = (float)_canvas.Image.Height / imgH;
                                foreach (OcrWord word in scan.Words)
                                    word.Bounds = ZoomCanvas.ScaleBounds(word.Bounds, sx, sy);
                                _canvas.SetOcrWords(scan.Words);
                                _ocrStatusHint = string.Format("Live Text : {0} mot(s)", scan.Words.Count);
                                UpdateActionButtons();
                                UpdateInfoBar();

                                if (chainTranslationAfter)
                                {
                                    RunTranslationWorkerFromCurrentWords();
                                }
                            }
                            else
                            {
                                if (!string.IsNullOrEmpty(_ocrFallbackText))
                                    _ocrStatusHint = "Texte PDF extrait (Clic droit > Copier tout)";
                                else if (scan.ErrorMessage == "NO_LANG_PACK")
                                    _ocrStatusHint = "Pack OCR Windows manquant (voir Systeme & A propos)";
                                else if (!string.IsNullOrEmpty(scan.ErrorMessage))
                                    _ocrStatusHint = "Erreur OCR : " + scan.ErrorMessage;
                                else
                                    _ocrStatusHint = "Aucun texte detecte";

                                UpdateActionButtons();
                                UpdateInfoBar();
                            }
                        }));
                    }
                }
                catch (Exception ex)
                {
                    PostToUi(() =>
                    {
                        if (ocrReq != _ocrRequestId) return;
                        _ocrScanning = false;
                        _ocrStatusHint = "Erreur OCR : " + ex.Message;
                        UpdateActionButtons();
                        UpdateInfoBar();
                    });
                }
                finally
                {
                    if (bmpCopy != null)
                    {
                        try { bmpCopy.Dispose(); } catch { }
                    }
                }
            });
        }

        private void SetInfoRightHints(string full, string medium, string compact)
        {
            _infoRightFull = full;
            _infoRightMedium = medium;
            _infoRightCompact = compact;
            ApplyResponsiveInfoRight();
        }

        private void UpdateInfoBar()
        {
            _infoLeft.ForeColor = AppBrand.TextSecondary;
            if (_showingFileFacts || _currentContentKind == PreviewContentKind.FileInfo)
            {
                _infoLeft.Text = "Informations du fichier  |  Entrée : ouvrir avec l’application associée";
                SetInfoRightHints(
                    "Espace : Fermer  |  Entrée : Ouvrir  |  Ctrl+C : Copier les infos",
                    "Espace : Fermer  |  Entrée : Ouvrir",
                    "Espace : Fermer");
                return;
            }
            if (_currentIsFolder || _currentContentKind == PreviewContentKind.Folder)
            {
                string statsPart = (_folderStats != null && _folderStats.Complete)
                    ? string.Format("  |  {0}{1}  |  {2} dossier(s), {3} fichier(s)",
                        QuickViewDocuments.FormatSize(_folderStats.TotalBytes),
                        _folderStats.Truncated ? "+" : "",
                        _folderStats.TotalSubfolders,
                        _folderStats.TotalFiles)
                    : "  |  Calcul taille...";
                _infoLeft.Text = "Dossier" + statsPart + "  |  Page " + _currentPage + "/" + _totalPages + "  |  Entrée : ouvrir";
                SetInfoRightHints(
                    _totalPages > 1
                        ? "Espace : Fermer  |  Ctrl+Molette : Pages  |  Double-clic : Ouvrir  |  Ctrl+C : Copier"
                        : "Espace : Fermer  |  Double-clic : Ouvrir  |  Ctrl+C : Copier",
                    "Espace : Fermer  |  Double-clic : Ouvrir",
                    "Espace : Fermer");
                return;
            }
            if (string.IsNullOrEmpty(_currentFile) || !File.Exists(_currentFile))
            {
                _infoLeft.Text = "";
                ApplyResponsiveInfoRight();
                return;
            }
            try
            {
                FileInfo fi = new FileInfo(_currentFile);
                string ext = fi.Extension.TrimStart('.').ToUpper();
                string sizeStr = PreviewCache.FormatBytes(fi.Length);
                string pgStr = (_totalPages > 1) ? string.Format("  |  Page {0}/{1}", _currentPage, _totalPages) : "";

                if (_currentContentKind == PreviewContentKind.Archive)
                {
                    _infoLeft.Text = string.Format("Archive{0}  |  {1}{2}  |  Entrée : ouvrir",
                        string.IsNullOrEmpty(ext) ? "" : " " + ext, sizeStr, pgStr);
                    SetInfoRightHints(
                        _totalPages > 1
                            ? "Espace : Fermer  |  Ctrl+Molette : Pages  |  Entrée : Ouvrir"
                            : "Espace : Fermer  |  Entrée : Ouvrir",
                        "Espace : Fermer  |  Entrée : Ouvrir",
                        "Espace : Fermer");
                    return;
                }

                SetInfoRightHints(
                    "Espace : Fermer  |  Ctrl+Molette : Pages  |  Y : Traduire  |  T : Texte  |  Ctrl+C : Copier",
                    "Espace : Fermer  |  Y : Traduire  |  T : Texte",
                    "Espace : Fermer");
                string dimStr = (_canvas.Image != null)
                    ? string.Format("  |  {0}×{1} px  |  {2}%", _canvas.Image.Width, _canvas.Image.Height, _canvas.DisplayZoomPercent)
                    : "";
                if (_currentContentKind == PreviewContentKind.Office || QuickViewDocuments.IsOfficeFile(_currentFile) || QuickViewDocuments.IsTextFile(_currentFile))
                    dimStr = "  |  Vue reconstituée  |  " + _canvas.DisplayZoomPercent + "%  |  Ctrl+C : copier le texte";
                else if (_currentContentKind == PreviewContentKind.Text)
                    dimStr = "  |  Aperçu texte  |  " + _canvas.DisplayZoomPercent + "%";
                string rotStr = (_rotationDeg != 0) ? string.Format("  |  {0}°", _rotationDeg) : "";
                string hdTag = _isUpgradingCrisp ? "  |  Affinage HD..." : (_isCrispUpgraded ? "  |  HD" : "");

                string ocrStr = "";
                if (_canvas.HasTextSelection)
                {
                    ocrStr = string.Format("  |  Selection : {0} mot(s)", _canvas.SelectedWordCount);
                    _infoLeft.ForeColor = AppBrand.Crimson;
                }
                else if (_canvas.ShowTranslatedOverlay)
                {
                    ocrStr = string.Format("  |  Traduction ({0})", (Program.Config.TranslateTarget ?? "fr").ToUpper());
                    _infoLeft.ForeColor = AppBrand.BlueTranslate;
                }
                else if (!string.IsNullOrEmpty(_ocrStatusHint))
                {
                    ocrStr = "  |  " + _ocrStatusHint;
                }

                _infoLeft.Text = string.Format("{0}  |  {1}{2}{3}{4}{5}{6}", ext, sizeStr, dimStr, rotStr, pgStr, hdTag, ocrStr);
            }
            catch { }
        }

        private void DisposeCurrentImage()
        {
            if (_canvas.Image != null)
            {
                Image old = _canvas.Image;
                _canvas.Image = null;
                old.Dispose();
            }
        }

        private void KillActiveProcess()
        {
            lock (_procLock)
            {
                if (_activeProcess != null)
                {
                    try { if (!_activeProcess.HasExited) _activeProcess.Kill(); } catch { }
                    _activeProcess = null;
                }
            }
        }

        private void KillActiveOcrProcess()
        {
            lock (_ocrProcLock)
            {
                if (_activeOcrProcess != null)
                {
                    try { if (!_activeOcrProcess.HasExited) _activeOcrProcess.Kill(); } catch { }
                    _activeOcrProcess = null;
                }
            }
        }

        private void PublishFolderFrame(Bitmap image, List<string> items, int pages,
            QuickViewDocuments.FolderStats stats, int statsReq, int viewReq)
        {
            if (image == null) return;
            if (IsDisposed || Disposing || !IsHandleCreated) { image.Dispose(); return; }
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (statsReq != _folderStatsReqId || viewReq != _requestId || IsDisposed)
                    {
                        image.Dispose();
                        return;
                    }
                    if (stats != null) _folderStats = stats;
                    _folderItems = items;
                    _totalPages = Math.Max(1, pages);
                    _pageControls.Visible = _totalPages > 1;
                    _pageLabel.Text = _currentPage + "/" + _totalPages;
                    _canvas.ReplaceImagePreservingView(image);
                    UpdateInfoBar();
                }));
            }
            catch (InvalidOperationException) { image.Dispose(); }
        }

        private void StartAsyncFolderStats(string folderPath, int pageNum, int boxPx)
        {
            int statsReq = Interlocked.Increment(ref _folderStatsReqId);
            int viewReq = _requestId;
            bool darkTheme = !AppBrand.IsLight;
            QuickViewDocuments.FolderStats existing = _folderStats;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Func<bool> cancelled = () => statsReq != _folderStatsReqId || viewReq != _requestId || IsDisposed;
                if (cancelled()) return;
                var statsTask = System.Threading.Tasks.Task.Factory.StartNew(() =>
                    existing != null && existing.Complete ? existing : QuickViewDocuments.ComputeFolderStats(folderPath, cancelled));
                QuickViewDocuments.FolderStats initialStats = null;
                try { if (statsTask.Wait(35) && statsTask.Result.Complete) initialStats = statsTask.Result; }
                catch { }
                int pages;
                List<string> items;
                Bitmap withThumbnails = QuickViewDocuments.Render(folderPath, pageNum, boxPx, initialStats, darkTheme, out pages, out items);
                if (cancelled()) { if (withThumbnails != null) withThumbnails.Dispose(); return; }
                PublishFolderFrame(withThumbnails, items, pages, initialStats, statsReq, viewReq);
                if (initialStats != null) return;
                QuickViewDocuments.FolderStats stats;
                try { stats = statsTask.Result; } catch { return; }
                if (cancelled() || !stats.Complete) return;
                Bitmap withStats = QuickViewDocuments.Render(folderPath, pageNum, boxPx, stats, darkTheme, out pages, out items);
                if (cancelled()) { if (withStats != null) withStats.Dispose(); return; }
                PublishFolderFrame(withStats, items, pages, stats, statsReq, viewReq);
            });
        }
        private void StartFileEnrichment(string path, int reqId, int boxPx, bool dark)
        {
            string executable = Application.ExecutablePath;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Bitmap enriched = UniversalFilePreview.TryShellEnrichment(executable, path, boxPx, dark,
                    () => reqId != _requestId || IsDisposed);
                if (enriched == null) return;
                if (reqId != _requestId || IsDisposed || Disposing || !IsHandleCreated)
                { enriched.Dispose(); return; }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (reqId != _requestId || IsDisposed) { enriched.Dispose(); return; }
                        _canvas.ReplaceImagePreservingView(enriched);
                        UpdateInfoBar();
                    }));
                }
                catch (InvalidOperationException) { enriched.Dispose(); }
            });
        }

        private void LoadPreviewImage(string path, int reqId, int boxPx, int jpgQ, int pageNum, bool useCache, int maxCacheMB, bool checkMultiPage, bool isCrispUpgrade)
        {
            Image loaded = null;
            bool handedOff = false;
            bool renderSlot = false;
            try
            {
                while (reqId == _requestId && !IsDisposed && !(renderSlot = _renderSlots.Wait(100))) { }
                if (!renderSlot) return;
                if (reqId != _requestId) return;
                string ext = Path.GetExtension(path).ToLowerInvariant();
                int detectedPages = _totalPages;

                bool isFolder = Directory.Exists(path);
                bool quickView = isFolder || QuickViewDocuments.IsOfficeFile(path) || QuickViewDocuments.IsTextFile(path);
                bool universal = !quickView && !Program.Config.IsPreviewFileExtensionEnabled(path);
                bool infoFallback = false;
                PreviewContentKind contentKind = PreviewContentKind.None;
                List<string> folderItems = null;
                bool darkTheme = !AppBrand.IsLight;

                if (isFolder)
                {
                    contentKind = PreviewContentKind.Folder;
                    loaded = QuickViewDocuments.RenderFolderFast(path, pageNum, boxPx, _folderStats, darkTheme, out detectedPages, out folderItems);
                }
                else if (universal)
                {
                    loaded = UniversalFilePreview.TryRenderLocal(path, pageNum, boxPx, darkTheme, out detectedPages, out contentKind);
                    if (loaded == null)
                    {
                        infoFallback = true;
                        contentKind = PreviewContentKind.FileInfo;
                        loaded = UniversalFilePreview.RenderFacts(path, boxPx, darkTheme, null, null);
                    }
                }
                else if (quickView)
                {
                    contentKind = QuickViewDocuments.IsOfficeFile(path) ? PreviewContentKind.Office : PreviewContentKind.Text;
                    if (pageNum == 1) loaded = TryTakePrefetched(path, boxPx, 1);
                    if (loaded == null)
                        loaded = QuickViewDocuments.Render(path, pageNum, boxPx, null, darkTheme, out detectedPages, out folderItems);
                    else
                    {
                        using (Bitmap countOnly = QuickViewDocuments.Render(path, pageNum, 640, null, darkTheme, out detectedPages, out folderItems)) { }
                    }
                }
                else
                {
                    contentKind = PhoenixConfig.IsRasterPreviewFormat(path) ? PreviewContentKind.Image : PreviewContentKind.Document;
                    if (checkMultiPage && (ext == ".pdf" || ext == ".ai"))
                    {
                        detectedPages = PhoenixConfig.GetPdfPageCount(path);
                    }

                    if (reqId != _requestId) return;

                    // 0. Cache RAM instantane (prechargement <- / ->)
                    if (!isCrispUpgrade && pageNum == 1)
                        loaded = TryTakePrefetched(path, boxPx, 1);

                    // 1. Images classiques natives (JPG, PNG, BMP, GIF, TIFF avec EXIF)
                    if (loaded == null)
                        loaded = PhoenixConfig.TryLoadRasterPreview(path, boxPx);

                    // 2. Lecture depuis le cache disque pour les formats rendus (.pdf, .ai, .psd, .svg, .eps)
                    string cached = null;
                    if (loaded == null && useCache && ext != ".dn")
                    {
                        try { cached = PreviewCache.GetCachePath(path, boxPx, jpgQ, pageNum); }
                        catch { }
                        if (cached != null && File.Exists(cached))
                        {
                            try
                            {
                                using (var fsCache = new FileStream(cached, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                                using (var imgCache = Image.FromStream(fsCache, false, false))
                                    loaded = new Bitmap(imgCache);
                            }
                            catch { }
                        }
                    }

                    if (reqId != _requestId) return;

                    // 3. Rendu 100% autonome en memoire (Windows.Data.Pdf, decodeur C# PSD, SVG, Dimension .dn, EPS)
                    if (loaded == null)
                    {
                        loaded = PhoenixConfig.RenderAnyDocumentAutonomous(path, pageNum, boxPx, false, 12000, true);

                        if (reqId != _requestId) return;
                        if (loaded != null && cached != null)
                        {
                            string staging = cached + "." + Guid.NewGuid().ToString("N") + ".tmp";
                            try
                            {
                                PreviewCache.SaveJpeg(loaded, staging, jpgQ);
                                if (File.Exists(cached)) File.Replace(staging, cached, null);
                                else File.Move(staging, cached);
                                PreviewCache.TrimIfNeeded(maxCacheMB);
                            }
                            catch { }
                            finally { try { if (File.Exists(staging)) File.Delete(staging); } catch { } }
                        }
                    }


                }

                if (!isFolder && !isCrispUpgrade && loaded == null)
                {
                    infoFallback = true;
                    contentKind = PreviewContentKind.FileInfo;
                    loaded = UniversalFilePreview.RenderFacts(path, boxPx, darkTheme, null, null);
                }
                if (reqId != _requestId)
                {
                    return;
                }

                if (!this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        if (reqId != _requestId)
                        {
                            if (loaded != null) loaded.Dispose();
                            return;
                        }

                        _isUpgradingCrisp = false;

                        _folderItems = folderItems;
                        _currentIsFolder = isFolder;
                        _showingFileFacts = infoFallback;
                        _currentContentKind = contentKind;
                        _canvas.ZoomEnabled = CanZoomCurrent;
                        if (!CanLiveTextCurrent) _canvas.TextSelectMode = false;
                        UpdateActionButtons();
                        if (checkMultiPage || quickView || universal)
                        {
                            _totalPages = Math.Max(1, detectedPages);
                            _pageControls.Visible = (_totalPages > 1);
                            _pageLabel.Text = _currentPage + "/" + _totalPages;
                        }

                        if (loaded != null)
                        {
                            if (isCrispUpgrade && _canvas.Image != null)
                            {
                                _isCrispUpgraded = true;
                                if (_rotationDeg == 90) loaded.RotateFlip(RotateFlipType.Rotate90FlipNone);
                                else if (_rotationDeg == 180) loaded.RotateFlip(RotateFlipType.Rotate180FlipNone);
                                else if (_rotationDeg == 270) loaded.RotateFlip(RotateFlipType.Rotate270FlipNone);
                                _canvas.ReplaceImagePreservingView(loaded);
                            }
                            else
                            {
                                DisposeCurrentImage();
                                _canvas.Image = loaded;
                                _statusLabel.Visible = false;
                                _canvas.Visible = true;

                                if (PreviewCapabilities.SupportsAutoOcr(contentKind) && Program.Config.EnableLiveText)
                                {
                                    bool restored = false;
                                    if (useCache)
                                    {
                                        try
                                        {
                                            string ocrCacheFile = PreviewCache.GetOcrCachePath(path, pageNum, 0, Program.Config.OcrLanguage, loaded.Width, loaded.Height);
                                            if (File.Exists(ocrCacheFile))
                                            {
                                                string cachedRaw = File.ReadAllText(ocrCacheFile, Encoding.UTF8);
                                                List<OcrWord> cachedWords = PhoenixConfig.ParseOcrWordsFromText(cachedRaw, 1.0f);
                                                if (cachedWords.Count > 0)
                                                {
                                                    _canvas.SetOcrWords(cachedWords);
                                                    _ocrStatusHint = string.Format("Live Text : {0} mot(s)", cachedWords.Count);
                                                    UpdateActionButtons();
                                                    restored = true;
                                                }
                                            }
                                        }
                                        catch { }
                                    }
                                    if (!restored && Program.Config.AutoDetectText)
                                    {
                                        StartOcrScanForCurrentImage(false);
                                    }
                                }
                            }
                            UpdateInfoBar();
                            if (isFolder)
                            {
                                StartAsyncFolderStats(path, pageNum, boxPx);
                            }
                            else if (infoFallback && !isCrispUpgrade)
                            {
                                StartFileEnrichment(path, reqId, boxPx, darkTheme);
                            }
                            else if (!isCrispUpgrade && !isFolder)
                            {
                                PrefetchAdjacentSiblings(boxPx);
                            }
                        }
                        else if (!isCrispUpgrade)
                        {
                            if (quickView)
                                _statusLabel.Text = "Impossible de lire cet aperçu. Vérifiez que le fichier ou dossier est accessible.";
                            else if (ext == ".dn")
                                _statusLabel.Text = "Aucun apercu trouve dans ce fichier Adobe Dimension (.dn).";
                            else if (ext == ".ai")
                                _statusLabel.Text = NativeWindowsPdfEngine.HasPdfContent(path)
                                    ? "Le rendu du PDF intégré à ce fichier Illustrator a échoué.\nVérifiez le fichier ou réenregistrez-le depuis Illustrator."
                                    : "Ce fichier Illustrator ne contient pas d’aperçu PDF lisible.\nRéenregistrez-le avec l’option « Créer un fichier compatible PDF ».";
                            else if (ext == ".pdf")
                                _statusLabel.Text = "Impossible de rendre ce PDF.\nLe fichier peut être protégé, incomplet ou illisible par Windows.";
                            else if (ext == ".webp")
                                _statusLabel.Text = "Impossible de lire ce WebP.\nVérifiez le fichier et la disponibilité du codec WebP dans Windows.";
                            else
                                _statusLabel.Text = "Impossible de lire ce fichier " + ext + ".\nVérifiez son format et son accessibilité.";
                        }
                        else
                        {
                            UpdateInfoBar();
                        }
                    }));
                    handedOff = true;
                }
            }
            catch (Exception ex)
            {
                PhoenixConfig.LogCrash("PreviewLoad", ex);
                if (!isCrispUpgrade && reqId == _requestId && !IsDisposed && !Directory.Exists(path))
                {
                    Bitmap facts = UniversalFilePreview.RenderFacts(path, boxPx, !AppBrand.IsLight, null, null);
                    if (facts != null && IsHandleCreated && !Disposing)
                    {
                        try
                        {
                            BeginInvoke(new Action(() =>
                            {
                                if (reqId != _requestId || IsDisposed) { facts.Dispose(); return; }
                                DisposeCurrentImage();
                                _currentContentKind = PreviewContentKind.FileInfo;
                                _canvas.ZoomEnabled = false;
                                _canvas.TextSelectMode = false;
                                _canvas.Image = facts;
                                _showingFileFacts = true;
                                _statusLabel.Visible = false;
                                _canvas.Visible = true;
                                UpdateActionButtons();
                                UpdateInfoBar();
                                StartFileEnrichment(path, reqId, boxPx, !AppBrand.IsLight);
                            }));
                        }
                        catch (InvalidOperationException) { facts.Dispose(); }
                        return;
                    }
                    if (facts != null) facts.Dispose();
                }
                if (reqId == _requestId && !this.IsDisposed)
                {
                    PostToUi(() =>
                    {
                        if (reqId != _requestId) return;
                        _isUpgradingCrisp = false;
                        if (!isCrispUpgrade)
                            _statusLabel.Text = "Erreur de rendu : " + ex.Message;
                        else
                            UpdateInfoBar();
                    });
                }
            }
            finally
            {
                if (!handedOff && loaded != null) loaded.Dispose();
                if (renderSlot) _renderSlots.Release();
            }
        }
    }

    // ---------------------------------------------------------
    // Panneau de Controle Coherent v5.0 (4 Onglets, Theme Obsidian Sombre/Clair, Credits dans A propos uniquement)
    // ---------------------------------------------------------
    public class SettingsForm : Form
    {
        private Panel _outerBorder;
        private Panel _root;
        private Panel _sidebar;
        private Panel _rightArea;
        private Panel _topBar;
        private Panel _footer;
        private Panel _pageHost;

        private PictureBox _sideLogo;
        private Label _brandVer;
        private PhoenixButton _btnReset;
        private PhoenixButton _btnSave;

        private SidebarNavItem _navDash;
        private SidebarNavItem _navFormats;
        private SidebarNavItem _navViewer;
        private SidebarNavItem _navSystemAbout;

        private Panel _pageDash;
        private Panel _pageFormats;
        private Panel _pageViewer;
        private Panel _pageSystemAbout;

        private Label _brandTitle;
        private Label _topHint;
        private Button _btnMin;
        private Button _btnClose;

        private Label _sideStatusPill;
        private Label _kpiSpaceVal;
        private Label _kpiThumbsVal;
        private Label _kpiCacheVal;
        private Label _kpiEnginesVal;
        private Label _toastLabel;

        private PhoenixToggle _tgThumbs;
        private PhoenixToggle _tgAI;
        private PhoenixToggle _tgPSD;
        private PhoenixToggle _tgPDF;
        private PhoenixToggle _tgDimension;
        private PhoenixToggle _tgWord;
        private PhoenixToggle _tgImages;
        private PhoenixDropdown _ddThumbBox;
        private PhoenixDropdown _ddMaxFileMB;
        private PhoenixDropdown _ddConcurrent;

        private PhoenixToggle _tgSpacebar;
        private PhoenixToggle _tgCrispZoom;
        private PhoenixToggle _tgFadeIn;
        private PhoenixToggle _tgLiveText;
        private PhoenixToggle _tgAutoOcr;
        private PhoenixToggle _tgTopMost;
        private PhoenixToggle _tgKeyNav;
        private PhoenixToggle _tgCloseBlur;
        private PhoenixToggle _tgRememberSize;
        private PhoenixDropdown _ddThemeMode;
        private PhoenixDropdown _ddOcrLang;
        private PhoenixDropdown _ddTranslateTarget;
        private PhoenixDropdown _ddPreviewBox;
        private PhoenixDropdown _ddJpegQ;
        private PhoenixDropdown _ddBgMode;

        private PhoenixToggle _tgStartup;
        private PhoenixToggle _tgSilentStart;
        private PhoenixToggle _tgCache;
        private PhoenixDropdown _ddCacheMaxMB;
        private TextBox _txtDiag;
        private Label _lblVersionStatus;

        private int _activeTabIdx = 0;
        private bool _allowClose = false;
        private int _lastBuiltCardWidth = -1;
        private bool _isRebuildingPages = false;

        private const int WM_NCHITTEST = 0x84;
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        private sealed class SettingsUiSnapshot
        {
            public bool Spacebar, Thumbs, Startup, SilentStart, AI, PSD, PDF, Dimension, Word, Images;
            public bool CrispZoom, FadeIn, LiveText, AutoOcr, TopMost, KeyNav, CloseBlur, RememberSize, Cache;
            public int ThemeMode, OcrLang, TranslateTarget, PreviewBox, JpegQ, BgMode, ThumbBox, MaxFileMB, Concurrent, CacheMaxMB;
        }

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        public SettingsForm()
        {
            this.DoubleBuffered = true;
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            Rectangle initialWa = AdaptiveWindowLayout.GetWorkingAreaOrFallback(
                AdaptiveWindowLayout.ResolveScreenForHandleOrCursor(IntPtr.Zero));
            this.MinimumSize = AdaptiveWindowLayout.ComputeSettingsMinimumSize(initialWa);
            this.Bounds = AdaptiveWindowLayout.ComputeAdaptiveSettingsBounds(initialWa);
            this.BackColor = AppBrand.BgWindow;
            this.Icon = AppBrand.GetAppIcon();
            this.Text = "Phoenix Vision — Parametres";

            _outerBorder = new Panel { Dock = DockStyle.Fill, BackColor = AppBrand.BorderHairline, Padding = new Padding(1) };
            _root = new Panel { Dock = DockStyle.Fill, BackColor = AppBrand.BgWindow };
            _outerBorder.Controls.Add(_root);
            this.Controls.Add(_outerBorder);

            BuildLayout();
            this.HandleCreated += (s, e) => AppBrand.ApplyModernWindowChrome(this.Handle);

            ApplyResponsiveLayout(true, false);
            ReloadFromConfig();
            SwitchTab(0);
        }

        public void AdaptToActiveScreen()
        {
            if (IsDisposed) return;
            Screen scr = AdaptiveWindowLayout.ResolveScreenForHandleOrCursor(IntPtr.Zero);
            Rectangle wa = AdaptiveWindowLayout.GetWorkingAreaOrFallback(scr);
            this.MinimumSize = AdaptiveWindowLayout.ComputeSettingsMinimumSize(wa);
            this.Bounds = AdaptiveWindowLayout.ComputeAdaptiveSettingsBounds(wa);
            ApplyResponsiveLayout(false, true);
        }

        public void HandleDisplaySettingsChanged()
        {
            if (IsDisposed) return;
            Screen scr = this.Visible ? Screen.FromControl(this) : AdaptiveWindowLayout.ResolveScreenForHandleOrCursor(IntPtr.Zero);
            Rectangle wa = AdaptiveWindowLayout.GetWorkingAreaOrFallback(scr);
            this.MinimumSize = AdaptiveWindowLayout.ComputeSettingsMinimumSize(wa);
            if (this.Visible)
            {
                Rectangle maxBox = AdaptiveWindowLayout.ComputeAdaptiveSettingsBounds(wa);
                Size maxSize = new Size(Math.Max(maxBox.Width, wa.Width - 20), Math.Max(maxBox.Height, wa.Height - 20));
                this.Bounds = AdaptiveWindowLayout.ClampBoundsToWorkingArea(this.Bounds, wa, this.MinimumSize, maxSize);
            }
            else
            {
                this.Bounds = AdaptiveWindowLayout.ComputeAdaptiveSettingsBounds(wa);
            }
            ApplyResponsiveLayout(false, true);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            ApplyResponsiveLayout(false, true);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && this.WindowState == FormWindowState.Normal)
            {
                int lp = m.LParam.ToInt32();
                int screenX = (short)(lp & 0xffff);
                int screenY = (short)((lp >> 16) & 0xffff);
                Point pos = this.PointToClient(new Point(screenX, screenY));
                int w = this.ClientSize.Width;
                int h = this.ClientSize.Height;

                if (pos.X >= w - 18 && pos.Y >= h - 18)
                {
                    m.Result = (IntPtr)HTBOTTOMRIGHT;
                    return;
                }
                if (pos.X <= 6 && pos.Y >= h - 12)
                {
                    m.Result = (IntPtr)HTBOTTOMLEFT;
                    return;
                }
                if (pos.Y >= h - 6)
                {
                    m.Result = (IntPtr)HTBOTTOM;
                    return;
                }
                if (pos.X <= 6)
                {
                    m.Result = (IntPtr)HTLEFT;
                    return;
                }
                if (pos.X >= w - 6 && pos.Y > (_topBar != null ? _topBar.Height : 42))
                {
                    m.Result = (IntPtr)HTRIGHT;
                    return;
                }
            }
            base.WndProc(ref m);
        }

        private SettingsUiSnapshot CaptureUiSnapshot()
        {
            if (_tgSpacebar == null || _ddThemeMode == null) return null;
            SettingsUiSnapshot s = new SettingsUiSnapshot();
            s.Spacebar = _tgSpacebar.Checked;
            s.Thumbs = _tgThumbs.Checked;
            s.Startup = _tgStartup.Checked;
            s.SilentStart = _tgSilentStart.Checked;
            s.AI = _tgAI.Checked;
            s.PSD = _tgPSD.Checked;
            s.PDF = _tgPDF.Checked;
            s.Dimension = _tgDimension.Checked;
            s.Word = _tgWord.Checked;
            s.Images = _tgImages.Checked;
            s.CrispZoom = _tgCrispZoom.Checked;
            s.FadeIn = _tgFadeIn.Checked;
            s.LiveText = _tgLiveText.Checked;
            s.AutoOcr = _tgAutoOcr.Checked;
            s.TopMost = _tgTopMost.Checked;
            s.KeyNav = _tgKeyNav.Checked;
            s.CloseBlur = _tgCloseBlur.Checked;
            s.RememberSize = _tgRememberSize.Checked;
            s.Cache = _tgCache.Checked;

            s.ThemeMode = _ddThemeMode.SelectedIndex;
            s.OcrLang = _ddOcrLang.SelectedIndex;
            s.TranslateTarget = _ddTranslateTarget.SelectedIndex;
            s.PreviewBox = _ddPreviewBox.SelectedIndex;
            s.JpegQ = _ddJpegQ.SelectedIndex;
            s.BgMode = _ddBgMode.SelectedIndex;
            s.ThumbBox = _ddThumbBox.SelectedIndex;
            s.MaxFileMB = _ddMaxFileMB.SelectedIndex;
            s.Concurrent = _ddConcurrent.SelectedIndex;
            s.CacheMaxMB = _ddCacheMaxMB.SelectedIndex;
            return s;
        }

        private void ApplyUiSnapshot(SettingsUiSnapshot s)
        {
            if (s == null || _tgSpacebar == null) return;
            _tgSpacebar.Checked = s.Spacebar;
            _tgThumbs.Checked = s.Thumbs;
            _tgStartup.Checked = s.Startup;
            _tgSilentStart.Checked = s.SilentStart;
            _tgAI.Checked = s.AI;
            _tgPSD.Checked = s.PSD;
            _tgPDF.Checked = s.PDF;
            _tgDimension.Checked = s.Dimension;
            _tgWord.Checked = s.Word;
            _tgImages.Checked = s.Images;
            _tgCrispZoom.Checked = s.CrispZoom;
            _tgFadeIn.Checked = s.FadeIn;
            _tgLiveText.Checked = s.LiveText;
            _tgAutoOcr.Checked = s.AutoOcr;
            _tgTopMost.Checked = s.TopMost;
            _tgKeyNav.Checked = s.KeyNav;
            _tgCloseBlur.Checked = s.CloseBlur;
            _tgRememberSize.Checked = s.RememberSize;
            _tgCache.Checked = s.Cache;

            _ddThemeMode.SelectedIndex = s.ThemeMode;
            _ddOcrLang.SelectedIndex = s.OcrLang;
            _ddTranslateTarget.SelectedIndex = s.TranslateTarget;
            _ddPreviewBox.SelectedIndex = s.PreviewBox;
            _ddJpegQ.SelectedIndex = s.JpegQ;
            _ddBgMode.SelectedIndex = s.BgMode;
            _ddThumbBox.SelectedIndex = s.ThumbBox;
            _ddMaxFileMB.SelectedIndex = s.MaxFileMB;
            _ddConcurrent.SelectedIndex = s.Concurrent;
            _ddCacheMaxMB.SelectedIndex = s.CacheMaxMB;
            RefreshDashboardStats();
        }

        private void GetPageMetrics(out int padX, out int cardW)
        {
            int hostW = (_pageHost != null && _pageHost.ClientSize.Width > 0)
                ? _pageHost.ClientSize.Width
                : Math.Max(460, this.ClientSize.Width - (_sidebar != null ? _sidebar.Width : 216) - 2);
            int hostH = (_pageHost != null && _pageHost.ClientSize.Height > 0)
                ? _pageHost.ClientSize.Height
                : Math.Max(320, this.ClientSize.Height - 104);
            bool likelyScrolls = (hostH < 540);
            int scrollReserve = likelyScrolls ? (SystemInformation.VerticalScrollBarWidth + 4) : 0;
            padX = (hostW >= 620) ? 22 : 14;
            cardW = Math.Max(410, Math.Min(680, hostW - padX * 2 - scrollReserve));
        }

        private void ApplyResponsiveLayout(bool forceRebuildPages, bool preserveState)
        {
            if (_sidebar == null || _footer == null || _pageHost == null || _isRebuildingPages) return;

            int w = this.ClientSize.Width;
            int h = this.ClientSize.Height;
            bool compactH = (h < 520);
            int sidebarW = (w >= 850) ? 216 : ((w >= 720) ? 186 : 162);

            _sidebar.SuspendLayout();
            _sidebar.Width = sidebarW;
            int logoSz = (compactH || sidebarW < 190) ? 44 : 56;
            int logoY = compactH ? 14 : 22;
            _sideLogo.Size = new Size(logoSz, logoSz);
            _sideLogo.Location = new Point((sidebarW - logoSz) / 2, logoY);

            int titleY = logoY + logoSz + (compactH ? 6 : 8);
            _brandTitle.Location = new Point(6, titleY);
            _brandTitle.Size = new Size(sidebarW - 12, 22);
            _brandVer.Location = new Point(6, titleY + 22);
            _brandVer.Size = new Size(sidebarW - 12, 16);

            int pillW = Math.Min(120, sidebarW - 24);
            int pillY = titleY + 44;
            _sideStatusPill.Location = new Point((sidebarW - pillW) / 2, pillY);
            _sideStatusPill.Size = new Size(pillW, 24);

            int navY = pillY + (compactH ? 34 : 46);
            int navH = compactH ? 40 : 46;
            int navStep = compactH ? 44 : 52;
            int navX = (sidebarW < 190) ? 8 : 12;
            int navW = sidebarW - navX * 2;
            SidebarNavItem[] navs = new SidebarNavItem[] { _navDash, _navFormats, _navViewer, _navSystemAbout };
            for (int i = 0; i < navs.Length; i++)
            {
                navs[i].Location = new Point(navX, navY + i * navStep);
                navs[i].Size = new Size(navW, navH);
            }
            _sidebar.ResumeLayout(true);

            _topBar.Height = compactH ? 36 : 42;
            _footer.Height = compactH ? 52 : 60;
            LayoutFooterControls();

            int padX, cardW;
            GetPageMetrics(out padX, out cardW);
            if (forceRebuildPages || Math.Abs(cardW - _lastBuiltCardWidth) >= 12)
            {
                _isRebuildingPages = true;
                try
                {
                    SettingsUiSnapshot snap = preserveState ? CaptureUiSnapshot() : null;
                    RebuildAllPages();
                    if (snap != null) ApplyUiSnapshot(snap);
                    SwitchTab(_activeTabIdx);
                }
                finally
                {
                    _isRebuildingPages = false;
                }
            }
            _footer.Invalidate();
        }

        private void LayoutFooterControls()
        {
            if (_footer == null || _btnSave == null || _btnReset == null || _toastLabel == null) return;
            int fw = _footer.ClientSize.Width;
            int fh = _footer.ClientSize.Height;
            bool compactFooter = (fw < 540);
            int btnH = (fh < 54) ? 32 : 36;
            int btnY = (fh - btnH) / 2;

            _btnSave.Text = compactFooter ? "ENREGISTRER" : "ENREGISTRER & APPLIQUER";
            _btnSave.Size = new Size(compactFooter ? 118 : 162, btnH);
            _btnReset.Size = new Size(compactFooter ? 92 : 106, btnH);

            int rightPad = 20;
            _btnSave.Location = new Point(Math.Max(8, fw - _btnSave.Width - rightPad), btnY);
            _btnReset.Location = new Point(Math.Max(8, _btnSave.Left - _btnReset.Width - 8), btnY);

            int toastW = _btnReset.Left - 26;
            _toastLabel.Location = new Point(16, (fh - 20) / 2);
            _toastLabel.Size = new Size(Math.Max(0, toastW), 20);
            _toastLabel.Visible = (toastW >= 80);
        }

        private void BuildLayout()
        {
            // --- SIDEBAR GAUCHE EPUREE ---
            _sidebar = new Panel { Dock = DockStyle.Left, Width = 216, BackColor = AppBrand.BgSidebar, AutoScroll = true };
            _sidebar.MouseDown += DragWindow;
            _sidebar.Paint += (s, e) =>
            {
                using (Pen penSide = new Pen(AppBrand.BorderHairline, 1))
                    e.Graphics.DrawLine(penSide, _sidebar.Width - 1, 0, _sidebar.Width - 1, _sidebar.Height);
            };

            _sideLogo = new PictureBox
            {
                Image = AppBrand.GetLogoImage(),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(56, 56),
                Location = new Point(80, 22),
                BackColor = Color.Transparent
            };
            _sideLogo.MouseDown += DragWindow;

            _brandTitle = new Label
            {
                Text = "PHOENIX VISION",
                ForeColor = AppBrand.TextPrimary,
                Font = new Font("Segoe UI", 11.2f, FontStyle.Bold),
                Location = new Point(10, 86),
                Size = new Size(196, 24),
                TextAlign = ContentAlignment.MiddleCenter
            };
            _brandTitle.MouseDown += DragWindow;

            _brandVer = new Label
            {
                Text = "VERSION " + AppBrand.Version,
                ForeColor = AppBrand.Crimson,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Location = new Point(10, 110),
                Size = new Size(196, 16),
                TextAlign = ContentAlignment.MiddleCenter
            };
            _brandVer.MouseDown += DragWindow;

            _sideStatusPill = new Label
            {
                Text = "●  ACTIF",
                ForeColor = Color.White,
                BackColor = Color.FromArgb(24, 96, 56),
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Location = new Point(48, 136),
                Size = new Size(120, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand
            };
            _sideStatusPill.Click += (s, e) => Program.ToggleSpacebarQuick();

            _navDash = new SidebarNavItem("Tableau de bord", "Statut & actions rapides");
            _navDash.Location = new Point(12, 186);
            _navDash.Click += (s, e) => SwitchTab(0);

            _navFormats = new SidebarNavItem("Formats & Vignettes", "AI, PSD, PDF, Dimension");
            _navFormats.Location = new Point(12, 238);
            _navFormats.Click += (s, e) => SwitchTab(1);

            _navViewer = new SidebarNavItem("Apercu & Traduction", "Theme, OCR Arabe & JPEG");
            _navViewer.Location = new Point(12, 290);
            _navViewer.Click += (s, e) => SwitchTab(2);

            _navSystemAbout = new SidebarNavItem("Systeme & A propos", "Cache, diagnostic & credits");
            _navSystemAbout.Location = new Point(12, 342);
            _navSystemAbout.Click += (s, e) => SwitchTab(3);

            _sidebar.Controls.Add(_sideLogo);
            _sidebar.Controls.Add(_brandTitle);
            _sidebar.Controls.Add(_brandVer);
            _sidebar.Controls.Add(_sideStatusPill);
            _sidebar.Controls.Add(_navDash);
            _sidebar.Controls.Add(_navFormats);
            _sidebar.Controls.Add(_navViewer);
            _sidebar.Controls.Add(_navSystemAbout);

            // --- ZONE DROITE ---
            _rightArea = new Panel { Dock = DockStyle.Fill, BackColor = AppBrand.BgWindow };

            _topBar = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = AppBrand.BgHeader };
            _topBar.MouseDown += DragWindow;

            _topHint = new Label
            {
                Text = "  Panneau de Controle",
                ForeColor = AppBrand.TextMuted,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _topHint.MouseDown += DragWindow;

            _btnMin = new Button
            {
                Text = "—",
                Dock = DockStyle.Right,
                Width = 40,
                FlatStyle = FlatStyle.Flat,
                ForeColor = AppBrand.TextSecondary,
                BackColor = AppBrand.BgHeader,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnMin.FlatAppearance.BorderSize = 0;
            _btnMin.FlatAppearance.MouseOverBackColor = AppBrand.BgHover;
            _btnMin.Click += (s, e) => this.WindowState = FormWindowState.Minimized;

            _btnClose = new Button
            {
                Text = "✕",
                Dock = DockStyle.Right,
                Width = 42,
                FlatStyle = FlatStyle.Flat,
                ForeColor = AppBrand.Crimson,
                BackColor = AppBrand.BgHeader,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnClose.FlatAppearance.BorderSize = 0;
            _btnClose.FlatAppearance.MouseOverBackColor = AppBrand.CrimsonTint;
            _btnClose.Click += (s, e) => this.Hide();

            _topBar.Controls.Add(_topHint);
            _topBar.Controls.Add(_btnMin);
            _topBar.Controls.Add(_btnClose);

            Panel accentStrip = new Panel { Dock = DockStyle.Top, Height = 2, BackColor = AppBrand.Crimson };

            _footer = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = AppBrand.BgHeader };
            _footer.Resize += (s, e) => LayoutFooterControls();
            _footer.MouseMove += (s, e) =>
            {
                bool inGrip = e.X >= _footer.Width - 18 && e.Y >= _footer.Height - 18;
                _footer.Cursor = inGrip ? Cursors.SizeNWSE : Cursors.Default;
            };
            _footer.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left && e.X >= _footer.Width - 18 && e.Y >= _footer.Height - 18)
                {
                    ReleaseCapture();
                    SendMessage(this.Handle, WM_NCLBUTTONDOWN, HTBOTTOMRIGHT, 0);
                }
            };
            _footer.Paint += (s, e) =>
            {
                using (Pen penFoot = new Pen(AppBrand.BorderHairline, 1))
                    e.Graphics.DrawLine(penFoot, 0, 0, _footer.Width, 0);

                using (Pen penGrip = new Pen(AppBrand.TextMuted, 1.3f))
                {
                    int w = _footer.Width;
                    int h = _footer.Height;
                    e.Graphics.DrawLine(penGrip, w - 12, h - 3, w - 3, h - 12);
                    e.Graphics.DrawLine(penGrip, w - 8, h - 3, w - 3, h - 8);
                }
            };

            _toastLabel = new Label
            {
                Text = "Pret — Selectionnez un fichier et appuyez sur ESPACE.",
                ForeColor = AppBrand.TextMuted,
                Font = new Font("Segoe UI", 8.3f, FontStyle.Regular),
                Location = new Point(16, 20),
                Size = new Size(340, 20),
                AutoEllipsis = true
            };

            _btnReset = new PhoenixButton
            {
                Text = "Reinitialiser",
                Location = new Point(388, 12),
                Size = new Size(106, 36),
                IsPrimary = false
            };
            _btnReset.Click += (s, e) =>
            {
                Program.Config = new PhoenixConfig();
                Program.Config.Save(Application.ExecutablePath);
                Program.ResetPreviewWindowSize();
                Program.ApplyThemeEverywhere();
                ReloadFromConfig();
                ShowToast("Parametres par defaut restaures.", AppBrand.AmberWarn);
            };

            _btnSave = new PhoenixButton
            {
                Text = "ENREGISTRER & APPLIQUER",
                Location = new Point(504, 12),
                Size = new Size(162, 36),
                IsPrimary = true
            };
            _btnSave.Font = new Font("Segoe UI", 8.4f, FontStyle.Bold);
            _btnSave.Click += (s, e) => SaveCurrentSettings(true);

            _footer.Controls.Add(_toastLabel);
            _footer.Controls.Add(_btnReset);
            _footer.Controls.Add(_btnSave);

            _pageHost = new Panel { Dock = DockStyle.Fill, BackColor = AppBrand.BgWindow };

            _rightArea.Controls.Add(_pageHost);
            _rightArea.Controls.Add(accentStrip);
            _rightArea.Controls.Add(_topBar);
            _rightArea.Controls.Add(_footer);

            _root.Controls.Add(_rightArea);
            _root.Controls.Add(_sidebar);
        }

        private Panel CreateScrollablePage()
        {
            return new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = AppBrand.BgWindow,
                AutoScroll = true,
                AutoScrollMargin = new Size(0, 14)
            };
        }

        private void RebuildAllPages()
        {
            int padX, cardW;
            GetPageMetrics(out padX, out cardW);
            _lastBuiltCardWidth = cardW;

            Control[] oldPages = new Control[_pageHost.Controls.Count];
            _pageHost.Controls.CopyTo(oldPages, 0);

            _pageHost.SuspendLayout();
            _pageHost.Controls.Clear();
            for (int i = 0; i < oldPages.Length; i++)
            {
                try { oldPages[i].Dispose(); } catch { }
            }
            _pageDash = BuildDashboardPage(padX, cardW);
            _pageFormats = BuildFormatsPage(padX, cardW);
            _pageViewer = BuildViewerPage(padX, cardW);
            _pageSystemAbout = BuildSystemAndAboutPage(padX, cardW);

            _pageHost.Controls.Add(_pageDash);
            _pageHost.Controls.Add(_pageFormats);
            _pageHost.Controls.Add(_pageViewer);
            _pageHost.Controls.Add(_pageSystemAbout);
            _pageHost.ResumeLayout(true);
        }

        public void ApplyTheme()
        {
            this.BackColor = AppBrand.BgWindow;
            _outerBorder.BackColor = AppBrand.BorderHairline;
            _root.BackColor = AppBrand.BgWindow;
            _sidebar.BackColor = AppBrand.BgSidebar;
            _rightArea.BackColor = AppBrand.BgWindow;
            _topBar.BackColor = AppBrand.BgHeader;
            _footer.BackColor = AppBrand.BgHeader;
            _pageHost.BackColor = AppBrand.BgWindow;

            _brandTitle.ForeColor = AppBrand.TextPrimary;
            _topHint.ForeColor = AppBrand.TextMuted;
            _toastLabel.ForeColor = AppBrand.TextMuted;

            _btnMin.BackColor = AppBrand.BgHeader;
            _btnMin.ForeColor = AppBrand.TextSecondary;
            _btnMin.FlatAppearance.MouseOverBackColor = AppBrand.BgHover;
            _btnClose.BackColor = AppBrand.BgHeader;
            _btnClose.FlatAppearance.MouseOverBackColor = AppBrand.CrimsonTint;

            RebuildAllPages();
            ReloadFromConfig();
            SwitchTab(_activeTabIdx);

            if (this.IsHandleCreated) AppBrand.ApplyModernWindowChrome(this.Handle);
            this.Invalidate(true);
        }

        private Panel BuildDashboardPage(int padX, int cardW)
        {
            Panel page = CreateScrollablePage();
            AddPageHeader(page, "Tableau de bord", "Apercu instantane, OCR Arabe/Multilingue, traduction sur image/PDF et vignettes.", padX, cardW);

            int gap = 14;
            int kpiW = (cardW - gap) / 2;
            int col2X = padX + kpiW + gap;
            _kpiSpaceVal = CreateKpiCard(page, "APERCU ESPACE", "ACTIF", padX, 72, kpiW, 88);
            _kpiThumbsVal = CreateKpiCard(page, "VIGNETTES EXPLORATEUR", "ENREGISTREES", col2X, 72, cardW - kpiW - gap, 88);
            _kpiCacheVal = CreateKpiCard(page, "CACHE DISQUE UNIFIE", "0 fichier", padX, 174, kpiW, 88);
            _kpiEnginesVal = CreateKpiCard(page, "MOTEURS & LANGUES", "Verification...", col2X, 174, cardW - kpiW - gap, 88);

            bool twoRowsBtns = (cardW < 540);
            int quickH = twoRowsBtns ? 278 : 238;
            Panel cardQuick = CreateCard("ACTIONS RAPIDES", padX, 278, cardW, quickH);

            int innerW = cardW - 32;
            int btnGap = 8;
            int bW = twoRowsBtns ? ((innerW - btnGap) / 2) : ((innerW - btnGap * 3) / 4);
            int bH = twoRowsBtns ? 34 : 38;
            Font btnFont = new Font("Segoe UI", cardW < 580 ? 8.1f : 8.6f, FontStyle.Bold);

            PhoenixButton bTest = new PhoenixButton
            {
                Text = "Tester un apercu...",
                Location = new Point(16, 40),
                Size = new Size(bW, bH),
                Font = btnFont,
                IsPrimary = true
            };
            bTest.Click += (s, e) => Program.PickAndPreviewFile();

            PhoenixButton bRepair = new PhoenixButton
            {
                Text = "Reparer Vignettes",
                Location = new Point(16 + bW + btnGap, 40),
                Size = new Size(bW, bH),
                Font = btnFont,
                IsPrimary = false
            };
            bRepair.Click += (s, e) => { SaveCurrentSettings(false); RunElevatedThumbnailRepair(); };

            PhoenixButton bArabicPack = new PhoenixButton
            {
                Text = "Pack OCR Arabe",
                Location = twoRowsBtns ? new Point(16, 40 + bH + 8) : new Point(16 + (bW + btnGap) * 2, 40),
                Size = new Size(bW, bH),
                Font = btnFont,
                IsPrimary = false
            };
            bArabicPack.Click += (s, e) => RunElevatedArabicOcrInstall();

            PhoenixButton bClear = new PhoenixButton
            {
                Text = "Vider le cache",
                Location = twoRowsBtns ? new Point(16 + bW + btnGap, 40 + bH + 8) : new Point(16 + (bW + btnGap) * 3, 40),
                Size = new Size(twoRowsBtns ? bW : (innerW - (bW + btnGap) * 3), bH),
                Font = btnFont,
                IsPrimary = false
            };
            bClear.Click += (s, e) =>
            {
                int n = PreviewCache.Clear();
                RefreshDashboardStats();
                ShowToast(n + " fichier(s) supprime(s) du cache.", AppBrand.GreenOk);
            };

            int shortcutsY = twoRowsBtns ? (40 + bH * 2 + 18) : 92;
            Label shortcuts = new Label
            {
                Text = "Raccourcis clavier dans la visionneuse :\n" +
                       "• Espace / Echap : Fermer   • ← / → : Fichier precedent / suivant   • PgUp / PgDn : Page AI/PDF\n" +
                       "• Y ou Traduire : Traduit le texte directement sur l'image ou le PDF (clic de nouveau = Original)\n" +
                       "• T ou Texte : Selectionner du texte (Arabe RTL, Francais, Anglais)   • Ctrl+C : Copier texte ou image\n" +
                       "• R : Pivoter 90°   • B : Fond (Auto / Damier / Sombre / Clair)   • F : Plein ecran",
                ForeColor = AppBrand.TextMuted,
                Font = new Font("Segoe UI", 8.0f),
                Location = new Point(16, shortcutsY),
                Size = new Size(innerW, quickH - shortcutsY - 10)
            };

            cardQuick.Controls.Add(bTest);
            cardQuick.Controls.Add(bRepair);
            cardQuick.Controls.Add(bArabicPack);
            cardQuick.Controls.Add(bClear);
            cardQuick.Controls.Add(shortcuts);
            page.Controls.Add(cardQuick);

            return page;
        }

        private Panel BuildFormatsPage(int padX, int cardW)
        {
            Panel page = CreateScrollablePage();
            AddPageHeader(page, "Formats & Vignettes Explorateur", "Activez les formats pris en charge et le cache des miniatures Windows.", padX, cardW);

            Panel cardFmt = CreateCard("EXTENSIONS PRISES EN CHARGE", padX, 72, cardW, 224);
            _tgAI = AddToggleRow(cardFmt, "Adobe Illustrator & Vectoriel (.ai, .eps, .svg)", 38);
            _tgPSD = AddToggleRow(cardFmt, "Adobe Photoshop (.psd, .psb)", 68);
            _tgPDF = AddToggleRow(cardFmt, "Documents PDF (.pdf — multi-pages, OCR & traduction)", 98);
            _tgDimension = AddToggleRow(cardFmt, "Adobe Dimension 3D (.dn — vignettes & aperçus natifs)", 128);
            _tgWord = AddToggleRow(cardFmt, "Microsoft Word (.docx, .docm — vignettes & aperçus)", 158);
            _tgImages = AddToggleRow(cardFmt, "Images classiques (.jpg, .png, .tif, .webp, .bmp, .gif)", 188);

            bool twoCols = (cardW >= 530);
            int cardThH = twoCols ? 178 : 238;
            Panel cardTh = CreateCard("VIGNETTES WINDOWS EXPLORER (AVEC CACHE DISQUE)", padX, 310, cardW, cardThH);
            _tgThumbs = AddToggleRow(cardTh, "Activer les miniatures dans l'Explorateur Windows", 40);

            if (twoCols)
            {
                int colW = (cardW - 48) / 2;
                int col2X = 16 + colW + 16;
                _ddThumbBox = AddDropdownRow(cardTh, "Resolution vignette :", 82, 16, colW, new string[] { "Rapide (256 px)", "Net (384 px)" });
                _ddMaxFileMB = AddDropdownRow(cardTh, "Taille max fichier :", 124, 16, colW, new string[] { "200 Mo", "500 Mo", "1000 Mo (1 Go)", "Illimite" });
                _ddConcurrent = AddDropdownRow(cardTh, "Rendus simultanes :", 82, col2X, cardW - col2X - 16, new string[] { "2 (Tres leger)", "3 (Equilibre)", "4 (Rapide)" });

                Label noteTh = new Label
                {
                    Text = "Les vignettes calculees sont mises en cache pour un defilement instantane.",
                    ForeColor = AppBrand.TextMuted,
                    Font = new Font("Segoe UI", 8f),
                    Location = new Point(col2X, 126),
                    Size = new Size(cardW - col2X - 16, 38)
                };
                cardTh.Controls.Add(noteTh);
            }
            else
            {
                int fullW = cardW - 32;
                _ddThumbBox = AddDropdownRow(cardTh, "Resolution vignette :", 78, 16, fullW, new string[] { "Rapide (256 px)", "Net (384 px)" });
                _ddMaxFileMB = AddDropdownRow(cardTh, "Taille max fichier :", 114, 16, fullW, new string[] { "200 Mo", "500 Mo", "1000 Mo (1 Go)", "Illimite" });
                _ddConcurrent = AddDropdownRow(cardTh, "Rendus simultanes :", 150, 16, fullW, new string[] { "2 (Tres leger)", "3 (Equilibre)", "4 (Rapide)" });

                Label noteTh = new Label
                {
                    Text = "Les vignettes calculees sont mises en cache pour un defilement instantane.",
                    ForeColor = AppBrand.TextMuted,
                    Font = new Font("Segoe UI", 8f),
                    Location = new Point(16, 188),
                    Size = new Size(fullW, 36)
                };
                cardTh.Controls.Add(noteTh);
            }

            page.Controls.Add(cardFmt);
            page.Controls.Add(cardTh);
            return page;
        }

        private Panel BuildViewerPage(int padX, int cardW)
        {
            Panel page = CreateScrollablePage();
            AddPageHeader(page, "Apercu, Theme & Traduction", "Synchronisation theme Windows, rendu vectoriel borne, OCR Arabe et traduction.", padX, cardW);

            int curY = 70;
            bool themeTwoCols = (cardW >= 530);
            int cardThemeH = themeTwoCols ? 128 : 164;
            Panel cardTheme = CreateCard("THEME WINDOWS & FLUIDITE", padX, curY, cardW, cardThemeH);
            if (themeTwoCols)
            {
                int w1 = (cardW - 44) * 54 / 100;
                int x2 = 14 + w1 + 16;
                _ddThemeMode = AddDropdownRow(cardTheme, "Theme fenetre :", 34, 14, w1, new string[] { "Auto (Theme Windows)", "Sombre Obsidian", "Clair Windows" });
                _ddBgMode = AddDropdownRow(cardTheme, "Fond toile :", 34, x2, cardW - x2 - 14, new string[] { "Auto Theme", "Damier", "Sombre", "Clair" });
                _tgFadeIn = AddToggleRow(cardTheme, "Animation fluide a l'ouverture (Fade-in)", 68);
                _tgRememberSize = AddToggleRow(cardTheme, "Memoriser la taille de la fenetre redimensionnee", 96);
            }
            else
            {
                int fullW = cardW - 28;
                _ddThemeMode = AddDropdownRow(cardTheme, "Theme fenetre :", 34, 14, fullW, new string[] { "Auto (Theme Windows)", "Sombre Obsidian", "Clair Windows" });
                _ddBgMode = AddDropdownRow(cardTheme, "Fond toile :", 68, 14, fullW, new string[] { "Auto Theme", "Damier", "Sombre", "Clair" });
                _tgFadeIn = AddToggleRow(cardTheme, "Animation fluide a l'ouverture (Fade-in)", 104);
                _tgRememberSize = AddToggleRow(cardTheme, "Memoriser la taille de la fenetre redimensionnee", 132);
            }
            curY += cardThemeH + 10;

            bool ocrThreeCols = (cardW >= 575);
            bool ocrTwoCols = (!ocrThreeCols && cardW >= 460);
            int cardOcrH = ocrThreeCols ? 174 : (ocrTwoCols ? 210 : 244);
            Panel cardOcrTr = CreateCard("OCR ARABE / MULTILINGUE & TRADUCTION SUR IMAGE / PDF", padX, curY, cardW, cardOcrH);
            _tgCrispZoom = AddToggleRow(cardOcrTr, "Affinage vectoriel net au zoom (2600px max, leger en RAM)", 34);
            _tgLiveText = AddToggleRow(cardOcrTr, "Activer Live Text & Traduction sur image/PDF (touche Y / Texte)", 64);
            _tgAutoOcr = AddToggleRow(cardOcrTr, "Detection texte automatique a l'ouverture (desactive = 0 charge)", 94);

            if (ocrThreeCols)
            {
                int avail = cardW - 44;
                int w1 = avail * 37 / 100;
                int w2 = avail * 35 / 100;
                int w3 = avail - w1 - w2;
                int x1 = 14;
                int x2 = x1 + w1 + 8;
                int x3 = x2 + w2 + 8;
                _ddOcrLang = AddDropdownRow(cardOcrTr, "Langue OCR :", 130, x1, w1, new string[] { "Auto (FR/EN + Arabe)", "Arabe (ar)", "Francais (fr)", "Anglais (en)" });
                _ddTranslateTarget = AddDropdownRow(cardOcrTr, "Traduire vers :", 130, x2, w2, new string[] { "Francais (FR)", "Arabe (AR)", "Anglais (EN)", "Espagnol (ES)", "Allemand (DE)", "Turc (TR)" });
                _ddPreviewBox = AddDropdownRow(cardOcrTr, "Cadre :", 130, x3, w3, new string[] { "1280 px", "1600 px", "2048 px" });
            }
            else if (ocrTwoCols)
            {
                int colW = (cardW - 40) / 2;
                int col2X = 14 + colW + 12;
                _ddOcrLang = AddDropdownRow(cardOcrTr, "Langue OCR :", 130, 14, colW, new string[] { "Auto (FR/EN + Arabe)", "Arabe (ar)", "Francais (fr)", "Anglais (en)" });
                _ddTranslateTarget = AddDropdownRow(cardOcrTr, "Traduire vers :", 130, col2X, cardW - col2X - 14, new string[] { "Francais (FR)", "Arabe (AR)", "Anglais (EN)", "Espagnol (ES)", "Allemand (DE)", "Turc (TR)" });
                _ddPreviewBox = AddDropdownRow(cardOcrTr, "Cadre apercu :", 166, 14, colW, new string[] { "1280 px", "1600 px", "2048 px" });
            }
            else
            {
                int fullW = cardW - 28;
                _ddOcrLang = AddDropdownRow(cardOcrTr, "Langue OCR :", 130, 14, fullW, new string[] { "Auto (FR/EN + Arabe)", "Arabe (ar)", "Francais (fr)", "Anglais (en)" });
                _ddTranslateTarget = AddDropdownRow(cardOcrTr, "Traduire vers :", 166, 14, fullW, new string[] { "Francais (FR)", "Arabe (AR)", "Anglais (EN)", "Espagnol (ES)", "Allemand (DE)", "Turc (TR)" });
                _ddPreviewBox = AddDropdownRow(cardOcrTr, "Cadre apercu :", 202, 14, fullW, new string[] { "1280 px", "1600 px", "2048 px" });
            }
            curY += cardOcrH + 10;

            bool compactBeh = (cardW < 605);
            int cardBehH = compactBeh ? 186 : 134;
            Panel cardBeh = CreateCard("NAVIGATION & COMPRESSION JPEG", padX, curY, cardW, cardBehH);
            _tgSpacebar = AddToggleRow(cardBeh, "Activer l'apercu instantane a la Barre d'Espace", 32);
            _tgTopMost = AddToggleRow(cardBeh, "Garder la fenetre au premier plan (TopMost)", 60);

            if (!compactBeh)
            {
                Label lNav = new Label { Text = "Fleches dossier & Multi-pages", ForeColor = AppBrand.TextPrimary, Font = new Font("Segoe UI", 8.6f), Location = new Point(14, 94), Size = new Size(196, 20), Cursor = Cursors.Hand };
                _tgKeyNav = new PhoenixToggle { Location = new Point(216, 92) };
                lNav.Click += (s, e) => { _tgKeyNav.Checked = !_tgKeyNav.Checked; };

                Label lBlur = new Label { Text = "Fermer au clic exterieur", ForeColor = AppBrand.TextPrimary, Font = new Font("Segoe UI", 8.6f), Location = new Point(278, 94), Size = new Size(150, 20), Cursor = Cursors.Hand };
                _tgCloseBlur = new PhoenixToggle { Location = new Point(432, 92) };
                lBlur.Click += (s, e) => { _tgCloseBlur.Checked = !_tgCloseBlur.Checked; };

                _ddJpegQ = AddDropdownRow(cardBeh, "JPEG :", 90, Math.Max(486, cardW - 138), 124, new string[] { "Q78", "Q86", "Q92" });

                cardBeh.Controls.Add(lNav);
                cardBeh.Controls.Add(_tgKeyNav);
                cardBeh.Controls.Add(lBlur);
                cardBeh.Controls.Add(_tgCloseBlur);
            }
            else
            {
                _tgKeyNav = AddToggleRow(cardBeh, "Fleches dossier & Multi-pages", 88);
                _tgCloseBlur = AddToggleRow(cardBeh, "Fermer au clic exterieur", 116);
                _ddJpegQ = AddDropdownRow(cardBeh, "Qualite JPEG :", 148, 14, Math.Min(260, cardW - 28), new string[] { "Q78", "Q86", "Q92" });
            }

            page.Controls.Add(cardTheme);
            page.Controls.Add(cardOcrTr);
            page.Controls.Add(cardBeh);
            return page;
        }

        private Panel BuildSystemAndAboutPage(int padX, int cardW)
        {
            Panel page = CreateScrollablePage();
            AddPageHeader(page, "Systeme, Aide & A propos", "Demarrage, cache, diagnostic technique, verification de version et credits.", padX, cardW);

            int curY = 68;
            // 1. Carte Demarrage & Cache
            Panel cardSys = CreateCard("SYSTEME & CACHE", padX, curY, cardW, 134);
            _tgStartup = AddToggleRow(cardSys, "Lancer automatiquement au demarrage de Windows", 32);
            _tgSilentStart = AddToggleRow(cardSys, "Demarrage silencieux (sans notification)", 62);
            _tgCache = AddToggleRow(cardSys, "Cache disque actif (apercus, vignettes, OCR & traductions)", 92);
            curY += 144;

            // 2. Carte Diagnostic compacte sans bordure blanche Win32
            bool diagSingleRow = (cardW >= 575);
            int cardDiagH = diagSingleRow ? 152 : 190;
            Panel cardDiag = CreateCard("DIAGNOSTIC & OUTILS", padX, curY, cardW, cardDiagH);
            int cacheRowW = diagSingleRow ? 210 : Math.Min(260, cardW - 28);
            _ddCacheMaxMB = AddDropdownRow(cardDiag, "Limite cache :", 32, 14, cacheRowW, new string[] { "60 Mo", "120 Mo", "250 Mo", "500 Mo" });

            int diagBtnY = diagSingleRow ? 31 : 66;
            int diagBtnX = diagSingleRow ? (14 + cacheRowW + 10) : 14;
            int diagBtnsAvail = cardW - diagBtnX - 14;
            int diagBtnGap = 8;
            int diagBtnW = (diagBtnsAvail - diagBtnGap * 2) / 3;

            PhoenixButton btnRefDiag = new PhoenixButton
            {
                Text = "Actualiser diag",
                Location = new Point(diagBtnX, diagBtnY),
                Size = new Size(diagBtnW, 28),
                IsPrimary = false
            };
            btnRefDiag.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            btnRefDiag.Click += (s, e) => { _txtDiag.Text = Program.BuildDiagnosticReport(); };

            PhoenixButton btnCopyDiag = new PhoenixButton
            {
                Text = "Copier rapport",
                Location = new Point(diagBtnX + diagBtnW + diagBtnGap, diagBtnY),
                Size = new Size(diagBtnW, 28),
                IsPrimary = false
            };
            btnCopyDiag.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            btnCopyDiag.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(_txtDiag.Text);
                    ShowToast("Rapport copie dans le presse-papiers.", AppBrand.GreenOk);
                }
                catch { }
            };

            PhoenixButton btnResetHook = new PhoenixButton
            {
                Text = "Reset Hook",
                Location = new Point(diagBtnX + (diagBtnW + diagBtnGap) * 2, diagBtnY),
                Size = new Size(diagBtnsAvail - (diagBtnW + diagBtnGap) * 2, 28),
                IsPrimary = false
            };
            btnResetHook.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            btnResetHook.Click += (s, e) =>
            {
                Program.UninstallKeyboardHook();
                Program.InstallKeyboardHook();
                _txtDiag.Text = Program.BuildDiagnosticReport();
                ShowToast("Hook clavier Windows reinitialise.", AppBrand.GreenOk);
            };

            int diagBoxY = diagSingleRow ? 66 : 102;
            Panel diagBoxFrame = new Panel
            {
                Location = new Point(14, diagBoxY),
                Size = new Size(cardW - 28, cardDiagH - diagBoxY - 10),
                BackColor = AppBrand.IsLight ? Color.FromArgb(240, 242, 247) : Color.FromArgb(14, 14, 17),
                Padding = new Padding(6)
            };
            diagBoxFrame.Paint += (s, e) =>
            {
                using (Pen pFrame = new Pen(AppBrand.BorderHairline, 1))
                    e.Graphics.DrawRectangle(pFrame, 0, 0, diagBoxFrame.Width - 1, diagBoxFrame.Height - 1);
            };

            _txtDiag = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = diagBoxFrame.BackColor,
                ForeColor = AppBrand.TextPrimary,
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 8.2f)
            };
            diagBoxFrame.Controls.Add(_txtDiag);

            cardDiag.Controls.Add(btnRefDiag);
            cardDiag.Controls.Add(btnCopyDiag);
            cardDiag.Controls.Add(btnResetHook);
            cardDiag.Controls.Add(diagBoxFrame);
            curY += cardDiagH + 10;

            // 3. Carte A propos, Verification de version & Aide (Credits AMRANI Hani uniquement ici)
            Panel cardAbout = CreateCard("AIDE, VERIFICATION DE VERSION & A PROPOS", padX, curY, cardW, 158);

            PictureBox eyePic = new PictureBox
            {
                Image = AppBrand.GetLogoImage(),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(54, 54),
                Location = new Point(16, 36),
                BackColor = Color.Transparent
            };

            int aboutTextW = Math.Max(220, cardW - 96);
            Label lblProd = new Label
            {
                Text = "Phoenix Vision v" + PhoenixConfig.AppVersionString + "  —  Build " + PhoenixConfig.AppBuildDate,
                ForeColor = AppBrand.TextPrimary,
                Font = new Font("Segoe UI", 9.6f, FontStyle.Bold),
                Location = new Point(82, 32),
                Size = new Size(aboutTextW, 20),
                AutoEllipsis = true
            };

            Label lblCredits = new Label
            {
                Text = "Conception, architecture logicielle & edition : " + AppBrand.Publisher + "  (© 2026)",
                ForeColor = AppBrand.Crimson,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Location = new Point(82, 54),
                Size = new Size(aboutTextW, 20),
                AutoEllipsis = true
            };

            _lblVersionStatus = new Label
            {
                Text = "Aide : Espace = Apercu  |  Y = Traduire sur image/PDF  |  T = Texte/Arabe  |  Clic droit = Exporter.",
                ForeColor = AppBrand.TextSecondary,
                Font = new Font("Segoe UI", 8.1f),
                Location = new Point(82, 76),
                Size = new Size(aboutTextW, 34)
            };

            PhoenixButton btnVerify = new PhoenixButton
            {
                Text = "Verifier la version",
                Location = new Point(82, 116),
                Size = new Size(148, 30),
                IsPrimary = true
            };
            btnVerify.Font = new Font("Segoe UI", 8.1f, FontStyle.Bold);
            btnVerify.Click += (s, e) => RunVersionIntegrityCheck();

            PhoenixButton btnOpenCache = new PhoenixButton
            {
                Text = "Dossier cache",
                Location = new Point(240, 116),
                Size = new Size(124, 30),
                IsPrimary = false
            };
            btnOpenCache.Font = new Font("Segoe UI", 8.1f, FontStyle.Bold);
            btnOpenCache.Click += (s, e) =>
            {
                try
                {
                    if (!Directory.Exists(PreviewCache.CacheDir)) Directory.CreateDirectory(PreviewCache.CacheDir);
                    Process.Start("explorer.exe", PreviewCache.CacheDir);
                }
                catch { }
            };

            cardAbout.Controls.Add(eyePic);
            cardAbout.Controls.Add(lblProd);
            cardAbout.Controls.Add(lblCredits);
            cardAbout.Controls.Add(_lblVersionStatus);
            cardAbout.Controls.Add(btnVerify);
            cardAbout.Controls.Add(btnOpenCache);

            page.Controls.Add(cardSys);
            page.Controls.Add(cardDiag);
            page.Controls.Add(cardAbout);
            return page;
        }

        private void RunVersionIntegrityCheck()
        {
            string appDir = Path.GetDirectoryName(Application.ExecutablePath);
            string dllPath = Path.Combine(appDir, "PhoenixThumbs.dll");
            bool dllFileOk = File.Exists(dllPath);
            bool dllRegOk = ThumbnailRegistrar.IsDllRegisteredOk();
            bool winPdfOk = NativeWindowsPdfEngine.IsAvailable();
            string langs = PhoenixConfig.GetInstalledWindowsOcrLanguages();
            bool hasAr = langs.ToLower().Contains("ar");

            _lblVersionStatus.ForeColor = AppBrand.GreenOk;
            _lblVersionStatus.Text = string.Format(
                "✔ Phoenix Vision v{0} (100% Autonome) — Vignettes DLL : {1} | Moteur PDF/AI natif : {2}\n" +
                "• Langues OCR Windows : {3} {4}",
                PhoenixConfig.AppVersionString,
                (dllFileOk && dllRegOk) ? "OK" : "A reparer",
                winPdfOk ? "OK" : "Indisponible",
                langs,
                hasAr ? "(Arabe OK)" : "(Pack Arabe non installe)");

            ShowToast("Verification terminee : Phoenix Vision v" + PhoenixConfig.AppVersionString + " est 100% autonome.", AppBrand.GreenOk);
        }

        private void AddPageHeader(Panel page, string title, string subtitle, int padX, int cardW)
        {
            Label l1 = new Label
            {
                Text = title,
                ForeColor = AppBrand.TextPrimary,
                Font = new Font("Segoe UI", 14.5f, FontStyle.Bold),
                Location = new Point(padX, 12),
                Size = new Size(cardW, 28),
                AutoEllipsis = true
            };
            Label l2 = new Label
            {
                Text = subtitle,
                ForeColor = AppBrand.TextMuted,
                Font = new Font("Segoe UI", 8.7f),
                Location = new Point(padX + 2, 41),
                Size = new Size(cardW, 20),
                AutoEllipsis = true
            };
            page.Controls.Add(l1);
            page.Controls.Add(l2);
        }

        private Label CreateKpiCard(Panel parent, string label, string initialVal, int x, int y, int w, int h)
        {
            Panel card = CreateCard(label, x, y, w, h);
            Label val = new Label
            {
                Text = initialVal,
                ForeColor = AppBrand.TextPrimary,
                Font = new Font("Segoe UI", 10.2f, FontStyle.Bold),
                Location = new Point(14, 36),
                Size = new Size(Math.Max(80, w - 28), 44)
            };
            card.Controls.Add(val);
            parent.Controls.Add(card);
            return val;
        }

        private Panel CreateCard(string title, int x, int y, int w, int h)
        {
            Panel card = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = AppBrand.BgCard
            };
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using (GraphicsPath gp = AppBrand.RoundedRect(rect, 8))
                using (Pen penCard = new Pen(AppBrand.BorderHairline, 1))
                {
                    e.Graphics.DrawPath(penCard, gp);
                }
                using (SolidBrush accent = new SolidBrush(AppBrand.Crimson))
                {
                    e.Graphics.FillRectangle(accent, 14, 0, 28, 2);
                }
            };
            Label lbl = new Label
            {
                Text = title,
                ForeColor = AppBrand.Crimson,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Location = new Point(14, 9),
                Size = new Size(Math.Max(80, w - 28), 16),
                AutoEllipsis = true
            };
            card.Controls.Add(lbl);
            return card;
        }

        private PhoenixToggle AddToggleRow(Panel card, string labelText, int y)
        {
            PhoenixToggle toggle = new PhoenixToggle
            {
                Location = new Point(card.Width - 60, y)
            };
            Label lbl = new Label
            {
                Text = labelText,
                ForeColor = AppBrand.TextPrimary,
                Font = new Font("Segoe UI", 8.8f),
                Location = new Point(14, y + 3),
                Size = new Size(Math.Max(120, card.Width - 84), 22),
                AutoEllipsis = true,
                Cursor = Cursors.Hand
            };
            lbl.Click += (s, e) => { toggle.Checked = !toggle.Checked; };
            card.Controls.Add(lbl);
            card.Controls.Add(toggle);
            return toggle;
        }

        private PhoenixDropdown AddDropdownRow(Panel card, string labelText, int y, int x, int totalW, string[] items)
        {
            Font lblFont = new Font("Segoe UI", 8.4f);
            int measuredW = TextRenderer.MeasureText(labelText, lblFont).Width + 4;
            int maxLabelW = Math.Max(46, totalW - 76);
            int labelSpace = Math.Min(Math.Max(measuredW, 54), Math.Min(122, maxLabelW));

            Label lbl = new Label
            {
                Text = labelText,
                ForeColor = AppBrand.TextSecondary,
                Font = lblFont,
                Location = new Point(x, y + 5),
                Size = new Size(labelSpace, 20),
                AutoEllipsis = true
            };
            card.Controls.Add(lbl);

            int ddX = x + labelSpace + 2;
            int ddW = Math.Max(70, (x + totalW) - ddX);
            PhoenixDropdown dd = new PhoenixDropdown
            {
                Location = new Point(ddX, y),
                Size = new Size(ddW, 27)
            };
            dd.SetItems(items);
            card.Controls.Add(dd);
            return dd;
        }

        public void SelectTabPublic(int idx)
        {
            SwitchTab(idx);
        }

        private void SwitchTab(int idx)
        {
            _activeTabIdx = idx;
            _navDash.Selected = (idx == 0);
            _navFormats.Selected = (idx == 1);
            _navViewer.Selected = (idx == 2);
            _navSystemAbout.Selected = (idx == 3);

            _pageDash.Visible = (idx == 0);
            _pageFormats.Visible = (idx == 1);
            _pageViewer.Visible = (idx == 2);
            _pageSystemAbout.Visible = (idx == 3);

            if (idx == 0) RefreshDashboardStats();
            if (idx == 3) _txtDiag.Text = Program.BuildDiagnosticReport();
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(this.Handle, WM_NCLBUTTONDOWN, 0x2, 0);
            }
        }

        public void ReloadFromConfig()
        {
            PhoenixConfig c = Program.Config;
            _tgSpacebar.Checked = c.SpacebarEnabled;
            _tgThumbs.Checked = c.ExplorerThumbsEnabled;
            _tgStartup.Checked = c.RunAtStartup;
            _tgSilentStart.Checked = c.SilentStartup;
            _ddThemeMode.SelectedIndex = Math.Max(0, Math.Min(2, c.ThemeMode));

            _tgAI.Checked = c.EnableAI;
            _tgPSD.Checked = c.EnablePSD;
            _tgPDF.Checked = c.EnablePDF;
            _tgDimension.Checked = c.EnableDimension;
            _tgWord.Checked = c.EnableWord;
            _tgImages.Checked = c.EnableImages;

            _tgCrispZoom.Checked = c.VectorCrispZoom;
            _tgFadeIn.Checked = c.SmoothFadeIn;
            _tgLiveText.Checked = c.EnableLiveText;
            _tgAutoOcr.Checked = c.AutoDetectText;
            _tgTopMost.Checked = c.TopMost;
            _tgKeyNav.Checked = c.EnableKeyboardNav;
            _tgCloseBlur.Checked = c.CloseOnDeactivate;
            _tgRememberSize.Checked = c.RememberWindowSize;
            _tgCache.Checked = c.EnableCache;

            string lang = (c.OcrLanguage ?? "auto").ToLower();
            if (lang == "ar") _ddOcrLang.SelectedIndex = 1;
            else if (lang == "fr") _ddOcrLang.SelectedIndex = 2;
            else if (lang == "en") _ddOcrLang.SelectedIndex = 3;
            else _ddOcrLang.SelectedIndex = 0;

            string tr = (c.TranslateTarget ?? "fr").ToLower();
            if (tr == "ar") _ddTranslateTarget.SelectedIndex = 1;
            else if (tr == "en") _ddTranslateTarget.SelectedIndex = 2;
            else if (tr == "es") _ddTranslateTarget.SelectedIndex = 3;
            else if (tr == "de") _ddTranslateTarget.SelectedIndex = 4;
            else if (tr == "tr") _ddTranslateTarget.SelectedIndex = 5;
            else _ddTranslateTarget.SelectedIndex = 0;

            _ddPreviewBox.SelectedIndex = (c.PreviewBoxPx <= 1350) ? 0 : (c.PreviewBoxPx >= 1900 ? 2 : 1);
            _ddJpegQ.SelectedIndex = (c.JpegQuality <= 80) ? 0 : (c.JpegQuality >= 90 ? 2 : 1);
            _ddBgMode.SelectedIndex = Math.Max(0, Math.Min(3, c.CanvasBgMode));
            _ddThumbBox.SelectedIndex = (c.ThumbBoxPx >= 320) ? 1 : 0;

            if (c.MaxThumbFileMB <= 250) _ddMaxFileMB.SelectedIndex = 0;
            else if (c.MaxThumbFileMB <= 600) _ddMaxFileMB.SelectedIndex = 1;
            else if (c.MaxThumbFileMB <= 1200) _ddMaxFileMB.SelectedIndex = 2;
            else _ddMaxFileMB.SelectedIndex = 3;

            _ddConcurrent.SelectedIndex = (c.MaxConcurrentThumbs <= 2) ? 0 : (c.MaxConcurrentThumbs >= 4 ? 2 : 1);

            if (c.CacheMaxMB <= 80) _ddCacheMaxMB.SelectedIndex = 0;
            else if (c.CacheMaxMB <= 160) _ddCacheMaxMB.SelectedIndex = 1;
            else if (c.CacheMaxMB <= 320) _ddCacheMaxMB.SelectedIndex = 2;
            else _ddCacheMaxMB.SelectedIndex = 3;

            RefreshDashboardStats();
        }

        public void RefreshDashboardStats()
        {
            PhoenixConfig c = Program.Config;
            if (c.SpacebarEnabled)
            {
                _sideStatusPill.Text = "●  ACTIF";
                _sideStatusPill.BackColor = Color.FromArgb(24, 108, 62);
                _kpiSpaceVal.Text = "ACTIF  (" + c.PreviewBoxPx + "px + Traduction)";
                _kpiSpaceVal.ForeColor = AppBrand.GreenOk;
            }
            else
            {
                _sideStatusPill.Text = "●  EN PAUSE";
                _sideStatusPill.BackColor = Color.FromArgb(140, 32, 38);
                _kpiSpaceVal.Text = "EN PAUSE";
                _kpiSpaceVal.ForeColor = AppBrand.AmberWarn;
            }

            bool dllOk = ThumbnailRegistrar.IsDllRegisteredOk();
            _kpiThumbsVal.Text = (c.ExplorerThumbsEnabled && dllOk) ? "ACTIVES + CACHE" : (dllOk ? "DESACTIVEES" : "À ACTIVER");
            _kpiThumbsVal.ForeColor = (c.ExplorerThumbsEnabled && dllOk) ? AppBrand.GreenOk : AppBrand.AmberWarn;

            long bytes;
            int cnt = PreviewCache.GetStats(out bytes);
            _kpiCacheVal.Text = cnt + " fichier(s)  —  " + PreviewCache.FormatBytes(bytes);
            _kpiCacheVal.ForeColor = AppBrand.TextPrimary;

            bool gsB, imB;
            string gsP = PhoenixConfig.FindGhostscriptExecutable(out gsB);
            string imP = PhoenixConfig.FindMagickExecutable(out imB);
            string gsLbl = string.IsNullOrEmpty(gsP) ? "Natif" : (gsB ? "GS Embarqué" : "GS OK");
            string imLbl = string.IsNullOrEmpty(imP) ? "Natif" : (imB ? "IM Embarqué" : "IM OK");
            _kpiEnginesVal.Text = gsLbl + "  •  " + imLbl + "\nOCR: " + c.OcrLanguage.ToUpper() + " → " + c.TranslateTarget.ToUpper() + "  |  " + (AppBrand.IsLight ? "Clair" : "Sombre");
            _kpiEnginesVal.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            _kpiEnginesVal.ForeColor = (!string.IsNullOrEmpty(gsP) && !string.IsNullOrEmpty(imP)) ? AppBrand.GreenOk : AppBrand.AmberWarn;
        }

        private void SaveCurrentSettings(bool showToast)
        {
            PhoenixConfig c = Program.Config;
            int prevTheme = c.ThemeMode;

            c.SpacebarEnabled = _tgSpacebar.Checked;
            c.ExplorerThumbsEnabled = _tgThumbs.Checked;
            c.RunAtStartup = _tgStartup.Checked;
            c.SilentStartup = _tgSilentStart.Checked;
            c.ThemeMode = Math.Max(0, _ddThemeMode.SelectedIndex);

            c.EnableAI = _tgAI.Checked;
            c.EnablePSD = _tgPSD.Checked;
            c.EnablePDF = _tgPDF.Checked;
            c.EnableDimension = _tgDimension.Checked;
            c.EnableWord = _tgWord.Checked;
            c.EnableImages = _tgImages.Checked;

            c.VectorCrispZoom = _tgCrispZoom.Checked;
            c.SmoothFadeIn = _tgFadeIn.Checked;
            c.EnableLiveText = _tgLiveText.Checked;
            c.AutoDetectText = _tgAutoOcr.Checked;
            c.TopMost = _tgTopMost.Checked;
            c.EnableKeyboardNav = _tgKeyNav.Checked;
            c.EnableMultiPageNav = _tgKeyNav.Checked;
            c.CloseOnDeactivate = _tgCloseBlur.Checked;
            c.RememberWindowSize = _tgRememberSize.Checked;
            c.EnableCache = _tgCache.Checked;

            if (_ddOcrLang.SelectedIndex == 1) c.OcrLanguage = "ar";
            else if (_ddOcrLang.SelectedIndex == 2) c.OcrLanguage = "fr";
            else if (_ddOcrLang.SelectedIndex == 3) c.OcrLanguage = "en";
            else c.OcrLanguage = "auto";

            if (_ddTranslateTarget.SelectedIndex == 1) c.TranslateTarget = "ar";
            else if (_ddTranslateTarget.SelectedIndex == 2) c.TranslateTarget = "en";
            else if (_ddTranslateTarget.SelectedIndex == 3) c.TranslateTarget = "es";
            else if (_ddTranslateTarget.SelectedIndex == 4) c.TranslateTarget = "de";
            else if (_ddTranslateTarget.SelectedIndex == 5) c.TranslateTarget = "tr";
            else c.TranslateTarget = "fr";

            c.PreviewBoxPx = (_ddPreviewBox.SelectedIndex == 0) ? 1280 : (_ddPreviewBox.SelectedIndex == 2 ? 2048 : 1600);
            c.JpegQuality = (_ddJpegQ.SelectedIndex == 0) ? 78 : (_ddJpegQ.SelectedIndex == 2 ? 92 : 86);
            c.CanvasBgMode = Math.Max(0, _ddBgMode.SelectedIndex);
            c.ThumbBoxPx = (_ddThumbBox.SelectedIndex == 1) ? 384 : 256;

            if (_ddMaxFileMB.SelectedIndex == 0) c.MaxThumbFileMB = 200;
            else if (_ddMaxFileMB.SelectedIndex == 1) c.MaxThumbFileMB = 500;
            else if (_ddMaxFileMB.SelectedIndex == 2) c.MaxThumbFileMB = 1000;
            else c.MaxThumbFileMB = 4096;

            c.MaxConcurrentThumbs = (_ddConcurrent.SelectedIndex == 0) ? 2 : (_ddConcurrent.SelectedIndex == 2 ? 4 : 3);

            if (_ddCacheMaxMB.SelectedIndex == 0) c.CacheMaxMB = 60;
            else if (_ddCacheMaxMB.SelectedIndex == 1) c.CacheMaxMB = 120;
            else if (_ddCacheMaxMB.SelectedIndex == 2) c.CacheMaxMB = 250;
            else c.CacheMaxMB = 500;

            c.Save(Application.ExecutablePath);
            ThumbnailRegistrar.NotifyAssociationsChanged();
            Program.RefreshTrayState();

            if (prevTheme != c.ThemeMode)
            {
                Program.ApplyThemeEverywhere();
            }
            else
            {
                RefreshDashboardStats();
            }

            if (showToast)
            {
                ShowToast("Configuration v6.6 Tout-en-Un enregistree et appliquee !", AppBrand.GreenOk);
            }
        }

        private void RunElevatedThumbnailRepair()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    Arguments = "/repair-thumbs",
                    Verb = "runas",
                    UseShellExecute = true
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(30000);
                }
                RefreshDashboardStats();
                ShowToast("Vignettes Explorateur activées et vérifiées !", AppBrand.GreenOk);
            }
            catch { ShowToast("Autorisation Administrateur annulée.", AppBrand.AmberWarn); }
        }
        private void RunElevatedArabicOcrInstall()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    Arguments = "/install-ar-ocr",
                    Verb = "runas",
                    UseShellExecute = true
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(120000);
                }
                RefreshDashboardStats();
                if (_activeTabIdx == 3) _txtDiag.Text = Program.BuildDiagnosticReport();
                ShowToast("Installation du pack OCR Arabe terminee !", AppBrand.GreenOk);
            }
            catch
            {
                ShowToast("Installation du pack OCR Arabe annulee.", AppBrand.AmberWarn);
            }
        }

        private void ShowToast(string text, Color color)
        {
            _toastLabel.ForeColor = color;
            _toastLabel.Text = text;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                this.Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        public void ForceClose()
        {
            _allowClose = true;
            this.Close();
        }
    }
}
