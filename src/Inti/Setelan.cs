using System.Text.Json;
using System.Text.Json.Serialization;

namespace NumDeck.Inti;

/// <summary>Isi satu profil: fungsi semua tombol di 3 lapis + nama mode.</summary>
public sealed class IsiProfil
{
    public Dictionary<string, Aksi> Mode1 { get; set; } = new();
    public Dictionary<string, Aksi> Mode2 { get; set; } = new();
    public Dictionary<string, Aksi> Tahan { get; set; } = new();
    public Dictionary<string, Aksi> Menu3 { get; set; } = new();
    public Dictionary<string, Aksi> Menu4 { get; set; } = new();
    public Dictionary<string, Aksi> Menu5 { get; set; } = new();
    public string NamaMode1 { get; set; } = "Mode 1";
    public string NamaMode2 { get; set; } = "Pintasan";
    public string NamaTahan { get; set; } = "Tahan NumLock";
    public string NamaMenu3 { get; set; } = "Menu 3";
    public string NamaMenu4 { get; set; } = "Menu 4";
    public string NamaMenu5 { get; set; } = "Menu 5";
}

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
    public Dictionary<string, Aksi> Menu3 { get; set; } = new();
    public Dictionary<string, Aksi> Menu4 { get; set; } = new();
    public Dictionary<string, Aksi> Menu5 { get; set; } = new();
    public string NamaMenu3 { get; set; } = "Menu 3";
    public string NamaMenu4 { get; set; } = "Menu 4";
    public string NamaMenu5 { get; set; } = "Menu 5";

    /// <summary>Menu tambahan di Mode 2 (0 = mati, 1–3): / → Menu 3, * → Menu 4, − → Menu 5.</summary>
    public int JumlahMenu { get; set; } = 3;
    /// <summary>Detik tanpa tekanan sebelum kembali otomatis dari menu tambahan ke Mode 2 (0 = tidak).</summary>
    public int BatasWaktuMenu { get; set; }
    /// <summary>Penanda kecil di pojok layar selama berada di menu tambahan.</summary>
    public bool PenandaMenu { get; set; } = true;
    /// <summary>Mixer: detik tanpa tekanan sebelum sasaran kembali ke Semua suara (0 = tidak).</summary>
    public int BatasWaktuMixer { get; set; } = 10;
    /// <summary>Mixer: besar langkah naik / turun (persen).</summary>
    public int LangkahMixer { get; set; } = 5;

    /// <summary>Nama profil yang sedang dipakai (isinya = Mode1/Mode2/Tahan di atas).</summary>
    public string ProfilAktif { get; set; } = "Utama";
    /// <summary>Profil lain yang tersimpan (tidak termasuk yang aktif).</summary>
    public Dictionary<string, IsiProfil> Profil { get; set; } = new();

    /// <summary>Tombol yang belum diatur: "angka" = tetap angka biasa, "mati" = tidak melakukan apa-apa.</summary>
    public string TombolKosong { get; set; } = "angka";
    /// <summary>Tulisan kecil di pojok layar saat mode berganti.</summary>
    public bool Osd { get; set; } = true;
    /// <summary>Tulisan kecil di pojok saat tombol ditekan (nama fungsinya) — membantu memastikan tombol bekerja.</summary>
    public bool OsdAksi { get; set; } = true;
    /// <summary>Besar tulisan pojok layar: "kecil", "sedang", "besar".</summary>
    public string UkuranOsd { get; set; } = "sedang";
    /// <summary>Isi tulisan saat tombol ditekan: "lengkap" (ikon + nama) atau "ikon" (ikon saja).</summary>
    public string GayaOsd { get; set; } = "lengkap";
    public bool MulaiBersamaWindows { get; set; } = true;
    /// <summary>Selalu jalankan NumDeck sebagai administrator (lewat Task Scheduler, tanpa pertanyaan UAC).</summary>
    public bool SelaluAdmin { get; set; }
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
        Lapis.Menu3 => Menu3,
        Lapis.Menu4 => Menu4,
        Lapis.Menu5 => Menu5,
        _ => Tahan,
    };

    public string NamaLapis(Lapis l) => l switch
    {
        Lapis.Mode1 => NamaMode1,
        Lapis.Mode2 => NamaMode2,
        Lapis.Menu3 => NamaMenu3,
        Lapis.Menu4 => NamaMenu4,
        Lapis.Menu5 => NamaMenu5,
        _ => NamaTahan,
    };

    public void AturNamaLapis(Lapis l, string nama)
    {
        lock (kunci)
        {
            switch (l)
            {
                case Lapis.Mode1: NamaMode1 = nama; break;
                case Lapis.Mode2: NamaMode2 = nama; break;
                case Lapis.Menu3: NamaMenu3 = nama; break;
                case Lapis.Menu4: NamaMenu4 = nama; break;
                case Lapis.Menu5: NamaMenu5 = nama; break;
                default: NamaTahan = nama; break;
            }
        }
        Simpan();
    }

    /// <summary>Menu tambahan yang aktif (sesuai JumlahMenu).</summary>
    public IEnumerable<Lapis> MenuTambahan => Tombol.TombolMenu.Take(Math.Clamp(JumlahMenu, 0, 3)).Select(t => t.Menu);

    /// <summary>Tombol ini dipakai sebagai tombol pindah menu di lapis ini? Mengembalikan menu tujuannya.</summary>
    public Lapis? MenuDariTombol(Lapis l, string id)
    {
        if (!Tombol.PakaiTombolMenu(l)) return null;
        int n = Math.Clamp(JumlahMenu, 0, 3);
        for (int i = 0; i < n; i++)
            if (Tombol.TombolMenu[i].Id == id) return Tombol.TombolMenu[i].Menu;
        return null;
    }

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
        Menu3 ??= new();
        Menu4 ??= new();
        Menu5 ??= new();
        Rusak ??= new();
        Kecualikan ??= new();
        Profil ??= new();
        if (string.IsNullOrWhiteSpace(ProfilAktif)) ProfilAktif = "Utama";
        Profil.Remove(ProfilAktif);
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

    /// <summary>Ambil semua profil & pengaturan dari file cadangan. Kode fisik keyboard tidak ikut (beda PC beda keyboard).</summary>
    public void Impor(string jalur)
    {
        var s = JsonSerializer.Deserialize<Setelan>(File.ReadAllText(jalur), Opsi) ?? throw new InvalidDataException("File tidak dikenali");
        s.Rapikan();
        lock (kunci)
        {
            ProfilAktif = s.ProfilAktif;
            Profil = s.Profil;
            Mode1 = s.Mode1;
            Mode2 = s.Mode2;
            Tahan = s.Tahan;
            Menu3 = s.Menu3;
            Menu4 = s.Menu4;
            Menu5 = s.Menu5;
            NamaMode1 = s.NamaMode1;
            NamaMode2 = s.NamaMode2;
            NamaTahan = s.NamaTahan;
            NamaMenu3 = s.NamaMenu3;
            NamaMenu4 = s.NamaMenu4;
            NamaMenu5 = s.NamaMenu5;
            TombolKosong = s.TombolKosong;
            Osd = s.Osd;
            Kecualikan = s.Kecualikan;
            JumlahMenu = s.JumlahMenu;
            BatasWaktuMenu = s.BatasWaktuMenu;
            PenandaMenu = s.PenandaMenu;
            BatasWaktuMixer = s.BatasWaktuMixer;
            UkuranOsd = s.UkuranOsd;
            GayaOsd = s.GayaOsd;
            LangkahMixer = s.LangkahMixer;
        }
        Simpan();
    }

    // ------------------------------------------------------------------ profil
    private static IsiProfil Salin(IsiProfil i) =>
        JsonSerializer.Deserialize<IsiProfil>(JsonSerializer.Serialize(i, Opsi), Opsi) ?? new IsiProfil();

    /// <summary>Salinan isi profil yang sedang aktif.</summary>
    public IsiProfil AmbilIsi()
    {
        lock (kunci)
        {
            return Salin(new IsiProfil
            {
                Mode1 = Mode1, Mode2 = Mode2, Tahan = Tahan, NamaMode1 = NamaMode1, NamaMode2 = NamaMode2, NamaTahan = NamaTahan,
                Menu3 = Menu3, Menu4 = Menu4, Menu5 = Menu5, NamaMenu3 = NamaMenu3, NamaMenu4 = NamaMenu4, NamaMenu5 = NamaMenu5,
            });
        }
    }

    private void Terapkan(IsiProfil i)
    {
        var c = Salin(i);
        Mode1 = c.Mode1 ?? new();
        Mode2 = c.Mode2 ?? new();
        Tahan = c.Tahan ?? new();
        NamaMode1 = c.NamaMode1;
        NamaMode2 = c.NamaMode2;
        NamaTahan = c.NamaTahan;
        Menu3 = c.Menu3 ?? new();
        Menu4 = c.Menu4 ?? new();
        Menu5 = c.Menu5 ?? new();
        NamaMenu3 = c.NamaMenu3;
        NamaMenu4 = c.NamaMenu4;
        NamaMenu5 = c.NamaMenu5;
    }

    /// <summary>Semua nama profil, yang aktif lebih dulu.</summary>
    public List<string> DaftarProfil()
    {
        lock (kunci)
            return new[] { ProfilAktif }.Concat(Profil.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase)).ToList();
    }

    public string NamaProfilUnik(string usul)
    {
        var dasar = string.IsNullOrWhiteSpace(usul) ? "Profil" : usul.Trim();
        if (dasar.Length > 30) dasar = dasar[..30];
        lock (kunci)
        {
            bool Ada(string n) => string.Equals(n, ProfilAktif, StringComparison.OrdinalIgnoreCase) ||
                                  Profil.Keys.Any(k => string.Equals(k, n, StringComparison.OrdinalIgnoreCase));
            if (!Ada(dasar)) return dasar;
            int i = 2;
            while (Ada($"{dasar} ({i})")) i++;
            return $"{dasar} ({i})";
        }
    }

    /// <summary>Pindah ke profil lain (yang sekarang disimpan dulu).</summary>
    public void GantiProfil(string nama)
    {
        lock (kunci)
        {
            if (nama == ProfilAktif || !Profil.TryGetValue(nama, out var tujuan)) return;
            Profil[ProfilAktif] = AmbilIsi();
            Profil.Remove(nama);
            Terapkan(tujuan);
            ProfilAktif = nama;
        }
        Simpan();
    }

    /// <summary>Buat profil baru lalu langsung dipakai. isi null = kosong.</summary>
    public string ProfilBaru(string nama, IsiProfil? isi)
    {
        var unik = NamaProfilUnik(nama);
        lock (kunci)
        {
            Profil[ProfilAktif] = AmbilIsi();
            Terapkan(isi ?? new IsiProfil());
            ProfilAktif = unik;
        }
        Simpan();
        return unik;
    }

    public void GantiNamaProfil(string baru)
    {
        lock (kunci)
        {
            var b = baru.Trim();
            if (b.Length == 0 || b == ProfilAktif) return;
            ProfilAktif = NamaProfilUnik(b);
        }
        Simpan();
    }

    /// <summary>Hapus profil yang aktif lalu pindah ke profil lain. false = tinggal satu profil.</summary>
    public bool HapusProfilAktif()
    {
        lock (kunci)
        {
            if (Profil.Count == 0) return false;
            var lain = Profil.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).First();
            var isi = Profil[lain];
            Profil.Remove(lain);
            Terapkan(isi);
            ProfilAktif = lain;
        }
        Simpan();
        return true;
    }

    /// <summary>Simpan profil aktif ke file (untuk cadangan / dibagikan).</summary>
    public void EksporProfil(string jalur)
    {
        var isi = AmbilIsi();
        File.WriteAllText(jalur, JsonSerializer.Serialize(isi, Opsi));
    }

    /// <summary>Muat profil dari file sebagai profil baru. Mengembalikan namanya.</summary>
    public string ImporProfil(string jalur)
    {
        var isi = JsonSerializer.Deserialize<IsiProfil>(File.ReadAllText(jalur), Opsi) ?? throw new InvalidDataException("File tidak dikenali");
        var nama = Path.GetFileNameWithoutExtension(jalur);
        if (nama.EndsWith(".numdeck", StringComparison.OrdinalIgnoreCase)) nama = nama[..^8];
        return ProfilBaru(nama, isi);
    }

    /// <summary>Isi tombol hantu ke satu lapis. timpa=false: hanya tombol yang kosong. Mengembalikan jumlah tombol yang diisi.</summary>
    public int IsiHantu(Lapis l, bool timpa)
    {
        int n = 0, i = 0;
        lock (kunci)
        {
            var lap = Lapisan(l);
            foreach (var t in Tombol.BisaDiatur)
            {
                if (MenuDariTombol(l, t.Id) != null) continue;      // tombol pindah menu: tidak diisi
                if (timpa || !lap.ContainsKey(t.Id))
                {
                    lap[t.Id] = Aksi.Hantu(l, i);
                    n++;
                }
                i++;
            }
        }
        Simpan();
        return n;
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
            Menu3 = b.Menu3;
            Menu4 = b.Menu4;
            Menu5 = b.Menu5;
            NamaMode1 = b.NamaMode1;
            NamaMode2 = b.NamaMode2;
            NamaTahan = b.NamaTahan;
            NamaMenu3 = b.NamaMenu3;
            NamaMenu4 = b.NamaMenu4;
            NamaMenu5 = b.NamaMenu5;
            JumlahMenu = b.JumlahMenu;
            BatasWaktuMenu = b.BatasWaktuMenu;
            PenandaMenu = b.PenandaMenu;
            BatasWaktuMixer = b.BatasWaktuMixer;
            UkuranOsd = b.UkuranOsd;
            GayaOsd = b.GayaOsd;
            LangkahMixer = b.LangkahMixer;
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
