using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NumDeck.Inti;

/// <summary>
/// Penangkap tombol keyboard (low-level hook) — jantung NumDeck.
///
/// Aturan:
///  • Tombol numpad dikenali dari kode fisiknya (scancode), jadi tidak terpengaruh keadaan NumLock.
///    Enter / + / − / dll di keyboard utama tidak pernah disentuh.
///  • Ketuk NumLock      → ganti Mode 1 ⇄ Mode 2 (lampu ikut berganti).
///  • Tahan NumLock + tombol numpad → Lapis "Tahan NumLock" (lampu tidak berubah).
///  • Tahan NumLock + tombol lain   → tombol itu normal, mode tidak berganti.
///  • Tahan NumLock ≥ 2 detik sendirian → NumDeck tidur / bangun (numpad jadi angka biasa).
///  • Program di daftar "jangan disentuh" sedang aktif → NumDeck diam.
///
/// Berjalan di thread sendiri dengan antrean pesan sendiri, supaya tidak pernah tersendat
/// walau jendela NumDeck sedang sibuk.
/// </summary>
public sealed class Kait : IDisposable
{
    private readonly Setelan setelan;
    private readonly Pelaksana pelaksana;
    private Thread? thread;
    private uint idThread;
    private IntPtr kait = IntPtr.Zero;
    private Win32.LowLevelKeyboardProc? proc;   // disimpan supaya tidak dibuang oleh GC

    // keadaan NumLock
    private volatile bool numLockNyala;
    private bool numLockDitahan;
    private bool adaTombolLain;
    private long waktuTekanNumLock;
    private long waktuNumLockTerakhir;

    /// <summary>Jeda terlama antar "ulang otomatis" keyboard. Lebih dari ini = tekanan baru (lepas sebelumnya terlewat).</summary>
    private const long BATAS_ULANG = 1200;

    /// <summary>Waktu sinyal turun terakhir tiap tombol numpad (untuk mengenali lepas yang terlewat).</summary>
    private readonly Dictionary<string, long> terakhir = new();

    /// <summary>Tombol numpad yang sedang ditahan & apa yang dikerjakan saat ditekan.</summary>
    private readonly Dictionary<string, Tekanan> ditekan = new();

    private sealed record Tekanan(Aksi? Aksi, int VkPengganti)
    {
        /// <summary>Jendela di depan saat tombol ditekan (untuk mendeteksi tombol "tersangkut").</summary>
        public IntPtr Depan { get; init; } = Win32.GetForegroundWindow();
    }

    private readonly object kunciKeadaan = new();

    /// <summary>
    /// Dipanggil berkala. Kalau tombol membuka jendela admin (mis. Task Manager), Windows tidak mengirim
    /// sinyal "dilepas" ke NumDeck, sehingga tombolnya terlihat ditahan terus. Tombol yang sudah tidak
    /// mengirim ulang-otomatis lebih dari 1,2 detik DAN jendela depannya sudah berganti dianggap dilepas.
    /// </summary>
    public void CekTersangkut()
    {
        lock (kunciKeadaan)
        {
            if (ditekan.Count == 0) return;
            long kini = Environment.TickCount64;
            var depan = Win32.GetForegroundWindow();
            foreach (var id in ditekan.Keys.ToList())
            {
                var t = ditekan[id];
                long akhir = terakhir.TryGetValue(id, out var w) ? w : 0;
                if (kini - akhir < BATAS_ULANG || t.Depan == depan) continue;
                ditekan.Remove(id);
                terakhir.Remove(id);
                if (t.VkPengganti != 0) pelaksana.Mentah(t.VkPengganti, false);
                else if (t.Aksi != null) pelaksana.Lepas(t.Aksi);
                var idTombol = id;
                Kabar(() => TombolFisik?.Invoke(idTombol, false));
            }
        }
    }

    /// <summary>NumDeck sedang tidur (numpad jadi angka biasa).</summary>
    public bool Tidur { get; private set; }

    public bool NumLockNyala => numLockNyala;

    /// <summary>NumLock sedang ditahan (lapis Tahan).</summary>
    public bool NumLockDitahan => numLockDitahan;

    /// <summary>
    /// Jendela NumDeck sedang aktif: menekan tombol numpad hanya memilih tombol itu di gambar
    /// (fungsi tidak dijalankan). NumLock tetap mengganti mode.
    /// </summary>
    public volatile bool HanyaPilih;

    // menu tambahan (Menu 3–5) yang sedang dibuka dari Mode 2; -1 = tidak ada
    private volatile int menuAktif = -1;
    private long waktuMenuTerakhir;

    /// <summary>Menu tambahan yang sedang dibuka (null = di Mode 1 / Mode 2 biasa).</summary>
    public Lapis? MenuAktif
    {
        get { int m = menuAktif; return m < 0 ? null : (Lapis)m; }
        private set => menuAktif = value is { } l ? (int)l : -1;
    }

    /// <summary>Lapisan yang aktif sekarang (Mode 1 / Mode 2 / Menu 3–5).</summary>
    public Lapis ModeKini => MenuAktif ?? (numLockNyala ? Lapis.Mode2 : Lapis.Mode1);

    /// <summary>Sisa detik sebelum kembali otomatis ke Mode 2 (-1 = tidak ada batas waktu / tidak di menu).</summary>
    public int SisaDetikMenu
    {
        get
        {
            if (MenuAktif == null || setelan.BatasWaktuMenu <= 0) return -1;
            long sisa = setelan.BatasWaktuMenu * 1000L - (Environment.TickCount64 - Interlocked.Read(ref waktuMenuTerakhir));
            return (int)Math.Max(0, (sisa + 999) / 1000);
        }
    }

    /// <summary>
    /// Dipanggil berkala oleh tampilan: kembali ke Mode 2 kalau batas waktu menu habis
    /// atau menu itu sudah dimatikan di Pengaturan. true = berubah.
    /// </summary>
    public bool CekMenu()
    {
        var m = MenuAktif;
        if (m == null) return false;
        bool habis = setelan.BatasWaktuMenu > 0 &&
                     Environment.TickCount64 - Interlocked.Read(ref waktuMenuTerakhir) >= setelan.BatasWaktuMenu * 1000L;
        bool dimatikan = !setelan.MenuTambahan.Contains(m.Value) || !numLockNyala;
        if (!habis && !dimatikan) return false;
        MenuAktif = null;
        KeadaanBerubah?.Invoke();
        return true;
    }

    /// <summary>Buka menu tambahan / kembali ke Mode 2 dari aplikasi (tray).</summary>
    public void KeMenu(Lapis? menu)
    {
        MenuAktif = menu;
        Interlocked.Exchange(ref waktuMenuTerakhir, Environment.TickCount64);
        KeadaanBerubah?.Invoke();
    }

    /// <summary>
    /// Saat diisi (kenali keyboard, cek tombol, rekam shortcut): SEMUA tombol asli dilaporkan ke sini
    /// dan pemrosesan biasa dilewati. Argumen: vk, scancode, extended, turun. Kembalikan true = tombol diblok.
    /// </summary>
    public volatile Func<int, uint, bool, bool, bool>? Perekam;

    /// <summary>Tombol numpad fisik ditekan/dilepas (id, turun) — untuk menyalakan tombol di gambar.</summary>
    public event Action<string, bool>? TombolFisik;

    /// <summary>Mode berganti atau NumDeck tidur/bangun.</summary>
    public event Action? KeadaanBerubah;

    /// <summary>Sebuah fungsi dijalankan (lapis, id tombol, aksi).</summary>
    public event Action<Lapis, string, Aksi>? AksiDijalankan;

    public Kait(Setelan setelan, Pelaksana pelaksana)
    {
        this.setelan = setelan;
        this.pelaksana = pelaksana;
    }

    public void Mulai()
    {
        if (thread != null) return;
        numLockNyala = Win32.NumLockNyala;
        var siap = new ManualResetEventSlim();
        Exception? galat = null;
        thread = new Thread(() =>
        {
            try
            {
                idThread = Win32.GetCurrentThreadId();
                proc = Proses;
                kait = Win32.SetWindowsHookEx(Win32.WH_KEYBOARD_LL, proc, Win32.GetModuleHandle(null), 0);
                if (kait == IntPtr.Zero) throw new InvalidOperationException("Tidak bisa memasang penangkap tombol (kode " + Marshal.GetLastWin32Error() + ")");
            }
            catch (Exception e)
            {
                galat = e;
                siap.Set();
                return;
            }
            siap.Set();
            while (Win32.GetMessage(out var pesan, IntPtr.Zero, 0, 0) > 0)
            {
                // tidak ada jendela di thread ini; pesan hanya untuk membangunkan hook
            }
            Win32.UnhookWindowsHookEx(kait);
            kait = IntPtr.Zero;
        })
        {
            IsBackground = true,
            Name = "NumDeck-kait",
            Priority = ThreadPriority.AboveNormal,
        };
        thread.Start();
        siap.Wait(5000);
        if (galat != null) throw galat;
    }

    /// <summary>Samakan keadaan NumLock dengan Windows (dipanggil saat jendela NumDeck aktif).</summary>
    public void SamakanNumLock()
    {
        bool kini = Win32.NumLockNyala;
        if (kini == numLockNyala) return;
        numLockNyala = kini;
        KeadaanBerubah?.Invoke();
    }

    public void AturTidur(bool tidur)
    {
        if (Tidur == tidur) return;
        Tidur = tidur;
        numLockDitahan = false;
        MenuAktif = null;
        LepasSemua();
        KeadaanBerubah?.Invoke();
    }

    /// <summary>Ganti mode dari aplikasi (tray / tombol di jendela) — sama seperti mengetuk NumLock.</summary>
    public void GantiMode() => pelaksana.KetukNumLock();

    // ------------------------------------------------------------------ inti
    private IntPtr Proses(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0) return Win32.CallNextHookEx(kait, nCode, wParam, lParam);
        try
        {
            var k = Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam);
            int pesan = (int)wParam;
            bool turun = pesan == Win32.WM_KEYDOWN || pesan == Win32.WM_SYSKEYDOWN;
            bool ext = (k.flags & Win32.LLKHF_EXTENDED) != 0;

            if ((k.flags & Win32.LLKHF_INJECTED) != 0)
            {
                // tombol kiriman software (termasuk NumDeck sendiri): dibiarkan lewat.
                // NumLock kiriman tetap diikuti supaya mode NumDeck sama dengan lampu.
                if (k.vkCode == Win32.VK_NUMLOCK && turun)
                {
                    numLockNyala = !numLockNyala;
                    MenuAktif = null;
                    Kabar(() => KeadaanBerubah?.Invoke());
                }
                return Win32.CallNextHookEx(kait, nCode, wParam, lParam);
            }

            bool blok;
            lock (kunciKeadaan) blok = Olah((int)k.vkCode, k.scanCode, ext, turun);
            if (blok) return 1;
        }
        catch
        {
            // jangan pernah sampai keyboard macet karena galat
        }
        return Win32.CallNextHookEx(kait, nCode, wParam, lParam);
    }

    /// <summary>true = tombol diblok (tidak sampai ke Windows).</summary>
    private bool Olah(int vk, uint sc, bool ext, bool turun)
    {
        var perekam = Perekam;
        if (perekam != null)
        {
            // selama merekam, keadaan tombol biasa dilupakan supaya tidak ada yang "tersangkut"
            numLockDitahan = false;
            ditekan.Clear();
            terakhir.Clear();
            bool blok = perekam(vk, sc, ext, turun);
            return blok;
        }

        if (vk == Win32.VK_NUMLOCK) return OlahNumLock(turun);

        string? id = setelan.CariFisik(sc, ext);
        if (id == null)
        {
            if (numLockDitahan && turun) adaTombolLain = true;   // NumLock + tombol biasa: jangan ganti mode
            return false;
        }

        var idTombol = id;
        Kabar(() => TombolFisik?.Invoke(idTombol, turun));
        return OlahNumpad(id, turun);
    }

    private bool OlahNumLock(bool turun)
    {
        if (turun)
        {
            long kini = Environment.TickCount64;
            long jarak = kini - waktuNumLockTerakhir;
            waktuNumLockTerakhir = kini;
            // ulang otomatis datang tiap ± 30–500 ms; kalau jedanya lama, berarti sinyal "dilepas" sebelumnya terlewat
            if (numLockDitahan && jarak < BATAS_ULANG) return true;
            numLockDitahan = true;
            adaTombolLain = false;
            waktuTekanNumLock = Environment.TickCount64;
            Kabar(() => TombolFisik?.Invoke(Tombol.NumLock, true));
            return true;
        }

        if (!numLockDitahan) return false;
        numLockDitahan = false;
        Kabar(() => TombolFisik?.Invoke(Tombol.NumLock, false));
        if (adaTombolLain) return true;                   // dipakai sebagai "Alt": mode tetap

        long lama = Environment.TickCount64 - waktuTekanNumLock;
        if (lama >= 2000)
        {
            Tidur = !Tidur;
            MenuAktif = null;
            LepasSemua();
            Kabar(() => KeadaanBerubah?.Invoke());
        }
        else
        {
            pelaksana.KetukNumLock();                     // lampu & mode berganti (diikuti lewat tombol kiriman)
        }
        return true;
    }

    private bool OlahNumpad(string id, bool turun)
    {
        if (!turun)
        {
            terakhir.Remove(id);
            if (!ditekan.Remove(id, out var t)) return false;
            if (t.VkPengganti != 0) pelaksana.Mentah(t.VkPengganti, false);
            else if (t.Aksi != null) pelaksana.Lepas(t.Aksi);
            return true;
        }

        long sekarang = Environment.TickCount64;
        bool tekananBaru = !terakhir.TryGetValue(id, out var sebelumnya) || sekarang - sebelumnya >= BATAS_ULANG;
        terakhir[id] = sekarang;
        if (tekananBaru && ditekan.Remove(id, out var tersangkut))
        {
            // sinyal "dilepas" sebelumnya terlewat: lepaskan dulu, lalu proses sebagai tekanan baru
            if (tersangkut.VkPengganti != 0) pelaksana.Mentah(tersangkut.VkPengganti, false);
            else if (tersangkut.Aksi != null) pelaksana.Lepas(tersangkut.Aksi);
        }

        // ditahan (ulang otomatis)
        if (ditekan.TryGetValue(id, out var lama))
        {
            if (lama.VkPengganti != 0) pelaksana.Mentah(lama.VkPengganti, true);
            else if (lama.Aksi != null) pelaksana.Ulang(lama.Aksi);
            return true;
        }

        if (HanyaPilih)
        {
            if (numLockDitahan) adaTombolLain = true;
            return true;
        }

        if (Tidur || ProgramDikecualikan()) return false;

        if (numLockDitahan)
        {
            // NumLock yang ditahan sendirian selalu mengirim "ulang otomatis". Kalau sudah lama sepi
            // (dan belum dipakai bersama tombol lain), berarti sinyal "dilepas" terlewat: anggap sudah dilepas.
            long sepi = sekarang - waktuNumLockTerakhir;
            if ((!adaTombolLain && sepi >= BATAS_ULANG) || sekarang - waktuTekanNumLock > 30_000)
            {
                numLockDitahan = false;
                Kabar(() => TombolFisik?.Invoke(Tombol.NumLock, false));
            }
        }

        Lapis lapis;
        if (numLockDitahan)
        {
            adaTombolLain = true;
            lapis = Lapis.Tahan;
        }
        else if (numLockNyala)
        {
            CekMenu();                                    // batas waktu habis -> kembali ke Mode 2 dulu
            var menu = MenuAktif;
            var dasar = menu ?? Lapis.Mode2;
            var tujuan = setelan.MenuDariTombol(dasar, id);
            if (tujuan != null)
            {
                // / * − = pindah menu; tekan tombol menu yang sedang dibuka = kembali ke Mode 2
                MenuAktif = menu == tujuan ? null : tujuan;
                Interlocked.Exchange(ref waktuMenuTerakhir, sekarang);
                ditekan[id] = new Tekanan(null, 0);
                Kabar(() => KeadaanBerubah?.Invoke());
                return true;
            }
            if (menu != null) Interlocked.Exchange(ref waktuMenuTerakhir, sekarang);
            lapis = dasar;
        }
        else
        {
            MenuAktif = null;
            lapis = Lapis.Mode1;
        }

        var aksi = setelan.Ambil(lapis, id);
        if (aksi == null)
        {
            // tombol belum diatur
            if (lapis == Lapis.Tahan || setelan.TombolKosong == "mati")
            {
                ditekan[id] = new Tekanan(null, 0);
                return true;
            }
            var vkAngka = Tombol.Info(id)?.VkAngka ?? 0;
            if (vkAngka == 0) return false;               // / * − + Enter: biarkan apa adanya
            ditekan[id] = new Tekanan(null, vkAngka);     // angka selalu angka, walau lampu NumLock mati
            pelaksana.Mentah(vkAngka, true);
            return true;
        }

        ditekan[id] = new Tekanan(aksi, 0);
        pelaksana.Tekan(aksi);
        var l = lapis;
        Kabar(() => AksiDijalankan?.Invoke(l, id, aksi));
        return true;
    }

    private void LepasSemua()
    {
        foreach (var t in ditekan.Values)
        {
            if (t.VkPengganti != 0) pelaksana.Mentah(t.VkPengganti, false);
            else if (t.Aksi != null) pelaksana.Lepas(t.Aksi);
        }
        ditekan.Clear();
    }

    // ------------------------------------------------------------------ program "jangan disentuh"
    private uint pidTerakhir;
    private string namaTerakhir = "";

    private bool ProgramDikecualikan()
    {
        if (setelan.Kecualikan.Count == 0) return false;
        try
        {
            Win32.GetWindowThreadProcessId(Win32.GetForegroundWindow(), out uint pid);
            if (pid == 0) return false;
            if (pid != pidTerakhir)
            {
                using var p = Process.GetProcessById((int)pid);
                namaTerakhir = p.ProcessName + ".exe";
                pidTerakhir = pid;
            }
            return setelan.Dikecualikan(namaTerakhir);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Kejadian dikirim lewat antrean & thread sendiri (urutan tekan/lepas tetap benar),
    /// supaya penangkap tombol tidak pernah menunggu tampilan.
    /// </summary>
    private readonly System.Collections.Concurrent.BlockingCollection<Action> antreKabar = new();
    private Thread? threadKabar;

    private void Kabar(Action a)
    {
        if (threadKabar == null)
        {
            threadKabar = new Thread(() =>
            {
                foreach (var x in antreKabar.GetConsumingEnumerable())
                {
                    try { x(); } catch { }
                }
            }) { IsBackground = true, Name = "NumDeck-kabar" };
            threadKabar.Start();
        }
        if (!antreKabar.IsAddingCompleted) antreKabar.Add(a);
    }

    public void Dispose()
    {
        antreKabar.CompleteAdding();
        if (idThread != 0) Win32.PostThreadMessage(idThread, Win32.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        thread?.Join(1000);
        thread = null;
    }
}
