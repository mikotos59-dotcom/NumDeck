using System.Diagnostics;
using System.Text.Json.Serialization;

namespace NumDeck.Inti;

[JsonConverter(typeof(JsonStringEnumConverter<JenisAksi>))]
public enum JenisAksi
{
    Kosong,
    /// <summary>Buka folder (khusus: "khusus:Unduhan", dll, atau jalur folder).</summary>
    Folder,
    /// <summary>Buka aplikasi / file / pintasan Start Menu / website.</summary>
    Buka,
    /// <summary>Jadi tombol lain (F13–F24, Home, dll). Ditahan = ditahan (cocok untuk push-to-talk).</summary>
    Tombol,
    /// <summary>Kombinasi, mis. Ctrl+Shift+S, Win+Shift+S.</summary>
    Shortcut,
    /// <summary>Tombol media: putar/jeda, lagu berikutnya, volume, dll.</summary>
    Media,
    /// <summary>Mengetik teks.</summary>
    Teks,
    /// <summary>Kunci PC (Win+L).</summary>
    KunciPc,
    /// <summary>Volume per aplikasi (Nilai: ganti / ganti-balik / naik / turun / bisu / semua).</summary>
    Mixer,
}

/// <summary>Fungsi satu tombol.</summary>
public sealed class Aksi
{
    public JenisAksi Jenis { get; set; }
    /// <summary>Nama pendek yang tampil di gambar numpad.</summary>
    public string Nama { get; set; } = "";
    /// <summary>Ikon: emoji (mis. "📷"), "file:&lt;jalur gambar&gt;", atau kosong = otomatis.</summary>
    public string Ikon { get; set; } = "";
    /// <summary>Jalur folder / aplikasi / alamat web / teks.</summary>
    public string Nilai { get; set; } = "";
    /// <summary>Kode tombol (Tombol, Shortcut, Media).</summary>
    public int Vk { get; set; }
    public bool Ext { get; set; }
    /// <summary>Tombol pengubah untuk Shortcut (Ctrl 0xA2, Shift 0xA0, Alt 0xA4, Win 0x5B).</summary>
    public List<int> Pengubah { get; set; } = new();
    /// <summary>
    /// Folder / aplikasi yang sudah terbuka: "ciutkan" (bawaan, seperti taskbar), "tutup", "depan" (bawa ke depan saja),
    /// atau "baru" (selalu buka jendela baru).
    /// </summary>
    public string Perilaku { get; set; } = "";
    /// <summary>Jangan tampilkan tulisan di pojok layar saat tombol ini ditekan.</summary>
    public bool TanpaNotif { get; set; }

    public Aksi Salin() => new()
    {
        Jenis = Jenis, Nama = Nama, Ikon = Ikon, Nilai = Nilai, Vk = Vk, Ext = Ext, Pengubah = new List<int>(Pengubah), Perilaku = Perilaku, TanpaNotif = TanpaNotif,
    };

    internal static bool AlamatWebPublik(string s) => AlamatWeb(s);

    private static bool AlamatWeb(string s) =>
        s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    public static Aksi FolderKhusus(string kunci) => new()
    {
        Jenis = JenisAksi.Folder, Nilai = "khusus:" + kunci,
        Nama = Folder.Khusus.FirstOrDefault(f => f.Kunci == kunci)?.Nama ?? kunci,
    };

    public static Aksi Media(int vk) => new()
    {
        Jenis = JenisAksi.Media, Vk = vk, Nama = Katalog.Media.FirstOrDefault(m => m.Vk == vk)?.Pendek ?? "Media",
    };

    public static Aksi BukaJalur(string jalur, string nama) => new() { Jenis = JenisAksi.Buka, Nilai = jalur, Nama = nama };

    public static Aksi Kombinasi(string nama, int vk, params int[] pengubah) => new()
    {
        Jenis = JenisAksi.Shortcut, Vk = vk, Pengubah = pengubah.ToList(), Nama = nama,
    };

    /// <summary>
    /// Tombol hantu ke-[urutan] (0..15) untuk sebuah lapis. Semua 6 lapis × 16 tombol berbeda,
    /// jadi bisa dipasang terpisah di Discord / OBS / game. Bisa ditahan (cocok untuk push-to-talk).
    ///  12 tombol pertama F13–F24 dengan pengubah khas tiap lapis:
    ///   Mode 1 = –, Mode 2 = Shift, Tahan = Ctrl+Alt, Menu 3 = Ctrl, Menu 4 = Alt, Menu 5 = Alt+Shift
    ///  4 sisanya diambil dari Ctrl+Shift+F13–F24 lalu Ctrl+Alt+Shift+F13–F24 (berurutan per lapis).
    /// </summary>
    public static Aksi Hantu(Lapis lapis, int urutan)
    {
        const int C = Katalog.VK_LCONTROL, A = Katalog.VK_LMENU, S = Katalog.VK_LSHIFT;
        List<int> mod;
        int f;
        if (urutan < 12)
        {
            mod = lapis switch
            {
                Lapis.Mode1 => new List<int>(),
                Lapis.Mode2 => new List<int> { S },
                Lapis.Tahan => new List<int> { C, A },
                Lapis.Menu3 => new List<int> { C },
                Lapis.Menu4 => new List<int> { A },
                _ => new List<int> { A, S },
            };
            f = urutan;
        }
        else
        {
            int slot = (int)lapis * 4 + (urutan - 12);   // 0..23
            mod = slot < 12 ? new List<int> { C, S } : new List<int> { C, A, S };
            f = slot % 12;
        }
        int vk = 0x7C + f;   // F13 + f
        return new Aksi
        {
            Jenis = JenisAksi.Tombol, Vk = vk, Pengubah = mod, Ikon = "👻",
            Nama = Katalog.TeksShortcut(mod, vk).Replace(" + ", "+"),
        };
    }

    /// <summary>Ikon yang dipakai: pilihan pengguna, atau otomatis sesuai fungsi.</summary>
    public string IkonOtomatis()
    {
        if (!string.IsNullOrWhiteSpace(Ikon)) return Ikon;
        switch (Jenis)
        {
            case JenisAksi.Folder:
                if (Nilai.StartsWith("khusus:"))
                    return Folder.Khusus.FirstOrDefault(f => "khusus:" + f.Kunci == Nilai)?.Ikon ?? "📁";
                return "📁";
            case JenisAksi.Buka:
                if (Nilai.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    Nilai.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return "🌐";
                return "app:" + Nilai;            // tampilan mengambil ikon asli aplikasinya
            case JenisAksi.Tombol:
                return Katalog.Rekomendasi.FirstOrDefault(r => r.Vk == Vk)?.Ikon ?? "⌨";
            case JenisAksi.Shortcut:
                return "⌨";
            case JenisAksi.Media:
                return Katalog.Media.FirstOrDefault(m => m.Vk == Vk)?.Ikon ?? "🎵";
            case JenisAksi.Teks:
                return "✏";
            case JenisAksi.KunciPc:
                return "🔒";
            case JenisAksi.Mixer:
                return NumDeck.Inti.Mixer.Pilihan.FirstOrDefault(m => m.Nilai == Nilai).Ikon ?? "🎚";
            default:
                return "";
        }
    }

    /// <summary>Keterangan singkat fungsi (untuk tooltip / daftar).</summary>
    public string Keterangan()
    {
        return Jenis switch
        {
            JenisAksi.Kosong => "Belum diatur",
            JenisAksi.Folder => "Buka folder " + (Nilai.StartsWith("khusus:")
                ? Folder.Khusus.FirstOrDefault(f => "khusus:" + f.Kunci == Nilai)?.Nama ?? Nilai
                : Nilai),
            JenisAksi.Buka => "Buka " + Nilai,
            JenisAksi.Tombol => "Jadi tombol " + (Pengubah.Count > 0 ? Katalog.TeksShortcut(Pengubah, Vk) : Katalog.NamaVk(Vk)),
            JenisAksi.Shortcut => "Shortcut " + Katalog.TeksShortcut(Pengubah, Vk),
            JenisAksi.Media => Katalog.Media.FirstOrDefault(m => m.Vk == Vk)?.Nama ?? "Tombol media",
            JenisAksi.Teks => "Ketik: " + (Nilai.Length > 30 ? Nilai[..30] + "…" : Nilai),
            JenisAksi.KunciPc => "Kunci PC",
            JenisAksi.Mixer => "Mixer: " + (NumDeck.Inti.Mixer.Pilihan.FirstOrDefault(m => m.Nilai == Nilai).Nama ?? Nilai),
            _ => "",
        };
    }
}

/// <summary>Daftar pilihan siap pakai: tombol rekomendasi, media, pengubah.</summary>
public static class Katalog
{
    public sealed record PilihanTombol(string Kelompok, string Nama, int Vk, bool Ext, string Ikon, string Keterangan);
    public sealed record PilihanMedia(string Nama, string Pendek, int Vk, string Ikon);

    public const int VK_LCONTROL = 0xA2, VK_LSHIFT = 0xA0, VK_LMENU = 0xA4, VK_LWIN = 0x5B;

    public static readonly IReadOnlyList<PilihanMedia> Media = new List<PilihanMedia>
    {
        new("Putar / Jeda", "Putar/Jeda", 0xB3, "⏯"),
        new("Lagu berikutnya", "Berikutnya", 0xB0, "⏭"),
        new("Lagu sebelumnya", "Sebelumnya", 0xB1, "⏮"),
        new("Berhenti", "Berhenti", 0xB2, "⏹"),
        new("Volume naik", "Vol +", 0xAF, "🔊"),
        new("Volume turun", "Vol −", 0xAE, "🔉"),
        new("Bisukan (mute)", "Mute", 0xAD, "🔇"),
    };

    public static readonly IReadOnlyList<PilihanTombol> Rekomendasi = BuatRekomendasi();

    private static List<PilihanTombol> BuatRekomendasi()
    {
        var d = new List<PilihanTombol>();
        for (int i = 13; i <= 24; i++)
            d.Add(new("⭐ Tombol hantu", "F" + i, 0x7C + (i - 13), false, "👻",
                $"F{i} — tidak ada di keyboard biasa dan tidak dipakai aplikasi mana pun. " +
                "Aman untuk shortcut Discord, OBS, dan game (pasang di pengaturan aplikasinya)."));
        d.Add(new("🌐 Browser", "Kembali", 0xA6, false, "⬅", "Halaman sebelumnya di browser / File Explorer."));
        d.Add(new("🌐 Browser", "Maju", 0xA7, false, "➡", "Halaman berikutnya."));
        d.Add(new("🌐 Browser", "Muat ulang", 0xA8, false, "🔄", "Refresh halaman."));
        d.Add(new("🌐 Browser", "Beranda browser", 0xAC, false, "🏠", "Buka halaman beranda browser."));
        d.Add(new("🧭 Navigasi", "Home", 0x24, true, "⇤", "Ke awal baris / awal halaman."));
        d.Add(new("🧭 Navigasi", "End", 0x23, true, "⇥", "Ke akhir baris / akhir halaman."));
        d.Add(new("🧭 Navigasi", "Page Up", 0x21, true, "⇞", "Gulir satu layar ke atas."));
        d.Add(new("🧭 Navigasi", "Page Down", 0x22, true, "⇟", "Gulir satu layar ke bawah."));
        d.Add(new("🧭 Navigasi", "Insert", 0x2D, true, "⎀", "Tombol Insert."));
        d.Add(new("🧭 Navigasi", "Delete", 0x2E, true, "⌦", "Hapus."));
        d.Add(new("🧭 Navigasi", "Backspace", 0x08, false, "⌫", "Hapus ke kiri."));
        d.Add(new("🧭 Navigasi", "Esc", 0x1B, false, "⎋", "Batal / keluar."));
        d.Add(new("🧭 Navigasi", "Tab", 0x09, false, "↹", "Pindah kolom / kotak."));
        d.Add(new("🧭 Navigasi", "Panah atas", 0x26, true, "↑", "Panah."));
        d.Add(new("🧭 Navigasi", "Panah bawah", 0x28, true, "↓", "Panah."));
        d.Add(new("🧭 Navigasi", "Panah kiri", 0x25, true, "←", "Panah."));
        d.Add(new("🧭 Navigasi", "Panah kanan", 0x27, true, "→", "Panah."));
        d.Add(new("🛠 Lain", "Print Screen", 0x2C, true, "🖨", "Ambil gambar layar."));
        d.Add(new("🛠 Lain", "Pause", 0x13, false, "⏸", "Tombol Pause/Break."));
        d.Add(new("🛠 Lain", "Scroll Lock", 0x91, false, "🔒", "Tombol Scroll Lock."));
        d.Add(new("🛠 Lain", "Menu (klik kanan)", 0x5D, true, "☰", "Sama seperti klik kanan."));
        d.Add(new("🛠 Lain", "Windows", 0x5B, true, "⊞", "Buka menu Start."));
        for (int i = 1; i <= 12; i++)
            d.Add(new("🛠 Lain", "F" + i, 0x70 + (i - 1), false, "⌨", $"Tombol F{i} biasa."));
        return d;
    }

    /// <summary>Tombol yang harus dikirim dengan tanda "extended" supaya tidak dikira tombol numpad.</summary>
    public static bool PerluExt(int vk) => vk is 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28
        or 0x2D or 0x2E or 0x2C or 0x5B or 0x5C or 0x5D or 0xA3 or 0xA5 or 0x6F or 0x90;

    public static string NamaVk(int vk)
    {
        var r = Rekomendasi.FirstOrDefault(x => x.Vk == vk);
        if (r != null) return r.Nama;
        var m = Media.FirstOrDefault(x => x.Vk == vk);
        if (m != null) return m.Nama;
        return vk switch
        {
            >= 0x30 and <= 0x39 => ((char)vk).ToString(),
            >= 0x41 and <= 0x5A => ((char)vk).ToString(),
            >= 0x60 and <= 0x69 => "Num " + (vk - 0x60),
            0x0D => "Enter",
            0x20 => "Spasi",
            0xA2 or 0xA3 or 0x11 => "Ctrl",
            0xA0 or 0xA1 or 0x10 => "Shift",
            0xA4 or 0xA5 or 0x12 => "Alt",
            0x5C => "Windows",
            0xBA => ";", 0xBB => "=", 0xBC => ",", 0xBD => "-", 0xBE => ".", 0xBF => "/", 0xC0 => "`",
            0xDB => "[", 0xDC => "\\", 0xDD => "]", 0xDE => "'",
            _ => $"Kode {vk:X2}",
        };
    }

    public static bool AdalahPengubah(int vk) => vk is 0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5 or 0x5B or 0x5C;

    /// <summary>Samakan Ctrl kiri/kanan dll ke versi kiri.</summary>
    public static int PengubahBaku(int vk) => vk switch
    {
        0x11 or 0xA2 or 0xA3 => VK_LCONTROL,
        0x10 or 0xA0 or 0xA1 => VK_LSHIFT,
        0x12 or 0xA4 or 0xA5 => VK_LMENU,
        0x5B or 0x5C => VK_LWIN,
        _ => vk,
    };

    public static string TeksShortcut(IEnumerable<int> pengubah, int vk)
    {
        var urut = new[] { VK_LCONTROL, VK_LMENU, VK_LSHIFT, VK_LWIN };
        var bagian = urut.Where(pengubah.Contains).Select(NamaVk).ToList();
        if (vk != 0) bagian.Add(NamaVk(vk));
        return bagian.Count == 0 ? "(kosong)" : string.Join(" + ", bagian);
    }
}

/// <summary>Folder Windows yang sering dibuka.</summary>
public static class Folder
{
    public sealed record FolderKhusus(string Kunci, string Nama, string Ikon);

    public static readonly IReadOnlyList<FolderKhusus> Khusus = new List<FolderKhusus>
    {
        new("TangkapanLayar", "Tangkapan Layar", "📷"),
        new("Unduhan", "Unduhan", "⬇"),
        new("Dokumen", "Dokumen", "📄"),
        new("Desktop", "Desktop", "🖥"),
        new("Gambar", "Gambar", "🖼"),
        new("Video", "Video", "🎬"),
        new("Musik", "Musik", "🎵"),
    };

    private static readonly Guid FolderScreenshots = new("b7bede81-df94-4682-a7d8-57a52620b86f");
    private static readonly Guid FolderDownloads = new("374DE290-123F-4565-9164-39C4925E467B");

    public static string Jalur(string nilai)
    {
        if (!nilai.StartsWith("khusus:")) return Environment.ExpandEnvironmentVariables(nilai);
        string kunci = nilai["khusus:".Length..];
        string gambar = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        string profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return kunci switch
        {
            "TangkapanLayar" => KnownFolder(FolderScreenshots) ?? Path.Combine(gambar, "Screenshots"),
            "Unduhan" => KnownFolder(FolderDownloads) ?? Path.Combine(profil, "Downloads"),
            "Dokumen" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Desktop" => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "Gambar" => gambar,
            "Video" => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            "Musik" => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            _ => profil,
        };
    }

    private static string? KnownFolder(Guid id)
    {
        try
        {
            if (Win32.SHGetKnownFolderPath(id, 0, IntPtr.Zero, out var p) != 0) return null;
            try { return System.Runtime.InteropServices.Marshal.PtrToStringUni(p); }
            finally { Win32.CoTaskMemFree(p); }
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// Menjalankan fungsi tombol. Semua dikerjakan berurutan di satu thread sendiri,
/// supaya penangkap tombol tetap cepat dan urutan tekan/lepas tidak tertukar.
/// </summary>
public sealed class Pelaksana : IDisposable
{
    private readonly System.Collections.Concurrent.BlockingCollection<Action> antre = new();
    private readonly Thread pekerja;

    /// <summary>Galat saat menjalankan fungsi (mis. aplikasi tidak ditemukan).</summary>
    public event Action<string>? Galat;

    public Pelaksana()
    {
        pekerja = new Thread(() =>
        {
            foreach (var kerja in antre.GetConsumingEnumerable())
            {
                try { kerja(); }
                catch (Exception e) { Galat?.Invoke(e.Message); }
            }
        }) { IsBackground = true, Name = "NumDeck-pelaksana" };
        try { pekerja.SetApartmentState(ApartmentState.STA); }   // untuk membaca jendela File Explorer (COM)
        catch { /* bukan Windows */ }
        pekerja.Start();
    }

    private void Masuk(Action a)
    {
        if (!antre.IsAddingCompleted) antre.Add(a);
    }

    /// <summary>Tombol ditekan (pertama kali).</summary>
    public void Tekan(Aksi a) => Masuk(() => Jalankan(a));

    /// <summary>Tombol dilepas (penting untuk jenis Tombol: tahan = tahan).</summary>
    public void Lepas(Aksi a)
    {
        if (a.Jenis == JenisAksi.Tombol) Masuk(() => LepasTombol(a));
    }

    private static void LepasTombol(Aksi a)
    {
        KirimTombol(a.Vk, a.Ext || Katalog.PerluExt(a.Vk), false);
        for (int i = a.Pengubah.Count - 1; i >= 0; i--) KirimTombol(a.Pengubah[i], Katalog.PerluExt(a.Pengubah[i]), false);
    }

    /// <summary>Tombol masih ditahan (ulang otomatis keyboard).</summary>
    public void Ulang(Aksi a)
    {
        if (a.Jenis == JenisAksi.Tombol) Masuk(() => KirimTombol(a.Vk, a.Ext || Katalog.PerluExt(a.Vk), true));
        else if (a.Jenis == JenisAksi.Mixer && a.Nilai is NumDeck.Inti.Mixer.Naik or NumDeck.Inti.Mixer.Turun)
            Masuk(() => NumDeck.Inti.Mixer.Jalankan(a.Nilai, a.TanpaNotif));   // ditahan = terus naik / turun
    }

    /// <summary>Kirim satu tombol mentah (dipakai untuk "tombol kosong = angka biasa").</summary>
    public void Mentah(int vk, bool turun) => Masuk(() => KirimTombol(vk, Katalog.PerluExt(vk), turun));

    /// <summary>Ketuk NumLock (mengganti lampu & mode).</summary>
    public void KetukNumLock() => Masuk(() =>
    {
        KirimTombol(Win32.VK_NUMLOCK, true, true);
        KirimTombol(Win32.VK_NUMLOCK, true, false);
    });

    /// <summary>Jalankan tanpa menunggu tombol dilepas (tombol "Coba" di aplikasi).</summary>
    public void Coba(Aksi a) => Masuk(() =>
    {
        Jalankan(a);
        if (a.Jenis == JenisAksi.Tombol) LepasTombol(a);
    });

    private void Jalankan(Aksi a)
    {
        switch (a.Jenis)
        {
            case JenisAksi.Tombol:
                foreach (var p in a.Pengubah) KirimTombol(p, Katalog.PerluExt(p), true);
                KirimTombol(a.Vk, a.Ext || Katalog.PerluExt(a.Vk), true);
                break;
            case JenisAksi.Shortcut:
                foreach (var p in a.Pengubah) KirimTombol(p, Katalog.PerluExt(p), true);
                if (a.Vk != 0)
                {
                    KirimTombol(a.Vk, a.Ext || Katalog.PerluExt(a.Vk), true);
                    KirimTombol(a.Vk, a.Ext || Katalog.PerluExt(a.Vk), false);
                }
                for (int i = a.Pengubah.Count - 1; i >= 0; i--) KirimTombol(a.Pengubah[i], Katalog.PerluExt(a.Pengubah[i]), false);
                break;
            case JenisAksi.Media:
                KirimTombol(a.Vk, false, true);
                KirimTombol(a.Vk, false, false);
                break;
            case JenisAksi.Teks:
                KetikTeks(a.Nilai);
                break;
            case JenisAksi.Folder:
            {
                var jalur = Folder.Jalur(a.Nilai);
                if (!Directory.Exists(jalur)) Directory.CreateDirectory(jalur);
                // sudah terbuka? bawa ke depan / ciutkan (seperti ikon di taskbar)
                if (a.Perilaku != Jendela.Baru && Jendela.AlihFolder(jalur, a.Perilaku)) break;
                BukaShell(jalur);
                break;
            }
            case JenisAksi.Buka:
                if (a.Perilaku != Jendela.Baru && !Aksi.AlamatWebPublik(a.Nilai) && Jendela.AlihAplikasi(a.Nilai, a.Perilaku)) break;
                BukaShell(a.Nilai);
                if (a.Perilaku != Jendela.Baru && !Aksi.AlamatWebPublik(a.Nilai)) Jendela.PelajariSetelahBuka(a.Nilai);
                break;
            case JenisAksi.KunciPc:
                Win32.LockWorkStation();
                break;
            case JenisAksi.Mixer:
                NumDeck.Inti.Mixer.Jalankan(a.Nilai, a.TanpaNotif);
                break;
        }
    }

    private static void BukaShell(string target)
    {
        if (string.IsNullOrWhiteSpace(target)) throw new InvalidOperationException("Tujuan belum diisi");
        var t = Environment.ExpandEnvironmentVariables(target.Trim().Trim('"'));
        if (Sistem.SayaAdmin && !Sistem.PerluAdmin(t) && (Path.IsPathRooted(t) || t.Contains("://")))
        {
            // NumDeck admin: buka lewat Explorer supaya aplikasinya jalan sebagai pengguna biasa (bukan ikut admin)
            using var lewat = Process.Start(new ProcessStartInfo("explorer.exe", "\"" + t + "\"") { UseShellExecute = false });
            return;
        }
        var psi = new ProcessStartInfo(t) { UseShellExecute = true };
        try
        {
            if (File.Exists(t) && Path.GetExtension(t).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                psi.WorkingDirectory = Path.GetDirectoryName(t) ?? "";
        }
        catch { /* jalur aneh: biarkan Windows yang menilai */ }
        using var _ = Process.Start(psi);
    }

    private static Win32.INPUT Masukan(ushort vk, ushort scan, uint flag) => new()
    {
        type = Win32.INPUT_KEYBOARD,
        u = new Win32.INPUTUNION { ki = new Win32.KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flag, dwExtraInfo = Win32.TandaNumDeck } },
    };

    private static readonly int UkuranInput = System.Runtime.InteropServices.Marshal.SizeOf<Win32.INPUT>();

    public static void KirimTombol(int vk, bool ext, bool turun)
    {
        uint flag = (ext ? Win32.KEYEVENTF_EXTENDEDKEY : 0) | (turun ? 0 : Win32.KEYEVENTF_KEYUP);
        ushort scan = (ushort)Win32.MapVirtualKey((uint)vk, 0);
        Win32.SendInput(1, new[] { Masukan((ushort)vk, scan, flag) }, UkuranInput);
    }

    private static void KetikTeks(string teks)
    {
        var daftar = new List<Win32.INPUT>();
        foreach (var c in teks.Replace("\r\n", "\n"))
        {
            if (c == '\n')
            {
                daftar.Add(Masukan(0x0D, 0, 0));
                daftar.Add(Masukan(0x0D, 0, Win32.KEYEVENTF_KEYUP));
                continue;
            }
            daftar.Add(Masukan(0, c, Win32.KEYEVENTF_UNICODE));
            daftar.Add(Masukan(0, c, Win32.KEYEVENTF_UNICODE | Win32.KEYEVENTF_KEYUP));
        }
        if (daftar.Count > 0) Win32.SendInput((uint)daftar.Count, daftar.ToArray(), UkuranInput);
    }

    public void Dispose()
    {
        antre.CompleteAdding();
    }
}
