using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NumDeck.Tampilan;

/// <summary>Warna & huruf NumDeck (gelap, aksen biru, hijau = sedang ditekan / Mode 2).</summary>
internal static class Tema
{
    public static readonly Color Latar = Color.FromArgb(21, 23, 28);
    public static readonly Color Panel = Color.FromArgb(30, 33, 41);
    public static readonly Color Kartu = Color.FromArgb(38, 42, 51);
    public static readonly Color KartuSorot = Color.FromArgb(48, 53, 65);
    public static readonly Color Garis = Color.FromArgb(58, 64, 78);
    public static readonly Color Teks = Color.FromArgb(232, 234, 240);
    public static readonly Color TeksRedup = Color.FromArgb(150, 158, 175);
    public static readonly Color Aksen = Color.FromArgb(79, 140, 255);
    public static readonly Color Hijau = Color.FromArgb(43, 212, 125);
    public static readonly Color Merah = Color.FromArgb(255, 92, 108);
    public static readonly Color Kuning = Color.FromArgb(255, 196, 61);
    public static readonly Color Ungu = Color.FromArgb(160, 112, 255);

    public static readonly Font Huruf = new("Segoe UI", 9.75f);
    public static readonly Font HurufKecil = new("Segoe UI", 8.25f);
    public static readonly Font HurufTebal = new("Segoe UI Semibold", 10f);
    public static readonly Font HurufJudul = new("Segoe UI Semibold", 13f);
    public static readonly Font HurufBesar = new("Segoe UI Semibold", 16f);

    private static readonly Dictionary<float, Font> hurufEmoji = new();

    public static Font Emoji(float ukuran)
    {
        if (!hurufEmoji.TryGetValue(ukuran, out var f))
        {
            f = new Font("Segoe UI Emoji", ukuran);
            hurufEmoji[ukuran] = f;
        }
        return f;
    }

    public static GraphicsPath Bulat(RectangleF r, float jari)
    {
        var p = new GraphicsPath();
        float d = jari * 2;
        if (d <= 0 || r.Width <= 0 || r.Height <= 0)
        {
            p.AddRectangle(r);
            return p;
        }
        d = Math.Min(d, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>Gaya tombol datar.</summary>
    public static T Datar<T>(T b, bool utama = false) where T : ButtonBase
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = utama ? 0 : 1;
        b.FlatAppearance.BorderColor = Garis;
        b.FlatAppearance.MouseOverBackColor = utama ? ControlPaint.Light(Aksen, 0.15f) : KartuSorot;
        b.FlatAppearance.MouseDownBackColor = utama ? ControlPaint.Dark(Aksen, 0.05f) : Garis;
        b.BackColor = utama ? Aksen : Kartu;
        b.ForeColor = utama ? Color.White : Teks;
        b.Font = Huruf;
        b.Cursor = Cursors.Hand;
        b.UseVisualStyleBackColor = false;
        return b;
    }

    public static Button TombolBaru(string teks, bool utama = false, int lebar = 0)
    {
        var b = Datar(new Button { Text = teks, AutoSize = lebar == 0, Height = 32, Padding = new Padding(8, 0, 8, 0) }, utama);
        if (lebar > 0) b.Width = lebar;
        return b;
    }

    public static Label Tulisan(string teks, Font? huruf = null, Color? warna = null, bool otomatis = true) => new()
    {
        Text = teks,
        Font = huruf ?? Huruf,
        ForeColor = warna ?? Teks,
        AutoSize = otomatis,
        BackColor = Color.Transparent,
    };

    public static void KotakTeks(TextBox t)
    {
        t.BackColor = Kartu;
        t.ForeColor = Teks;
        t.BorderStyle = BorderStyle.FixedSingle;
        t.Font = Huruf;
    }

    public static void Gelapkan(Control c)
    {
        c.BackColor = c is TextBox or ComboBox or ListBox or ListView ? Kartu : c.BackColor;
        c.ForeColor = Teks;
    }

    /// <summary>Judul bar jendela ikut gelap (Windows 10 20H1+ / Windows 11).</summary>
    public static void JudulGelap(Form f)
    {
        try
        {
            int nyala = 1;
            if (DwmSetWindowAttribute(f.Handle, 20, ref nyala, sizeof(int)) != 0)
                DwmSetWindowAttribute(f.Handle, 19, ref nyala, sizeof(int));
        }
        catch { }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    /// <summary>Ikon aplikasi (dari resource).</summary>
    public static Icon? IkonAplikasi()
    {
        try
        {
            using var s = typeof(Tema).Assembly.GetManifestResourceStream("numdeck.ico");
            return s == null ? null : new Icon(s);
        }
        catch
        {
            return null;
        }
    }
}
