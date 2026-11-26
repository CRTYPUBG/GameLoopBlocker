using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace GameLoopBlocker
{
    public enum LogLevel { Info, Ok, Warn }

    /// <summary>
    /// Engelle.ps1 / GeriAl.ps1 mantığının C# karşılığı.
    /// UI'dan bağımsız tutuldu: tek sorumluluğu sistem değişikliklerini uygulamak/geri almak.
    /// </summary>
    public class Blocker
    {
        private static readonly string[] NewExe =
        {
            "GameLoop.exe", "GameLoopLauncher.exe", "GameLoopAssistant.exe", "GameLoopAssistantToast.exe",
            "GameLoopInstaller.exe", "GameLoopUpdate.exe", "GameLoopService.exe", "GameLoopDldSvr.exe",
            "GameLoopEmulator.exe", "GameLoopVm.exe", "GameLoopVfs.exe",
            "GLABoxSVC.exe", "GLABoxManage.exe", "GLABoxHeadless.exe",
            "com_tencent_gameloop_silent_update_up_client_0b614910774666bb9a9828e889169dd8.exe"
        };

        private const string BlockedDebugger = @"C:\Windows\System32\GameLoopUpdateBlocked.exe";
        private const string IfeoPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options";
        private const string AppMarketKey = @"SOFTWARE\WOW6432Node\Tencent\MobileGamePC\AppMarket";
        private const string Everyone = "*S-1-1-0";
        private const string DenyRights = "(OI)(CI)(WD,AD,WEA,WA,D,DC)";
        private const string FwRuleName = "GameLoop TUpdate engeli";
        private const string FwRulePrefix = "GameLoop sessiz guncelleme engeli";

        private readonly Action<string, LogLevel> _log;

        public Blocker(Action<string, LogLevel> log)
        {
            _log = log;
        }

        private static string ProgramFiles
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); }
        }

        private static string[] NewInstallDirs
        {
            get
            {
                return new[]
                {
                    Path.Combine(ProgramFiles, @"Tencent\GameLoop"),
                    Path.Combine(ProgramFiles, @"Tencent\GameAssist")
                };
            }
        }

        // ---------- Durum ----------

        public static bool IsBlocked()
        {
            try
            {
                using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = hklm.OpenSubKey(IfeoPath + @"\GameLoop.exe"))
                {
                    return k != null && string.Equals(k.GetValue("Debugger") as string, BlockedDebugger,
                        StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        // ---------- Engelle ----------

        public void Apply()
        {
            string appMarketDir = GetAppMarketDir();
            string tupdate = Path.Combine(appMarketDir, @"GF186\TUpdate.exe");

            if (File.Exists(Path.Combine(appMarketDir, "AppMarket.exe")))
                _log("Eski GameLoop bulundu: " + appMarketDir, LogLevel.Ok);
            else
                _log("Eski GameLoop (AppMarket) bulunamadı. Engelleme yine de uygulanacak.", LogLevel.Warn);

            _log("1) GameLoop süreçleri kapatılıyor", LogLevel.Info);
            KillProcesses();
            _log("Tamam", LogLevel.Ok);

            _log("2) Yeni sürümün çalışması engelleniyor", LogLevel.Info);
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var ifeo = hklm.OpenSubKey(IfeoPath, true))
            {
                foreach (var exe in NewExe)
                {
                    using (var k = ifeo.CreateSubKey(exe))
                        k.SetValue("Debugger", BlockedDebugger, RegistryValueKind.String);
                }
            }
            _log(NewExe.Length + " dosya engellendi", LogLevel.Ok);

            _log("3) Yeni sürümün servisi kaldırılıyor", LogLevel.Info);
            if (Run("sc.exe", "query GameLoopService") == 0)
            {
                Run("sc.exe", "stop GameLoopService");
                Run("sc.exe", "delete GameLoopService");
                _log("GameLoopService silindi", LogLevel.Ok);
            }
            else
            {
                _log("Servis yok", LogLevel.Ok);
            }

            _log("4) Yeni sürümün kurulum klasörü kilitleniyor", LogLevel.Info);
            foreach (var dir in NewInstallDirs)
            {
                // Önce eski deny kuralını temizle ki tekrar çalıştırınca birikmesin.
                if (Directory.Exists(dir))
                    Run("icacls.exe", Quote(dir) + " /remove:d " + Everyone);
                Directory.CreateDirectory(dir);
                Run("icacls.exe", Quote(dir) + " /deny " + Quote(Everyone + ":" + DenyRights));
                _log("Kilitlendi: " + dir, LogLevel.Ok);
            }

            _log("5) Eski sürümün kendi güncelleyicisi kapatılıyor", LogLevel.Info);
            if (File.Exists(tupdate))
            {
                if (File.Exists(tupdate + ".disabled")) File.Delete(tupdate + ".disabled");
                File.Move(tupdate, tupdate + ".disabled");
                _log("TUpdate.exe devre dışı", LogLevel.Ok);
            }
            else if (File.Exists(tupdate + ".disabled"))
            {
                _log("TUpdate.exe zaten devre dışı", LogLevel.Ok);
            }
            else
            {
                _log("TUpdate.exe bulunamadı", LogLevel.Warn);
            }

            RemoveFirewallRules(n => n == FwRuleName);
            AddFirewallBlockRule(FwRuleName, tupdate);
            _log("Güvenlik duvarı kuralı eklendi", LogLevel.Ok);

            _log("TAMAMLANDI. Artık GameLoop'u açabilirsiniz, yeni sürüm kurulmayacak.", LogLevel.Ok);
        }

        // ---------- Geri Al ----------

        public void Revert(bool final = true)
        {
            _log("1) Çalıştırma engelleri kaldırılıyor", LogLevel.Info);
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var ifeo = hklm.OpenSubKey(IfeoPath, true))
            {
                foreach (var exe in NewExe)
                {
                    try { ifeo.DeleteSubKeyTree(exe, false); } catch { }
                }
            }
            _log("Tamam", LogLevel.Ok);

            _log("2) Klasör kilitleri kaldırılıyor", LogLevel.Info);
            foreach (var dir in NewInstallDirs)
            {
                if (Directory.Exists(dir))
                    Run("icacls.exe", Quote(dir) + " /remove:d " + Everyone);
            }
            Run("icacls.exe", Quote(Path.Combine(ProgramFiles, "Tencent")) + " /remove:d " + Everyone);
            _log("Tamam", LogLevel.Ok);

            _log("3) Eski güncelleyici geri getiriliyor", LogLevel.Info);
            string tupdate = Path.Combine(GetAppMarketDir(), @"GF186\TUpdate.exe");
            if (File.Exists(tupdate + ".disabled"))
            {
                if (File.Exists(tupdate)) File.Delete(tupdate);
                File.Move(tupdate + ".disabled", tupdate);
                _log("TUpdate.exe geri getirildi", LogLevel.Ok);
            }
            else
            {
                _log("TUpdate.exe.disabled yok, atlandı", LogLevel.Info);
            }

            _log("4) Güvenlik duvarı kuralları siliniyor", LogLevel.Info);
            RemoveFirewallRules(n => n == FwRuleName || n.StartsWith(FwRulePrefix, StringComparison.OrdinalIgnoreCase));
            _log("Tamam", LogLevel.Ok);

            if (final)
            {
                _log("Tüm değişiklikler geri alındı. GameLoop artık normal şekilde güncellenebilir.", LogLevel.Ok);
                _log("Not: Güncelleme sessizdir. GameLoop açıldığında arka planda yeni sürümü kurar.", LogLevel.Warn);
            }
        }

        // ---------- Yardımcılar ----------

        private static string GetAppMarketDir()
        {
            try
            {
                using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = hklm.OpenSubKey(AppMarketKey))
                {
                    var path = k == null ? null : k.GetValue("InstallPath") as string;
                    if (!string.IsNullOrWhiteSpace(path)) return path;
                }
            }
            catch { }
            return Path.Combine(ProgramFiles, @"TxGameAssistant\AppMarket");
        }

        private static void KillProcesses()
        {
            var names = new List<string>();
            foreach (var exe in NewExe) names.Add(Path.GetFileNameWithoutExtension(exe));
            names.Add("TUpdate");
            names.Add("AppMarket");

            foreach (var name in names)
            {
                foreach (var p in Process.GetProcessesByName(name))
                {
                    try { p.Kill(); } catch { }
                    p.Dispose();
                }
            }
        }

        internal static int Run(string file, string args)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var p = Process.Start(psi))
            {
                p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        internal static string Quote(string s)
        {
            return "\"" + s + "\"";
        }

        // Windows Firewall COM API: PowerShell/netsh'e bağımlı olmadan joker karakterli silmeyi de destekler.
        private static dynamic NewPolicy()
        {
            return Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
        }

        private static void AddFirewallBlockRule(string name, string program)
        {
            dynamic rule = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule"));
            rule.Name = name;
            rule.ApplicationName = program;
            rule.Direction = 2;   // NET_FW_RULE_DIR_OUT
            rule.Action = 0;      // NET_FW_ACTION_BLOCK
            rule.Profiles = 0x7FFFFFFF; // tüm profiller
            rule.Enabled = true;
            NewPolicy().Rules.Add(rule);
        }

        private static void RemoveFirewallRules(Func<string, bool> match)
        {
            dynamic policy = NewPolicy();
            var names = new List<string>();
            foreach (dynamic rule in policy.Rules)
            {
                string n = rule.Name;
                if (n != null && match(n)) names.Add(n);
            }
            foreach (var n in names) policy.Rules.Remove(n);
        }
    }
}
