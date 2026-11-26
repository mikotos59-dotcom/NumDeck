using Microsoft.Win32;

namespace NumDeck.Inti;

/// <summary>Hal-hal Windows: mulai bersama Windows, daftar aplikasi terpasang.</summary>
public static class Sistem
{
    private const string KunciRun = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string NamaRun = "NumDeck";

    public static void AturMulaiBersamaWindows(bool nyala)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(KunciRun, true) ?? Registry.CurrentUser.CreateSubKey(KunciRun);
            if (nyala)
            {
                var exe = Environment.ProcessPath ?? "";
                if (exe.Length > 0) k.SetValue(NamaRun, $"\"{exe}\" --latar");
            }
            else
            {
                k.DeleteValue(NamaRun, false);
            }
        }
        catch
        {
            // tidak boleh membuat aplikasi gagal
        }
    }

    public sealed record AplikasiTerpasang(string Nama, string Jalur);

    private static readonly object kunciDaftar = new();
    private static Task<List<AplikasiTerpasang>>? daftar;

    private static string FileDaftar => Path.Combine(Setelan.FolderData, "aplikasi.json");

    /// <summary>
    /// Daftar aplikasi (dipindai SEKALI lalu disimpan; dibuka lagi = langsung muncul).
    /// pindaiUlang = paksa cari ulang (tombol 🔄).
    /// </summary>
    public static Task<List<AplikasiTerpasang>> DaftarAplikasi(bool pindaiUlang = false)
    {
        lock (kunciDaftar)
        {
            if (daftar != null && !pindaiUlang && !daftar.IsFaulted) return daftar;
            if (!pindaiUlang)
            {
                var tersimpan = BacaTersimpan();
                if (tersimpan != null) return daftar = Task.FromResult(tersimpan);
            }
            daftar = Task.Run(() =>
            {
                var hasil = Pindai();
                Simpan(hasil);
                return hasil;
            });
            return daftar;
        }
    }

    private static List<AplikasiTerpasang>? BacaTersimpan()
    {
        try
        {
            if (!File.Exists(FileDaftar)) return null;
            var isi = System.Text.Json.JsonSerializer.Deserialize<List<AplikasiTerpasang>>(File.ReadAllText(FileDaftar));
            return isi is { Count: > 0 } ? isi : null;
        }
        catch
        {
            return null;
        }
    }

    private static void Simpan(List<AplikasiTerpasang> isi)
    {
        try
        {
            Directory.CreateDirectory(Setelan.FolderData);
            File.WriteAllText(FileDaftar, System.Text.Json.JsonSerializer.Serialize(isi));
        }
        catch
        {
            // tidak apa-apa: lain kali dipindai lagi
        }
    }

    /// <summary>Aplikasi bawaan Windows yang tidak selalu ada di menu Start.</summary>
    private static readonly (string Nama, string Exe)[] bawaanWindows =
    {
        ("Task Manager (Windows)", "Taskmgr.exe"),
        ("Command Prompt (Windows)", "cmd.exe"),
        ("PowerShell (Windows)", @"WindowsPowerShell\v1.0\powershell.exe"),
        ("Control Panel (Windows)", "control.exe"),
        ("Registry Editor (Windows)", @"..\regedit.exe"),
        ("Device Manager (Windows)", "devmgmt.msc"),
        ("Disk Management (Windows)", "diskmgmt.msc"),
    };

    private static List<AplikasiTerpasang> Pindai()
    {
        var hasil = new Dictionary<string, AplikasiTerpasang>(StringComparer.OrdinalIgnoreCase);
        var sys = Environment.SystemDirectory;
        foreach (var (nama, exe) in bawaanWindows)
        {
            var jalur = Path.GetFullPath(Path.Combine(sys, exe));
            if (File.Exists(jalur)) hasil.TryAdd(nama, new AplikasiTerpasang(nama, jalur));
        }
        var folder = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        };
        // folder yang tidak boleh dibuka dilewati (dulu ini membuat daftar "memuat" terus)
        var opsi = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System };
        foreach (var f in folder)
        {
            if (string.IsNullOrEmpty(f) || !Directory.Exists(f)) continue;
            try
            {
                foreach (var lnk in Directory.EnumerateFiles(f, "*.lnk", opsi))
                {
                    var nama = Path.GetFileNameWithoutExtension(lnk);
                    var kecil = nama.ToLowerInvariant();
                    if (kecil.Contains("uninstall") || kecil.Contains("hapus instal") || kecil.Contains("readme") || kecil.Contains("help")) continue;
                    hasil.TryAdd(nama, new AplikasiTerpasang(nama, lnk));
                }
            }
            catch
            {
                // lanjut ke folder berikutnya
            }
        }
        return hasil.Values.OrderBy(a => a.Nama, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Nama program yang sedang berjalan & punya jendela (untuk daftar "jangan disentuh").</summary>
    public static List<string> ProgramBerjalan()
    {
        var hasil = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in System.Diagnostics.Process.GetProcesses())
        {
            try
            {
                if (p.MainWindowHandle != IntPtr.Zero) hasil.Add(p.ProcessName + ".exe");
            }
            catch { }
            finally { p.Dispose(); }
        }
        return hasil.ToList();
    }
}
