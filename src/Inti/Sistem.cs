using Microsoft.Win32;

namespace NumDeck.Inti;

/// <summary>Hal-hal Windows: mulai bersama Windows, daftar aplikasi terpasang.</summary>
public static class Sistem
{
    private const string KunciRun = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string NamaRun = "NumDeck";

    /// <summary>
    /// Atur cara NumDeck ikut menyala bersama Windows.
    /// admin = lewat Task Scheduler dengan hak admin (tanpa pertanyaan UAC tiap login),
    /// selain itu lewat registry "Run" seperti biasa.
    /// </summary>
    public static void AturAutoStart(bool mulai, bool admin)
    {
        if (admin)
        {
            AturMulaiBersamaWindows(false);                 // jangan dobel
            if (SayaAdmin) PasangTugasAdmin(mulai);
            return;
        }
        AturMulaiBersamaWindows(mulai);
        if (SayaAdmin && AdaTugasAdmin()) HapusTugasAdmin(false);
    }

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

    // ------------------------------------------------------------------ mode admin (Task Scheduler)
    public const string NamaTugas = "NumDeck Admin";

    /// <summary>File penanda: NumDeck dibuka manual (bukan saat login), jadi jendelanya ditampilkan.</summary>
    public static string FileTampil => Path.Combine(Setelan.FolderData, "tampilkan.flag");

    /// <summary>
    /// Daftarkan tugas "NumDeck Admin" (jalan dengan hak tertinggi tanpa pertanyaan UAC).
    /// saatLogin = ikut menyala saat Windows login. Harus dipanggil dari NumDeck yang sudah admin.
    /// </summary>
    public static bool PasangTugasAdmin(bool saatLogin)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return false;
            using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            var pengguna = System.Security.SecurityElement.Escape(id.Name) ?? "";
            var pemicu = saatLogin
                ? $"<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{pengguna}</UserId><Delay>PT3S</Delay></LogonTrigger></Triggers>"
                : "<Triggers />";
            var xml = $"""
                <?xml version="1.0" encoding="UTF-16"?>
                <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
                  <RegistrationInfo><Description>NumDeck dengan hak administrator (dibuat dari Pengaturan NumDeck).</Description></RegistrationInfo>
                  {pemicu}
                  <Principals><Principal id="Author"><UserId>{pengguna}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
                  <Settings>
                    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                    <AllowHardTerminate>true</AllowHardTerminate>
                    <StartWhenAvailable>false</StartWhenAvailable>
                    <AllowStartOnDemand>true</AllowStartOnDemand>
                    <Enabled>true</Enabled>
                    <Hidden>false</Hidden>
                    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                    <Priority>4</Priority>
                  </Settings>
                  <Actions Context="Author"><Exec><Command>{System.Security.SecurityElement.Escape(exe)}</Command><Arguments>--admin --tugas</Arguments></Exec></Actions>
                </Task>
                """;
            var file = Path.Combine(Path.GetTempPath(), "numdeck-tugas.xml");
            File.WriteAllText(file, xml, System.Text.Encoding.Unicode);
            try
            {
                return Schtasks($"/Create /TN \"{NamaTugas}\" /XML \"{file}\" /F", false) == 0;
            }
            finally
            {
                try { File.Delete(file); } catch { }
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Hapus tugas admin. mintaIzin = NumDeck bukan admin: tampilkan pertanyaan UAC.</summary>
    /// <returns>0 = terhapus, -1 = izin ditolak / gagal dijalankan, lainnya = tugasnya memang tidak ada.</returns>
    public static int HapusTugasAdmin(bool mintaIzin) => Schtasks($"/Delete /TN \"{NamaTugas}\" /F", mintaIzin);

    public static bool AdaTugasAdmin() => Schtasks($"/Query /TN \"{NamaTugas}\"", false) == 0;

    /// <summary>Jalankan NumDeck admin lewat tugasnya (tanpa pertanyaan UAC).</summary>
    public static bool JalankanTugasAdmin() => Schtasks($"/Run /TN \"{NamaTugas}\"", false) == 0;

    private static int Schtasks(string argumen, bool mintaIzin)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("schtasks.exe", argumen)
            {
                CreateNoWindow = true,
                WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
                UseShellExecute = mintaIzin,
            };
            if (mintaIzin) psi.Verb = "runas";
            using var p = System.Diagnostics.Process.Start(psi);
            if (p == null) return -1;
            if (!p.WaitForExit(15000)) return -1;
            return p.ExitCode;
        }
        catch
        {
            return -1;   // mis. pertanyaan UAC ditolak
        }
    }

    /// <summary>Program yang selalu berjalan sebagai admin (Task Manager, Registry Editor, konsol .msc).</summary>
    public static bool PerluAdmin(string target)
    {
        if (string.IsNullOrWhiteSpace(target)) return false;
        var t = Environment.ExpandEnvironmentVariables(target.Trim().Trim('"'));
        var nama = Path.GetFileName(t).ToLowerInvariant();
        return nama is "taskmgr.exe" or "regedit.exe" or "mmc.exe" || nama.EndsWith(".msc");
    }

    /// <summary>NumDeck sedang berjalan sebagai administrator.</summary>
    public static bool SayaAdmin { get; } = CekSayaAdmin();

    private static bool CekSayaAdmin()
    {
        try
        {
            using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Program ini berjalan lebih tinggi dari NumDeck (admin)? Tokennya tidak boleh dibuka = ya.</summary>
    public static bool ProsesAdmin(uint pid)
    {
        var h = OpenProcess(0x1000, false, pid);       // PROCESS_QUERY_LIMITED_INFORMATION
        if (h == IntPtr.Zero) return false;
        try
        {
            if (!OpenProcessToken(h, 0x0008, out var token)) return true;   // TOKEN_QUERY ditolak
            try
            {
                return GetTokenInformation(token, 20, out int naik, sizeof(int), out _) && naik != 0;   // TokenElevation
            }
            finally
            {
                CloseHandle(token);
            }
        }
        finally
        {
            CloseHandle(h);
        }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint akses, bool warisi, uint pid);
    [System.Runtime.InteropServices.DllImport("advapi32.dll")] private static extern bool OpenProcessToken(IntPtr proses, uint akses, out IntPtr token);
    [System.Runtime.InteropServices.DllImport("advapi32.dll")] private static extern bool GetTokenInformation(IntPtr token, int kelas, out int nilai, int panjang, out int hasil);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);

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
