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

    /// <summary>Pintasan di menu Start (untuk pilihan "Buka aplikasi" tanpa mencari exe).</summary>
    public static List<AplikasiTerpasang> DaftarAplikasi()
    {
        var folder = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
        };
        var hasil = new Dictionary<string, AplikasiTerpasang>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in folder)
        {
            if (string.IsNullOrEmpty(f) || !Directory.Exists(f)) continue;
            IEnumerable<string> file;
            try { file = Directory.EnumerateFiles(f, "*.lnk", SearchOption.AllDirectories); }
            catch { continue; }
            foreach (var lnk in file)
            {
                var nama = Path.GetFileNameWithoutExtension(lnk);
                var kecil = nama.ToLowerInvariant();
                if (kecil.Contains("uninstall") || kecil.Contains("hapus instal") || kecil.Contains("readme") || kecil.Contains("help")) continue;
                hasil.TryAdd(nama, new AplikasiTerpasang(nama, lnk));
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
