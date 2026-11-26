using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using NumDeck.Inti;

namespace NumDeck.Tampilan;

/// <summary>Mengambil gambar ikon: ikon asli aplikasi, gambar pilihan pengguna (disimpan dalam cache).</summary>
internal static class GambarIkon
{
    private static readonly Dictionary<string, Image?> cache = new();

    /// <summary>null = ikon berupa emoji/teks (digambar sebagai tulisan).</summary>
    public static Image? Ambil(string ikon)
    {
        if (!(ikon.StartsWith("file:") || ikon.StartsWith("app:"))) return null;
        if (cache.TryGetValue(ikon, out var ada)) return ada;
        Image? hasil = null;
        try
        {
            if (ikon.StartsWith("file:"))
            {
                var jalur = ikon[5..];
                if (File.Exists(jalur))
                {
                    using var asli = Image.FromFile(jalur);
                    hasil = Kotak(asli, 96);
                }
            }
            else
            {
                var jalur = CariFile(ikon[4..]);
                if (jalur != null)
                {
                    using var ic = Icon.ExtractAssociatedIcon(jalur);
                    if (ic != null) hasil = ic.ToBitmap();
                }
            }
        }
        catch
        {
            hasil = null;
        }
        cache[ikon] = hasil;
        return hasil;
    }

    public static void Lupakan(string ikon) => cache.Remove(ikon);

    private static string? CariFile(string nilai)
    {
        var t = Environment.ExpandEnvironmentVariables(nilai.Trim().Trim('"'));
        if (File.Exists(t)) return t;
        foreach (var dir in new[] { Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows) })
        {
            var c = Path.Combine(dir, t);
            if (File.Exists(c)) return c;
        }
        return null;
    }

    /// <summary>Potong jadi kotak di tengah lalu perkecil.</summary>
    public static Bitmap Kotak(Image asli, int ukuran)
    {
        int sisi = Math.Min(asli.Width, asli.Height);
        var sumber = new Rectangle((asli.Width - sisi) / 2, (asli.Height - sisi) / 2, sisi, sisi);
        var bmp = new Bitmap(ukuran, ukuran);
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(asli, new Rectangle(0, 0, ukuran, ukuran), sumber, GraphicsUnit.Pixel);
        return bmp;
    }

    /// <summary>Gambar ikon (emoji / gambar) di dalam kotak.</summary>
    public static void Gambar(Graphics g, string ikon, RectangleF kotak, Color warnaTeks)
    {
        if (string.IsNullOrEmpty(ikon)) return;
        var img = Ambil(ikon);
        if (img != null)
        {
            float s = Math.Min(kotak.Width, kotak.Height);
            var r = new RectangleF(kotak.X + (kotak.Width - s) / 2, kotak.Y + (kotak.Height - s) / 2, s, s);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, r);
            return;
        }
        if (ikon.StartsWith("app:") || ikon.StartsWith("file:")) ikon = "📦";
        float ukuranHuruf = Math.Max(8f, kotak.Height * 0.55f);
        using var b = new SolidBrush(warnaTeks);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.DrawString(ikon, Tema.Emoji(ukuranHuruf * 0.75f), b, kotak, fmt);
    }
}

/// <summary>
/// Gambar numpad yang bisa diklik. Tiap tombol menampilkan ikon + nama fungsinya;
/// tombol yang belum diatur bergaris putus-putus. Tombol fisik yang ditekan ikut menyala.
/// </summary>
internal sealed class PapanNumpad : Control
{
    public enum Gaya { Atur, Kenali, Tes }

    private Setelan? setelan;
    private Lapis lapis = Lapis.Mode1;
    private string? terpilih;
    private string? sorot;
    private readonly HashSet<string> menyala = new();
    private readonly ToolTip tip = new() { InitialDelay = 400, ReshowDelay = 100 };
    private string? tipUntuk;

    public Gaya Mode { get; set; } = Gaya.Atur;
    /// <summary>Gaya Kenali / Tes: tombol yang sudah OK (hijau) & tidak terdeteksi (merah).</summary>
    public HashSet<string> Ok { get; } = new();
    public HashSet<string> Gagal { get; } = new();
    /// <summary>Gaya Kenali: tombol yang sedang diminta ditekan.</summary>
    public string? Diminta { get; set; }
    public bool LampuNumLock { get; set; }
    /// <summary>Nama mode/menu yang aktif (ditampilkan di tombol NumLock).</summary>
    public string TeksMode { get; set; } = "";
    public bool Tidur { get; set; }

    public event Action<string>? TombolDiklik;

    public PapanNumpad()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.Panel;
        Cursor = Cursors.Hand;
        MinimumSize = new Size(300, 360);
    }

    public void Tampilkan(Setelan s, Lapis l)
    {
        setelan = s;
        lapis = l;
        Invalidate();
    }

    public string? Terpilih
    {
        get => terpilih;
        set { terpilih = value; Invalidate(); }
    }

    public void Nyala(string id, bool nyala)
    {
        if (nyala ? menyala.Add(id) : menyala.Remove(id)) Invalidate();
    }

    // ------------------------------------------------------------------ tata letak
    private RectangleF Kotak(InfoTombol t)
    {
        float jarak = 8;
        float lebarArea = ClientSize.Width - 24, tinggiArea = ClientSize.Height - 24;
        float sel = Math.Min((lebarArea - jarak * 3) / 4f, (tinggiArea - jarak * 4) / 5f);
        float totalL = sel * 4 + jarak * 3, totalT = sel * 5 + jarak * 4;
        float x0 = (ClientSize.Width - totalL) / 2, y0 = (ClientSize.Height - totalT) / 2;
        return new RectangleF(
            x0 + t.Kolom * (sel + jarak),
            y0 + t.Baris * (sel + jarak),
            sel * t.LebarKolom + jarak * (t.LebarKolom - 1),
            sel * t.TinggiBaris + jarak * (t.TinggiBaris - 1));
    }

    private string? TombolDi(Point p) => Tombol.Semua.FirstOrDefault(t => Kotak(t).Contains(p))?.Id;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var id = TombolDi(e.Location);
        if (id != sorot)
        {
            sorot = id;
            Invalidate();
        }
        if (id != tipUntuk)
        {
            tipUntuk = id;
            tip.SetToolTip(this, id == null ? "" : TeksTip(id));
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        sorot = null;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        var id = TombolDi(e.Location);
        if (id != null) TombolDiklik?.Invoke(id);
    }

    private string TeksTip(string id)
    {
        if (id == Tombol.NumLock)
            return "NumLock — ketuk: ganti Mode 1 ⇄ Mode 2 · tahan + tombol: lapis Tahan · tahan 2 detik: NumDeck tidur/bangun";
        if (Mode != Gaya.Atur || setelan == null) return Tombol.Info(id)?.Label ?? id;
        if (setelan.MenuDariTombol(lapis, id) is { } menu)
            return menu == lapis ? "Kembali ke Mode 2" : $"Pindah ke {setelan.NamaLapis(menu)} (tekan lagi untuk kembali ke Mode 2)";
        var a = setelan.Ambil(lapis, id);
        var label = Tombol.Info(id)?.Label.Replace("\n", " ") ?? id;
        return a == null ? $"Tombol {label}: belum diatur — klik untuk mengatur" : $"Tombol {label}: {a.Keterangan()}";
    }

    // ------------------------------------------------------------------ menggambar
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);
        foreach (var t in Tombol.Semua) GambarTombol(g, t);
    }

    private void GambarTombol(Graphics g, InfoTombol t)
    {
        var r = Kotak(t);
        bool numLock = t.Id == Tombol.NumLock;
        bool ditekan = menyala.Contains(t.Id);
        bool dipilih = terpilih == t.Id;
        bool disorot = sorot == t.Id;
        Aksi? aksi = Mode == Gaya.Atur && !numLock ? setelan?.Ambil(lapis, t.Id) : null;
        bool tombolMenu = Mode == Gaya.Atur && !numLock && setelan?.MenuDariTombol(lapis, t.Id) != null;
        bool kosong = Mode == Gaya.Atur && !numLock && aksi == null && !tombolMenu;

        Color isi = Tema.Kartu;
        Color garis = Tema.Garis;
        if (Mode != Gaya.Atur)
        {
            if (Ok.Contains(t.Id)) { isi = Color.FromArgb(28, 70, 50); garis = Tema.Hijau; }
            if (Gagal.Contains(t.Id)) { isi = Color.FromArgb(80, 32, 40); garis = Tema.Merah; }
            if (Diminta == t.Id) { garis = Tema.Kuning; }
        }
        if (kosong) isi = Tema.Panel;
        if (disorot) isi = Tema.KartuSorot;
        if (ditekan) { isi = Color.FromArgb(30, 110, 72); garis = Tema.Hijau; }
        if (dipilih) garis = Tema.Aksen;

        using (var jalur = Tema.Bulat(r, 10))
        {
            using (var b = new SolidBrush(isi)) g.FillPath(b, jalur);
            using var pena = new Pen(garis, dipilih || Diminta == t.Id ? 3f : 1.4f);
            if (kosong && !dipilih) pena.DashStyle = DashStyle.Dash;
            g.DrawPath(pena, jalur);
        }

        using var fmtTengah = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        using var redup = new SolidBrush(Tema.TeksRedup);
        using var terang = new SolidBrush(Tema.Teks);

        if (numLock)
        {
            // lampu NumLock: hijau = Mode 2
            float d = Math.Min(r.Width, r.Height) * 0.16f;
            var lampu = new RectangleF(r.Right - d - 8, r.Y + 8, d, d);
            using (var bl = new SolidBrush(Tidur ? Tema.Garis : LampuNumLock ? Tema.Hijau : Color.FromArgb(70, 76, 90))) g.FillEllipse(bl, lampu);
            g.DrawString("Num\nLock", Tema.HurufTebal, terang, r, fmtTengah);
            var bawah = new RectangleF(r.X, r.Bottom - 22, r.Width, 18);
            g.DrawString(Tidur ? "tidur" : TeksMode.Length > 0 ? TeksMode : LampuNumLock ? "Mode 2" : "Mode 1", Tema.HurufKecil, redup, bawah, fmtTengah);
            return;
        }

        var label = t.Label;
        if (Mode == Gaya.Atur && setelan?.MenuDariTombol(lapis, t.Id) is { } tujuan)
        {
            // tombol pindah menu (Mode 2 & menu tambahan)
            using (var jalurMenu = Tema.Bulat(r, 10))
            using (var bu = new SolidBrush(Color.FromArgb(dipilih ? 90 : 55, Tema.Ungu)))
            using (var pu = new Pen(Tema.Ungu, dipilih ? 3f : 1.6f))
            {
                g.FillPath(bu, jalurMenu);
                g.DrawPath(pu, jalurMenu);
            }
            g.DrawString(label, Tema.HurufKecil, redup, r.X + 7, r.Y + 5);
            bool kembali = tujuan == lapis;
            var namaMenu = kembali ? "↩ Kembali" : "↪ " + setelan.NamaLapis(tujuan);
            g.DrawString(namaMenu, Tema.HurufTebal, terang, new RectangleF(r.X + 4, r.Y + 14, r.Width - 8, r.Height - 18), fmtTengah);
            return;
        }
        if (Mode != Gaya.Atur || aksi == null)
        {
            // label tombol besar di tengah
            using var hurufBesar = new Font("Segoe UI Semibold", Math.Max(10f, Math.Min(r.Width, r.Height) * 0.22f));
            g.DrawString(label, hurufBesar, kosong ? redup : terang, new RectangleF(r.X, r.Y, r.Width, r.Height - (kosong ? 14 : 0)), fmtTengah);
            if (kosong)
            {
                var bawah = new RectangleF(r.X, r.Bottom - 24, r.Width, 18);
                g.DrawString("+ atur", Tema.HurufKecil, redup, bawah, fmtTengah);
            }
            if (Mode != Gaya.Atur && Gagal.Contains(t.Id))
            {
                var bawah = new RectangleF(r.X, r.Bottom - 24, r.Width, 18);
                using var merah = new SolidBrush(Tema.Merah);
                g.DrawString("✗ tidak terdeteksi", Tema.HurufKecil, merah, bawah, fmtTengah);
            }
            return;
        }

        // tombol yang sudah diatur: label kecil di pojok, ikon besar, nama di bawah
        g.DrawString(label, Tema.HurufKecil, redup, r.X + 7, r.Y + 5);
        float sisi = Math.Min(r.Width, r.Height);
        var kotakIkon = new RectangleF(r.X + (r.Width - sisi * 0.46f) / 2, r.Y + sisi * 0.16f, sisi * 0.46f, sisi * 0.46f);
        GambarIkon.Gambar(g, aksi.IkonOtomatis(), kotakIkon, Tema.Teks);
        var kotakNama = new RectangleF(r.X + 4, r.Bottom - sisi * 0.32f, r.Width - 8, sisi * 0.28f);
        var nama = string.IsNullOrWhiteSpace(aksi.Nama) ? aksi.Keterangan() : aksi.Nama;
        g.DrawString(nama, Tema.HurufKecil, terang, kotakNama, fmtTengah);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tip.Dispose();
        base.Dispose(disposing);
    }
}
