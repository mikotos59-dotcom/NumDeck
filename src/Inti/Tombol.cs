namespace NumDeck.Inti;

/// <summary>Kode fisik sebuah tombol: scancode + tanda "extended" (membedakan Enter numpad dari Enter biasa).</summary>
public sealed class KodeFisik
{
    public uint Sc { get; set; }
    public bool Ext { get; set; }

    public KodeFisik() { }
    public KodeFisik(uint sc, bool ext) { Sc = sc; Ext = ext; }

    public bool Sama(uint sc, bool ext) => Sc == sc && Ext == ext;
}

/// <summary>Lapisan fungsi: Mode 1 (lampu NumLock mati), Mode 2 (lampu nyala), Tahan NumLock.</summary>
public enum Lapis { Mode1, Mode2, Tahan, Menu3, Menu4, Menu5 }

/// <summary>Satu tombol numpad: id, label, letak di gambar, kode bawaan.</summary>
public sealed record InfoTombol(
    string Id, string Label, int Baris, int Kolom, int TinggiBaris, int LebarKolom,
    uint ScBawaan, bool ExtBawaan, ushort VkAngka);

public static class Tombol
{
    public const string NumLock = "NumLock";

    // VK_NUMPAD0..9 = 0x60..0x69, VK_DECIMAL = 0x6E
    /// <summary>Semua tombol numpad (17, termasuk NumLock). Letak: grid 5 baris × 4 kolom.</summary>
    public static readonly IReadOnlyList<InfoTombol> Semua = new List<InfoTombol>
    {
        new(NumLock,  "Num\nLock", 0, 0, 1, 1, 0x45, true,  0),
        new("Bagi",   "/",         0, 1, 1, 1, 0x35, true,  0),
        new("Kali",   "*",         0, 2, 1, 1, 0x37, false, 0),
        new("Kurang", "−",         0, 3, 1, 1, 0x4A, false, 0),
        new("7",      "7",         1, 0, 1, 1, 0x47, false, 0x67),
        new("8",      "8",         1, 1, 1, 1, 0x48, false, 0x68),
        new("9",      "9",         1, 2, 1, 1, 0x49, false, 0x69),
        new("Tambah", "+",         1, 3, 2, 1, 0x4E, false, 0),
        new("4",      "4",         2, 0, 1, 1, 0x4B, false, 0x64),
        new("5",      "5",         2, 1, 1, 1, 0x4C, false, 0x65),
        new("6",      "6",         2, 2, 1, 1, 0x4D, false, 0x66),
        new("1",      "1",         3, 0, 1, 1, 0x4F, false, 0x61),
        new("2",      "2",         3, 1, 1, 1, 0x50, false, 0x62),
        new("3",      "3",         3, 2, 1, 1, 0x51, false, 0x63),
        new("Enter",  "Enter",     3, 3, 2, 1, 0x1C, true,  0),
        new("0",      "0",         4, 0, 1, 2, 0x52, false, 0x60),
        new("Titik",  ".",         4, 2, 1, 1, 0x53, false, 0x6E),
    };

    /// <summary>Tombol yang bisa diberi fungsi (semua kecuali NumLock).</summary>
    public static IEnumerable<InfoTombol> BisaDiatur => Semua.Where(t => t.Id != NumLock);

    public static InfoTombol? Info(string id) => Semua.FirstOrDefault(t => t.Id == id);

    /// <summary>Urutan saat "kenali keyboard": baris demi baris seperti membaca.</summary>
    public static IEnumerable<InfoTombol> UrutanKenali =>
        Semua.OrderBy(t => t.Baris).ThenBy(t => t.Kolom);

    public static Dictionary<string, KodeFisik> FisikBawaan() =>
        Semua.Where(t => t.Id != NumLock).ToDictionary(t => t.Id, t => new KodeFisik(t.ScBawaan, t.ExtBawaan));

    /// <summary>Cari id tombol numpad dari kode fisik. null = bukan tombol numpad.</summary>
    public static string? Cari(IReadOnlyDictionary<string, KodeFisik> fisik, uint sc, bool ext)
    {
        foreach (var (id, k) in fisik)
            if (k.Sama(sc, ext)) return id;
        return null;
    }

    public static string NamaLapis(Lapis l) => l switch
    {
        Lapis.Mode1 => "Mode 1",
        Lapis.Mode2 => "Mode 2",
        Lapis.Menu3 => "Menu 3",
        Lapis.Menu4 => "Menu 4",
        Lapis.Menu5 => "Menu 5",
        _ => "Tahan NumLock",
    };

    /// <summary>Tombol pindah menu di Mode 2: / → Menu 3, * → Menu 4, − → Menu 5.</summary>
    public static readonly IReadOnlyList<(string Id, Lapis Menu)> TombolMenu = new[]
    {
        ("Bagi", Lapis.Menu3), ("Kali", Lapis.Menu4), ("Kurang", Lapis.Menu5),
    };

    public static bool AdalahMenuTambahan(Lapis l) => l is Lapis.Menu3 or Lapis.Menu4 or Lapis.Menu5;

    /// <summary>Lapis yang memakai tombol pindah menu (Mode 2 dan menu tambahan).</summary>
    public static bool PakaiTombolMenu(Lapis l) => l == Lapis.Mode2 || AdalahMenuTambahan(l);
}
