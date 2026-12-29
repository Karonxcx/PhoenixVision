using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

namespace PhoenixVision
{
    // Enregistrement complet Administrateur (HKLM + RegAsm 64-bit + Approved + DisableProcessIsolation=1)
    // avec repli HKCU si lance sans droits admin.
    internal static class ThumbnailRegistrar
    {
        private const string Classes = @"Software\Classes\";
        private const string Handler = @"\ShellEx\{E357FCCD-A995-4576-B01F-234630154E96}";
        public const string Clsid = "{C66A9E12-4F8B-4D3A-9E71-5B2C8D4A6600}";
        private const string Version = "7.1.0.0";
        private static readonly string[] SupportedExtensions = new string[]
        {
            ".pdf", ".ai", ".eps", ".svg", ".psd", ".psb", ".dn", ".docx", ".docm"
        };
        private static readonly RegistryView View = Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32;

        private static string BackupPath
        {
            get
            {
                string dir = PhoenixConfig.ConfigDir;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return Path.Combine(dir, "thumbs_backup_v66.xml");
            }
        }

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

        private static string GetInstallDir()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            // Si on lance depuis ...\bin\PhoenixVision.exe et que engines\ est dans le dossier parent, garder la racine
            string parent = Path.GetDirectoryName(baseDir);
            if (!Directory.Exists(Path.Combine(baseDir, "engines")) &&
                !string.IsNullOrEmpty(parent) && Directory.Exists(Path.Combine(parent, "engines")))
            {
                return parent;
            }
            return baseDir;
        }

        private static string GetDllPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PhoenixThumbs.dll");
        }

        private static string GetUserChoiceProgId(string extension)
        {
            try
            {
                using (RegistryKey user = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, View))
                using (RegistryKey choice = user.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + extension + @"\UserChoice"))
                {
                    string id = choice == null ? null : choice.GetValue("ProgId") as string;
                    if (!string.IsNullOrEmpty(id)) return id;
                }
            }
            catch { }
            return null;
        }

        private static string GetDefaultProgId(string extension)
        {
            try
            {
                using (RegistryKey classes = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, View))
                using (RegistryKey ext = classes.OpenSubKey(extension))
                    return ext == null ? null : ext.GetValue("") as string;
            }
            catch { return null; }
        }

        private static void RunHidden(string exe, string args, int timeoutMs)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = args,
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(timeoutMs);
                }
            }
            catch { }
        }

        public static void ClearWindowsThumbnailCache(bool restartExplorer)
        {
            try
            {
                if (restartExplorer)
                {
                    RunHidden("taskkill.exe", "/f /im explorer.exe", 4000);
                }
                RunHidden("taskkill.exe", "/f /im dllhost.exe", 2000);
                Thread.Sleep(300);

                string thumbDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Microsoft\Windows\Explorer");
                if (Directory.Exists(thumbDir))
                {
                    string[] caches = Directory.GetFiles(thumbDir, "thumbcache_*.db");
                    for (int i = 0; i < caches.Length; i++)
                    {
                        try { File.Delete(caches[i]); } catch { }
                    }
                }
                if (restartExplorer)
                {
                    Process.Start("explorer.exe");
                    Thread.Sleep(650);
                }
            }
            catch { }
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        public static void NotifyAssociationsChanged()
        {
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        private static void WriteClsidKeys(RegistryKey root, string prefix, string dllPath)
        {
            string assembly = AssemblyName.GetAssemblyName(dllPath).FullName;
            string codebase = new Uri(dllPath).AbsoluteUri;
            string cls = prefix + @"CLSID\" + Clsid;
            string inproc = cls + @"\InprocServer32";

            using (RegistryKey kCls = root.CreateSubKey(cls))
            {
                kCls.SetValue("", "Phoenix Vision Thumbnail Provider", RegistryValueKind.String);
                kCls.SetValue("DisableProcessIsolation", 1, RegistryValueKind.DWord);
            }
            using (RegistryKey kInproc = root.CreateSubKey(inproc))
            {
                kInproc.SetValue("", "mscoree.dll", RegistryValueKind.String);
                kInproc.SetValue("ThreadingModel", "Both", RegistryValueKind.String);
                kInproc.SetValue("Class", "PhoenixVision.PhoenixThumbProvider", RegistryValueKind.String);
                kInproc.SetValue("Assembly", assembly, RegistryValueKind.String);
                kInproc.SetValue("RuntimeVersion", "v4.0.30319", RegistryValueKind.String);
                kInproc.SetValue("CodeBase", codebase, RegistryValueKind.String);
            }
            using (RegistryKey kVer = root.CreateSubKey(inproc + @"\" + Version))
            {
                kVer.SetValue("Class", "PhoenixVision.PhoenixThumbProvider", RegistryValueKind.String);
                kVer.SetValue("Assembly", assembly, RegistryValueKind.String);
                kVer.SetValue("RuntimeVersion", "v4.0.30319", RegistryValueKind.String);
                kVer.SetValue("CodeBase", codebase, RegistryValueKind.String);
            }
        }

        private static void WriteExtensionHandlers(RegistryKey root, string prefix)
        {
            HashSet<string> subkeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < SupportedExtensions.Length; i++)
            {
                string ext = SupportedExtensions[i];
                subkeys.Add(prefix + ext + Handler);
                subkeys.Add(prefix + @"SystemFileAssociations\" + ext + Handler);

                string ucProg = GetUserChoiceProgId(ext);
                if (!string.IsNullOrEmpty(ucProg) && ucProg.IndexOf('\\') < 0)
                    subkeys.Add(prefix + ucProg + Handler);

                string defProg = GetDefaultProgId(ext);
                if (!string.IsNullOrEmpty(defProg) && defProg.IndexOf('\\') < 0)
                    subkeys.Add(prefix + defProg + Handler);
            }

            foreach (string sk in subkeys)
            {
                try
                {
                    using (RegistryKey k = root.CreateSubKey(sk))
                    {
                        if (k == null) continue;
                        if (string.Equals(k.GetValue("") as string, Clsid, StringComparison.OrdinalIgnoreCase)) continue;
                        SaveHandlerValue(root, sk, k);
                        k.SetValue("", Clsid, RegistryValueKind.String);
                    }
                }
                catch { }
            }
        }

        private const string BackupRoot = @"SOFTWARE\PhoenixVision\ThumbnailBackups";

        private static string BackupId(string path)
        {
            using (var hash = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(path))).Replace("-", "");
        }

        private static void SaveHandlerValue(RegistryKey root, string path, RegistryKey handler)
        {
            bool hasValue = Array.IndexOf(handler.GetValueNames(), "") >= 0;
            RegistryValueKind kind = hasValue ? handler.GetValueKind("") : RegistryValueKind.String;
            if (kind != RegistryValueKind.String && kind != RegistryValueKind.ExpandString)
                throw new InvalidOperationException("Format d'association de vignettes non pris en charge.");
            string previous = handler.GetValue("", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
            using (RegistryKey backup = root.CreateSubKey(BackupRoot + @"\" + BackupId(path)))
            {
                backup.SetValue("Path", path, RegistryValueKind.String);
                backup.SetValue("HasValue", hasValue ? 1 : 0, RegistryValueKind.DWord);
                backup.SetValue("Kind", (int)kind, RegistryValueKind.DWord);
                backup.SetValue("Value", previous, RegistryValueKind.String);
            }
        }

        private static void RestoreHandlerValues(RegistryKey root)
        {
            string[] names;
            using (RegistryKey backups = root.OpenSubKey(BackupRoot))
            {
                if (backups == null) return;
                names = backups.GetSubKeyNames();
            }
            foreach (string name in names)
            {
                try
                {
                    string path;
                    int hasValue, kind;
                    string previous;
                    using (RegistryKey backup = root.OpenSubKey(BackupRoot + @"\" + name))
                    {
                        if (backup == null) continue;
                        path = backup.GetValue("Path") as string;
                        hasValue = Convert.ToInt32(backup.GetValue("HasValue", 0));
                        kind = Convert.ToInt32(backup.GetValue("Kind", (int)RegistryValueKind.String));
                        previous = backup.GetValue("Value", "") as string ?? "";
                    }
                    if (string.IsNullOrEmpty(path)) continue;
                    using (RegistryKey handler = root.OpenSubKey(path, true))
                    {
                        if (handler != null && string.Equals(handler.GetValue("") as string, Clsid, StringComparison.OrdinalIgnoreCase))
                        {
                            if (hasValue == 0) handler.DeleteValue("", false);
                            else handler.SetValue("", previous, (RegistryValueKind)kind);
                        }
                    }
                    root.DeleteSubKeyTree(BackupRoot + @"\" + name, false);
                }
                catch { }
            }
        }

        public static void Register()
        {
            Register(true);
        }

        public static void Register(bool refreshExplorerCache)
        {
            string dllPath = GetDllPath();
            if (!File.Exists(dllPath))
                throw new FileNotFoundException("PhoenixThumbs.dll est introuvable à côté de PhoenixVision.exe.", dllPath);

            string installDir = GetInstallDir();

            // 1. Enregistrement HKCU (toujours autorise)
            using (RegistryKey cu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, View))
            {
                using (RegistryKey pvKey = cu.CreateSubKey(@"SOFTWARE\PhoenixVision"))
                    pvKey.SetValue("InstallDir", installDir, RegistryValueKind.String);

                WriteClsidKeys(cu, Classes, dllPath);
                WriteExtensionHandlers(cu, Classes);
            }

            // 2. Enregistrement HKLM + RegAsm 64-bit + Shell Extensions Approved (recommande sous Windows 10/11)
            try
            {
                string regAsm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    Environment.Is64BitOperatingSystem
                        ? @"Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"
                        : @"Microsoft.NET\Framework\v4.0.30319\RegAsm.exe");
                if (File.Exists(regAsm))
                {
                    RunHidden(regAsm, "/codebase /silent \"" + dllPath + "\"", 12000);
                }

                using (RegistryKey lm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, View))
                {
                    using (RegistryKey pvKey = lm.CreateSubKey(@"SOFTWARE\PhoenixVision"))
                        pvKey.SetValue("InstallDir", installDir, RegistryValueKind.String);

                    WriteClsidKeys(lm, @"SOFTWARE\Classes\", dllPath);
                    WriteExtensionHandlers(lm, @"SOFTWARE\Classes\");

                    using (RegistryKey approved = lm.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved"))
                    {
                        if (approved != null)
                            approved.SetValue(Clsid, "Phoenix Vision Thumbnail Provider", RegistryValueKind.String);
                    }
                }
            }
            catch
            {
                // Si non-admin, l'enregistrement HKCU reste actif
            }

            PhoenixConfig config = PhoenixConfig.Load();
            config.ExplorerThumbsEnabled = true;
            config.EnablePDF = true;
            config.EnableAI = true;
            config.EnablePSD = true;
            config.EnableDimension = true;
            config.EnableWord = true;
            config.Save(null);

            if (refreshExplorerCache)
            {
                ClearWindowsThumbnailCache(true);
            }
            else
            {
                NotifyAssociationsChanged();
            }
        }

        public static void Unregister()
        {
            string dllPath = GetDllPath();
            try
            {
                string regAsm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    Environment.Is64BitOperatingSystem
                        ? @"Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"
                        : @"Microsoft.NET\Framework\v4.0.30319\RegAsm.exe");
                if (File.Exists(regAsm) && File.Exists(dllPath))
                    RunHidden(regAsm, "/u /silent \"" + dllPath + "\"", 10000);
            }
            catch { }

            CleanupHandlersInRoot(RegistryHive.CurrentUser, Classes);
            CleanupHandlersInRoot(RegistryHive.LocalMachine, @"SOFTWARE\Classes\");

            try
            {
                using (RegistryKey lm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, View))
                using (RegistryKey approved = lm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved", true))
                {
                    if (approved != null) approved.DeleteValue(Clsid, false);
                }
            }
            catch { }

            NotifyAssociationsChanged();
        }

        private static void CleanupHandlersInRoot(RegistryHive hive, string prefix)
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(hive, View))
                {
                    RestoreHandlerValues(root);
                    try { root.DeleteSubKeyTree(prefix + @"CLSID\" + Clsid, false); } catch { }
                    for (int i = 0; i < SupportedExtensions.Length; i++)
                    {
                        string ext = SupportedExtensions[i];
                        DeleteIfMatchesClsid(root, prefix + ext + Handler);
                        DeleteIfMatchesClsid(root, prefix + @"SystemFileAssociations\" + ext + Handler);
                        string ucProg = GetUserChoiceProgId(ext);
                        if (!string.IsNullOrEmpty(ucProg) && ucProg.IndexOf('\\') < 0)
                            DeleteIfMatchesClsid(root, prefix + ucProg + Handler);
                    }
                }
            }
            catch { }
        }

        private static void DeleteIfMatchesClsid(RegistryKey root, string subkey)
        {
            try
            {
                bool matches = false;
                using (RegistryKey k = root.OpenSubKey(subkey))
                {
                    if (k != null && string.Equals(k.GetValue("") as string, Clsid, StringComparison.OrdinalIgnoreCase))
                        matches = true;
                }
                if (matches) root.DeleteSubKey(subkey, false);
            }
            catch { }
        }

        public static bool IsDllRegisteredOk()
        {
            try
            {
                using (RegistryKey cr = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, View))
                using (RegistryKey clsidKey = cr.OpenSubKey(@"CLSID\" + Clsid))
                using (RegistryKey inproc = cr.OpenSubKey(@"CLSID\" + Clsid + @"\InprocServer32"))
                {
                    if (clsidKey == null || inproc == null) return false;
                    object iso = clsidKey.GetValue("DisableProcessIsolation");
                    if (iso == null || Convert.ToInt32(iso) != 1) return false;

                    string codebase = inproc.GetValue("CodeBase") as string;
                    if (string.IsNullOrEmpty(codebase) || !File.Exists(new Uri(codebase).LocalPath)) return false;

                    foreach (string ext in new string[] { ".pdf", ".ai", ".psd", ".dn", ".docx" })
                    {
                        using (RegistryKey h = cr.OpenSubKey(ext + Handler))
                            if (h == null || !string.Equals(h.GetValue("") as string, Clsid, StringComparison.OrdinalIgnoreCase))
                                return false;
                    }
                    return true;
                }
            }
            catch { return false; }
        }

        public static string GetRegistryDiagnostic()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("Vignettes Explorateur (PDF/AI/PSD/DN/Word) : " + (IsDllRegisteredOk() ? "ACTIVES (CLSID + DisableProcessIsolation=1 OK)" : "activation requise (Admin)"));
            try
            {
                if (File.Exists(PhoenixConfig.ThumbLogPath))
                {
                    string[] lines = File.ReadAllLines(PhoenixConfig.ThumbLogPath);
                    for (int i = Math.Max(0, lines.Length - 8); i < lines.Length; i++) text.AppendLine("  " + lines[i]);
                }
            }
            catch { }
            return text.ToString().TrimEnd();
        }

        public static void InstallArabicOcrPackAsAdmin()
        {
            ProcessStartInfo info = new ProcessStartInfo("dism.exe", "/Online /Add-Capability /CapabilityName:Language.OCR~~~ar-SA~0.0.1.0");
            info.UseShellExecute = true;
            using (Process process = Process.Start(info)) if (process != null) process.WaitForExit(120000);
        }
    }
}
