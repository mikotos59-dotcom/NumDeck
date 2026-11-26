using System.Text.Json;
using System.Text.Json.Serialization;

namespace NumDeck.Inti;

/// <summary>Semua pengaturan NumDeck, disimpan di %APPDATA%\NumDeck\setelan.json.</summary>
public sealed class Setelan
{
    public int Versi { get; set; } = 1;

    /// <summary>Kode fisik tiap tombol numpad (hasil "kenali keyboard").</summary>
    public Dictionary<string, KodeFisik> Fisik { get; set; } = Tombol.FisikBawaan();
    public bool SudahKenali { get; set; }
    /// <summary>Tombol yang tidak terdeteksi / rusak saat dicek.</summary>
    public List<string> Rusak { get; set; } = new();

    public Dictionary<string, Aksi> Mode1 { get; set; } = new();
    public Dictionary<string, Aksi> Mode2 { get; set; } = new();
    public Dictionary<string, Aksi> Tahan { get; set; } = new();

    public string NamaMode1 { get; set; } = "Mode 1";
    public string NamaMode2 { get; set; } = "Pintasan";
    public string NamaTahan { get; set; } = "Tahan NumLock";

    /// <summary>Tombol yang belum diatur: "angka" = tetap angka biasa, "mati" = tidak melakukan apa-apa.</summary>
    public string TombolKosong { get; set; } = "angka";
    /// <summary>Tulisan kecil di pojok layar saat mode berganti.</summary>
    public bool Osd { get; set; } = true;
    public bool MulaiBersamaWindows { get; set; } = true;
    /// <summary>Nama program (mis. "valorant.exe"): saat aktif di depan, NumDeck tidur.</summary>
    public List<string> Kecualikan { get; set; } = new();
    public long PembaruanDilewati { get; set; }

    [JsonIgnore] public bool Baru { get; private set; }

    // ------------------------------------------------------------------ akses aman (dibaca penangkap tombol)
    private readonly object kunci = new();

    public Dictionary<string, Aksi> Lapisan(Lapis l) => l switch
    {
        Lapis.Mode1 => Mode1,
        Lapis.Mode2 => Mode2,
        _ => Tahan,
    };

    public string NamaLapis(Lapis l) => l switch
    {
        Lapis.Mode1 => NamaMode1,
        Lapis.Mode2 => NamaMode2,
        _ => NamaTahan,
    };

    public Aksi? Ambil(Lapis l, string id)
    {
        lock (kunci) return Lapisan(l).TryGetValue(id, out var a) && a.Jenis != JenisAksi.Kosong ? a : null;
    }

    public void Atur(Lapis l, string id, Aksi? aksi)
    {
        lock (kunci)
        {
            if (aksi == null || aksi.Jenis == JenisAksi.Kosong) Lapisan(l).Remove(id);
            else Lapisan(l)[id] = aksi;
        }
        Simpan();
    }

    public void KosongkanLapis(Lapis l)
    {
        lock (kunci) Lapisan(l).Clear();
        Simpan();
    }

    public string? CariFisik(uint sc, bool ext)
    {
        lock (kunci) return Tombol.Cari(Fisik, sc, ext);
    }

    public void AturFisik(Dictionary<string, KodeFisik> fisik, List<string> rusak)
    {
        lock (kunci)
        {
            Fisik = fisik;
            Rusak = rusak;
            SudahKenali = true;
        }
        Simpan();
    }

    public bool Dikecualikan(string namaProgram)
    {
        lock (kunci) return Kecualikan.Any(k => string.Equals(k, namaProgram, StringComparison.OrdinalIgnoreCase));
    }

    public void Ubah(Action<Setelan> ubah)
    {
        lock (kunci) ubah(this);
        Simpan();
    }

    // ------------------------------------------------------------------ simpan / muat
    public static string FolderData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NumDeck");
    public static string FileSetelan => Path.Combine(FolderData, "setelan.json");
    public static string FolderIkon => Path.Combine(FolderData, "ikon");

    private static readonly JsonSerializerOptions Opsi = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static Setelan Muat()
    {
        try
        {
            if (File.Exists(FileSetelan))
            {
                var s = JsonSerializer.Deserialize<Setelan>(File.ReadAllText(FileSetelan), Opsi);
                if (s != null)
                {
                    s.Rapikan();
                    return s;
                }
            }
        }
        catch
        {
            // file rusak: cadangkan, mulai dari bawaan
            try { File.Copy(FileSetelan, FileSetelan + ".rusak", true); } catch { }
        }
        var baru = Bawaan();
        baru.Baru = true;
        return baru;
    }

    private void Rapikan()
    {
        Fisik ??= Tombol.FisikBawaan();
        foreach (var (id, k) in Tombol.FisikBawaan()) Fisik.TryAdd(id, k);
        Mode1 ??= new();
        Mode2 ??= new();
        Tahan ??= new();
        Rusak ??= new();
        Kecualikan ??= new();
    }

    public void Simpan()
    {
        try
        {
            Directory.CreateDirectory(FolderData);
            string json;
            lock (kunci) json = JsonSerializer.Serialize(this, Opsi);
            var sementara = FileSetelan + ".tmp";
            File.WriteAllText(sementara, json);
            File.Move(sementara, FileSetelan, true);
        }
        catch
        {
            // gagal simpan (mis. disk penuh): abaikan, dicoba lagi saat perubahan berikutnya
        }
    }

    public void Ekspor(string jalur)
    {
        string json;
        lock (kunci) json = JsonSerializer.Serialize(this, Opsi);
        File.WriteAllText(jalur, json);
    }

    /// <summary>Ambil fungsi tombol & pengaturan dari file ekspor. Kode fisik keyboard tidak ikut (beda PC beda keyboard).</summary>
    public void Impor(string jalur)
    {
        var s = JsonSerializer.Deserialize<Setelan>(File.ReadAllText(jalur), Opsi) ?? throw new InvalidDataException("File tidak dikenali");
        s.Rapikan();
        lock (kunci)
        {
            Mode1 = s.Mode1;
            Mode2 = s.Mode2;
            Tahan = s.Tahan;
            NamaMode1 = s.NamaMode1;
            NamaMode2 = s.NamaMode2;
            NamaTahan = s.NamaTahan;
            TombolKosong = s.TombolKosong;
            Osd = s.Osd;
            Kecualikan = s.Kecualikan;
        }
        Simpan();
    }

    /// <summary>Kembali seperti baru dipasang (kode fisik keyboard tetap).</summary>
    public void ResetSemua()
    {
        var b = Bawaan();
        lock (kunci)
        {
            Mode1 = b.Mode1;
            Mode2 = b.Mode2;
            Tahan = b.Tahan;
            NamaMode1 = b.NamaMode1;
            NamaMode2 = b.NamaMode2;
            NamaTahan = b.NamaTahan;
            TombolKosong = b.TombolKosong;
            Osd = b.Osd;
            Kecualikan = b.Kecualikan;
        }
        Simpan();
    }

    /// <summary>Isi awal supaya tidak mulai dari kosong (semua bisa diubah).</summary>
    public static Setelan Bawaan()
    {
        var s = new Setelan();
        // Mode 2 = pintasan
        s.Mode2["1"] = Aksi.FolderKhusus("TangkapanLayar");
        s.Mode2["2"] = Aksi.FolderKhusus("Unduhan");
        s.Mode2["3"] = Aksi.FolderKhusus("Dokumen");
        s.Mode2["4"] = Aksi.FolderKhusus("Desktop");
        s.Mode2["5"] = Aksi.Kombinasi("Snip layar", 0x53, Katalog.VK_LWIN, Katalog.VK_LSHIFT);
        s.Mode2["5"].Ikon = "✂";
        s.Mode2["7"] = Aksi.BukaJalur("https://www.google.com", "Browser");
        s.Mode2["8"] = new Aksi { Jenis = JenisAksi.Buka, Nilai = "explorer.exe", Nama = "File Explorer", Ikon = "📂" };
        s.Mode2["9"] = new Aksi { Jenis = JenisAksi.Buka, Nilai = "calc.exe", Nama = "Kalkulator", Ikon = "🧮" };
        // Tahan NumLock = fungsi wajib
        s.Tahan["Tambah"] = Aksi.Media(0xAF);
        s.Tahan["Kurang"] = Aksi.Media(0xAE);
        s.Tahan["Kali"] = Aksi.Media(0xAD);
        s.Tahan["Enter"] = Aksi.Media(0xB3);
        s.Tahan["6"] = Aksi.Media(0xB0);
        s.Tahan["4"] = Aksi.Media(0xB1);
        s.Tahan["0"] = new Aksi { Jenis = JenisAksi.KunciPc, Nama = "Kunci PC" };
        return s;
    }
}
