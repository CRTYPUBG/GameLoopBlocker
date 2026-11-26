using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace GameLoopBlocker
{
    /// <summary>
    /// Gameloop_clean_uninstall.bat'in C# karşılığı + sonunda "gerçekten silindi mi" doğrulaması.
    /// </summary>
    public class Uninstaller
    {
        private static readonly string[] ProcessNames =
        {
            "androidemulator", "AndroidEmulatorEn", "AndroidEmulatorEx", "AndroidRenderer", "aow_exe",
            "appmarket", "GameLoader", "TSettingCenter", "adb", "cef_frame_demo", "cef_frame_render",
            "TBSWebRenderer", "syzs_dl_svr", "tensafe_1", "tensafe_2", "tencentdl", "txplatform",
            "QMEmulatorService", "TitanService", "ProjectTitan", "TP3Helper",
            "GameLoop", "GameLoopLauncher", "GameLoopAssistant", "GameLoopAssistantToast", "GameLoopInstaller",
            "GameLoopUpdate", "GameLoopService", "GameLoopDldSvr", "GameLoopEmulator", "GameLoopVm",
            "GameLoopVfs", "GLABoxSVC", "GLABoxManage", "GLABoxHeadless", "TUpdate"
        };

        private static readonly string[] Services =
            { "aow_drv", "Tensafe", "QMEmulatorService", "TitanService", "GameLoopService" };

        private struct RegItem
        {
            public RegistryHive Hive;
            public string Path;
            public RegItem(RegistryHive h, string p) { Hive = h; Path = p; }
            public override string ToString()
            {
                return (Hive == RegistryHive.CurrentUser ? "HKCU\\" : "HKLM\\") + Path;
            }
        }

        private readonly Action<string, LogLevel> _log;

        public Uninstaller(Action<string, LogLevel> log)
        {
            _log = log;
        }

        private static List<RegItem> RegistryItems()
        {
            var l = new List<RegItem>
            {
                new RegItem(RegistryHive.CurrentUser, @"Software\Tencent"),
                new RegItem(RegistryHive.CurrentUser, @"Software\Tencent Games"),
                new RegItem(RegistryHive.CurrentUser, @"Software\AndroidTbox"),
                new RegItem(RegistryHive.LocalMachine, @"SOFTWARE\Tencent"),
                new RegItem(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Tencent"),
                new RegItem(RegistryHive.LocalMachine, @"SOFTWARE\Classes\TencentMobileGameAssistant"),
                new RegItem(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\MobileGamePC"),
                new RegItem(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\MobileGamePC")
            };
            foreach (var s in Services)
                l.Add(new RegItem(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\" + s));
            return l;
        }

        private static List<string> Folders()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roam = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            var l = new List<string>
            {
                @"C:\Gameloop",
                Path.Combine(pf, "TxGameAssistant"),
                Path.Combine(pf86, "TxGameAssistant"),
                Path.Combine(pf, @"Tencent\GameLoop"),   // engelleyicinin oluşturduğu boş klasörler
                Path.Combine(pf, @"Tencent\GameAssist"),
                Path.Combine(pd, "Tencent"),
                Path.Combine(local, "Tencent"),
                Path.Combine(roam, "Tencent"),
                Path.Combine(local, "AndroidTbox"),
                Path.Combine(local, @"Temp\TxGameDownload")
            };
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed) continue;
                l.Add(Path.Combine(d.Name, "TxGameAssistant"));
                l.Add(Path.Combine(d.Name, "Gameloop"));
            }
            // Büyük/küçük harf farkıyla aynı yol iki kez gelmesin.
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return l.FindAll(x => seen.Add(x));
        }

        private static List<string> DriverFiles()
        {
            string drivers = Path.Combine(Environment.SystemDirectory, "drivers");
            var l = new List<string>();
            try
            {
                if (Directory.Exists(drivers))
                    l.AddRange(Directory.GetFiles(drivers, "aow_drv*.sys"));
            }
            catch { }
            return l;
        }

        // ---------- Ana akış ----------

        /// <returns>Doğrulamada kalan kalıntı sayısı</returns>
        public int Run()
        {
            _log("0) Güncelleme engelleri kaldırılıyor (yeniden kurulumun çalışması için)", LogLevel.Info);
            try { new Blocker(_log).Revert(false); }
            catch (Exception ex) { _log("Engeller kaldırılamadı: " + ex.Message, LogLevel.Warn); }

            _log("1) Süreçler kapatılıyor", LogLevel.Info);
            KillAll();
            _log("Tamam", LogLevel.Ok);

            _log("2) Servis ve sürücüler siliniyor", LogLevel.Info);
            foreach (var s in Services)
            {
                Blocker.Run("sc.exe", "stop " + s);
                Blocker.Run("sc.exe", "delete " + s);
            }
            _log("Tamam", LogLevel.Ok);

            _log("3) Registry kalıntıları siliniyor", LogLevel.Info);
            foreach (var r in RegistryItems())
            {
                if (!RegExists(r)) continue;
                if (DeleteReg(r)) _log("Silindi: " + r, LogLevel.Ok);
                else _log("Silinemedi: " + r, LogLevel.Warn);
            }

            _log("4) Klasörler siliniyor", LogLevel.Info);
            foreach (var d in Folders())
            {
                if (!Directory.Exists(d)) continue;
                KillAll(); // kilitleyen süreç geri açılmış olabilir
                if (DeleteDir(d)) _log("Silindi: " + d, LogLevel.Ok);
                else _log("Silinemedi (kilitli): " + d, LogLevel.Warn);
            }
            string tencentRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tencent");
            try
            {
                if (Directory.Exists(tencentRoot) && Directory.GetFileSystemEntries(tencentRoot).Length == 0)
                    Directory.Delete(tencentRoot);
            }
            catch { }
            foreach (var f in DriverFiles())
            {
                try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); _log("Silindi: " + f, LogLevel.Ok); }
                catch { _log("Silinemedi: " + f, LogLevel.Warn); }
            }

            _log("5) Driver store temizleniyor", LogLevel.Info);
            foreach (var pkg in FindDriverPackages())
            {
                int code = Blocker.Run("pnputil.exe", "/delete-driver " + pkg + " /uninstall /force");
                _log((code == 0 ? "Driver paketi silindi: " : "Driver paketi silinemedi: ") + pkg,
                    code == 0 ? LogLevel.Ok : LogLevel.Warn);
            }

            _log("6) GPU shader önbelleği ve geçici dosyalar temizleniyor", LogLevel.Info);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string pdata = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            foreach (var c in new[]
            {
                Path.Combine(local, @"NVIDIA\DXCache"), Path.Combine(local, @"NVIDIA\GLCache"),
                Path.Combine(pdata, @"NVIDIA Corporation\NV_Cache"),
                Path.Combine(local, @"AMD\DxCache"), Path.Combine(local, @"AMD\GLCache"),
                Path.Combine(local, "D3DSCache")
            })
            {
                try { if (Directory.Exists(c)) Directory.Delete(c, true); } catch { }
            }
            EmptyDir(Path.GetTempPath());
            EmptyDir(Path.Combine(Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows", "Temp"));
            _log("Tamam", LogLevel.Ok);

            return Verify();
        }

        // ---------- Doğrulama ----------

        private int Verify()
        {
            _log("7) Doğrulama: her şey yeniden kontrol ediliyor", LogLevel.Info);
            var left = new List<string>();

            foreach (var d in Folders()) if (Directory.Exists(d)) left.Add("Klasör: " + d);
            foreach (var r in RegistryItems()) if (RegExists(r)) left.Add("Registry: " + r);
            foreach (var f in DriverFiles()) left.Add("Sürücü dosyası: " + f);
            foreach (var p in FindDriverPackages()) left.Add("Driver paketi: " + p);
            foreach (var n in ProcessNames)
            {
                var ps = Process.GetProcessesByName(n);
                if (ps.Length > 0) left.Add("Çalışan süreç: " + n);
                foreach (var p in ps) p.Dispose();
            }

            if (left.Count == 0)
            {
                _log("Kalıntı bulunamadı. GameLoop tamamen silindi.", LogLevel.Ok);
                _log("Şimdi bilgisayarı yeniden başlat, sonra kurulumu yönetici olarak yap (mümkünse D:\\Gameloop).", LogLevel.Warn);
            }
            else
            {
                _log(left.Count + " kalıntı kaldı:", LogLevel.Warn);
                foreach (var l in left) _log("  " + l, LogLevel.Warn);
                _log("Bilgisayarı yeniden başlat ve 'Tam Sil'e bir kez daha bas. Kilitli kalan her şey o zaman gider.", LogLevel.Warn);
            }
            return left.Count;
        }

        // ---------- Yardımcılar ----------

        private static void KillAll()
        {
            foreach (var n in ProcessNames)
            {
                foreach (var p in Process.GetProcessesByName(n))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                    p.Dispose();
                }
            }
        }

        private static bool RegExists(RegItem r)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(r.Hive, RegistryView.Registry64))
                using (var k = b.OpenSubKey(r.Path))
                    return k != null;
            }
            catch { return false; }
        }

        private static bool DeleteReg(RegItem r)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(r.Hive, RegistryView.Registry64))
                    b.DeleteSubKeyTree(r.Path, false);
            }
            catch { }
            if (!RegExists(r)) return true;
            // Yetki sorunu olursa reg.exe ile bir kez daha dene.
            Blocker.Run("reg.exe", "delete " + Blocker.Quote(r.ToString()) + " /f /reg:64");
            return !RegExists(r);
        }

        private static void StripAttributes(string path)
        {
            try
            {
                foreach (var e in Directory.EnumerateFileSystemEntries(path, "*", SearchOption.AllDirectories))
                {
                    try { File.SetAttributes(e, FileAttributes.Normal); } catch { }
                }
            }
            catch { }
        }

        private static bool DeleteDir(string path)
        {
            for (int i = 0; i < 3 && Directory.Exists(path); i++)
            {
                try { StripAttributes(path); Directory.Delete(path, true); } catch { }
                if (!Directory.Exists(path)) break;

                // Sahiplik/izin kaynaklıysa sahipliği al, yönetici grubuna tam yetki ver, sonra sil.
                Blocker.Run("takeown.exe", "/f " + Blocker.Quote(path) + " /r /d y");
                Blocker.Run("icacls.exe", Blocker.Quote(path) + " /grant *S-1-5-32-544:F /t /c /q");
                Blocker.Run("cmd.exe", "/c rd /s /q " + Blocker.Quote(path));
                Thread.Sleep(700);
            }
            return !Directory.Exists(path);
        }

        private static void EmptyDir(string path)
        {
            if (!Directory.Exists(path)) return;
            try
            {
                foreach (var f in Directory.GetFiles(path))
                    try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { }
                foreach (var d in Directory.GetDirectories(path))
                    try { Directory.Delete(d, true); } catch { }
            }
            catch { }
        }

        // pnputil çıktısı Windows diline göre değişir (Türkçe'de "Yayımlanan Ad" gibi),
        // o yüzden etiketlere değil, boş satırla ayrılan bloklara ve "oemNN.inf" desenine bakıyoruz.
        private static List<string> FindDriverPackages()
        {
            var result = new List<string>();
            try
            {
                var psi = new ProcessStartInfo("pnputil.exe", "/enum-drivers")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                string text;
                using (var p = Process.Start(psi))
                {
                    text = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                }
                foreach (var block in Regex.Split(text, @"\r?\n\s*\r?\n"))
                {
                    if (!Regex.IsMatch(block, "aow|tencent|gameloop|androidemulator", RegexOptions.IgnoreCase)) continue;
                    var m = Regex.Match(block, @"oem\d+\.inf", RegexOptions.IgnoreCase);
                    if (m.Success && !result.Contains(m.Value.ToLowerInvariant()))
                        result.Add(m.Value.ToLowerInvariant());
                }
            }
            catch { }
            return result;
        }
    }
}
