using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace NumDeck.Inti;

/// <summary>
/// Perilaku tombol aplikasi / folder seperti ikon di taskbar:
///  • belum terbuka            → dibuka (oleh pemanggil)
///  • terbuka tapi di belakang → dibawa ke depan (yang diciutkan dikembalikan)
///  • sudah di depan           → diciutkan / ditutup / dibiarkan (sesuai pilihan)
/// </summary>
internal static class Jendela
{
    /// <summary>Pilihan "kalau sudah terbuka".</summary>
    public const string Ciutkan = "ciutkan";
    public const string Tutup = "tutup";
    public const string Depan = "depan";
    public const string Baru = "baru";

    // ------------------------------------------------------------------ aplikasi
    /// <summary>true = jendela aplikasi ini ditemukan & sudah diurus (tidak perlu membuka baru).</summary>
    public static bool AlihAplikasi(string target, string perilaku)
    {
        var exe = CariExe(target);
        if (exe == null) return false;
        var nama = Path.GetFileNameWithoutExtension(exe);
        var pid = new HashSet<uint>();
        foreach (var p in Process.GetProcessesByName(nama))
        {
            try
            {
                // pastikan exe yang sama (bukan program lain dengan nama file sama)
                var jalur = p.MainModule?.FileName;
                if (jalur == null || string.Equals(jalur, exe, StringComparison.OrdinalIgnoreCase) || !File.Exists(exe)) pid.Add((uint)p.Id);
            }
            catch
            {
                pid.Add((uint)p.Id);   // proses admin: jalurnya tidak bisa dibaca, anggap sama
            }
            finally
            {
                p.Dispose();
            }
        }
        if (pid.Count == 0) return false;
        return Alih(JendelaProses(pid), perilaku);
    }

    /// <summary>Jalur exe dari target (.exe langsung, pintasan .lnk, atau nama seperti "calc.exe"). null = tidak diketahui.</summary>
    private static string? CariExe(string target)
    {
        var t = Environment.ExpandEnvironmentVariables(target.Trim().Trim('"'));
        if (t.Length == 0) return null;
        if (t.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            t = TujuanPintasan(t) ?? "";
            if (t.Length == 0) return null;
        }
        if (!t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
        if (File.Exists(t)) return t;
        if (!t.Contains('\\') && !t.Contains('/')) return t;   // mis. "calc.exe": cukup namanya
        return null;
    }

    private static string? TujuanPintasan(string lnk)
    {
        try
        {
            var tipe = Type.GetTypeFromProgID("WScript.Shell");
            if (tipe == null) return null;
            dynamic shell = Activator.CreateInstance(tipe)!;
            dynamic pintasan = shell.CreateShortcut(lnk);
            string tujuan = pintasan.TargetPath;
            return string.IsNullOrWhiteSpace(tujuan) ? null : tujuan;
        }
        catch
        {
            return null;   // aplikasi Store / pintasan khusus: tidak bisa dibaca
        }
    }

    // ------------------------------------------------------------------ folder
    /// <summary>true = jendela File Explorer untuk folder ini ditemukan & sudah diurus.</summary>
    public static bool AlihFolder(string folder, string perilaku)
    {
        var cari = Normal(folder);
        var cocok = new List<IntPtr>();
        try
        {
            var tipe = Type.GetTypeFromProgID("Shell.Application");
            if (tipe == null) return false;
            dynamic shell = Activator.CreateInstance(tipe)!;
            dynamic jendela = shell.Windows();
            int n = jendela.Count;
            for (int i = 0; i < n; i++)
            {
                try
                {
                    dynamic w = jendela.Item(i);
                    if (w == null) continue;
                    string url = w.LocationURL;
                    if (string.IsNullOrEmpty(url) || !url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) continue;
                    if (Normal(new Uri(url).LocalPath) != cari) continue;
                    long hwnd = w.HWND;
                    cocok.Add(new IntPtr(hwnd));
                }
                catch
                {
                    // jendela yang sedang ditutup, dll
                }
            }
        }
        catch
        {
            return false;
        }
        if (cocok.Count == 0) return false;
        // urutkan sesuai tumpukan jendela (paling atas dulu)
        var urut = SemuaJendela().Where(cocok.Contains).ToList();
        return Alih(urut.Count > 0 ? urut : cocok, perilaku);
    }

    private static string Normal(string p)
    {
        try { return Path.GetFullPath(p).TrimEnd('\\', '/').ToLowerInvariant(); }
        catch { return p.TrimEnd('\\', '/').ToLowerInvariant(); }
    }

    // ------------------------------------------------------------------ inti
    private static bool Alih(List<IntPtr> jendela, string perilaku)
    {
        if (jendela.Count == 0) return false;
        var depan = Akar(GetForegroundWindow());
        int i = jendela.FindIndex(h => Akar(h) == depan);
        if (i >= 0)
        {
            switch (perilaku)
            {
                case Tutup:
                    PostMessage(jendela[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                    break;
                case Depan:
                    // sudah di depan: kalau ada beberapa jendela, pindah ke jendela berikutnya (seperti taskbar)
                    if (jendela.Count > 1) KeDepan(jendela[(i + 1) % jendela.Count]);
                    break;
                default:
                    ShowWindow(jendela[i], SW_MINIMIZE);
                    break;
            }
            return true;
        }
        KeDepan(jendela[0]);
        return true;
    }

    public static void KeDepan(IntPtr h)
    {
        if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
        else ShowWindow(h, SW_SHOW);
        // Windows hanya mengizinkan pindah jendela dari program yang baru menerima masukan:
        // kirim satu tombol "kosong" (kode 0x07, tidak dipakai apa pun) lebih dulu.
        Pelaksana.KirimTombol(0x07, false, true);
        Pelaksana.KirimTombol(0x07, false, false);
        if (SetForegroundWindow(h)) return;
        // cara cadangan: tempelkan antrean masukan ke jendela yang sedang di depan
        var fg = GetForegroundWindow();
        uint idFg = GetWindowThreadProcessId(fg, out _);
        uint idKita = GetCurrentThreadId();
        if (idFg != 0 && idFg != idKita && AttachThreadInput(idKita, idFg, true))
        {
            BringWindowToTop(h);
            SetForegroundWindow(h);
            AttachThreadInput(idKita, idFg, false);
        }
    }

    /// <summary>Jendela utama milik proses-proses ini, urut dari yang paling atas.</summary>
    private static List<IntPtr> JendelaProses(HashSet<uint> pid) =>
        SemuaJendela().Where(h =>
        {
            GetWindowThreadProcessId(h, out uint p);
            return pid.Contains(p);
        }).ToList();

    /// <summary>Semua jendela biasa (yang tampil di taskbar), urut dari paling atas.</summary>
    private static List<IntPtr> SemuaJendela()
    {
        var hasil = new List<IntPtr>();
        EnumWindows((h, _) =>
        {
            if (JendelaBiasa(h)) hasil.Add(h);
            return true;
        }, IntPtr.Zero);
        return hasil;
    }

    private static bool JendelaBiasa(IntPtr h)
    {
        if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER) != IntPtr.Zero) return false;
        if (GetWindowTextLength(h) == 0) return false;
        long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
        if ((ex & WS_EX_TOOLWINDOW) != 0) return false;
        if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int tersembunyi, sizeof(int)) == 0 && tersembunyi != 0) return false;
        var kelas = new StringBuilder(64);
        GetClassName(h, kelas, kelas.Capacity);
        var k = kelas.ToString();
        return k is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd");
    }

    private static IntPtr Akar(IntPtr h) => h == IntPtr.Zero ? h : GetAncestor(h, GA_ROOTOWNER);

    // ------------------------------------------------------------------ Win32
    private const int SW_SHOW = 5, SW_MINIMIZE = 6, SW_RESTORE = 9;
    private const uint WM_CLOSE = 0x0010;
    private const uint GW_OWNER = 4;
    private const uint GA_ROOTOWNER = 3;
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x00000080;
    private const int DWMWA_CLOAKED = 14;

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
}
