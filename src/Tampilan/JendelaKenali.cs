using System.Drawing;
using System.Windows.Forms;
using NumDeck.Inti;

namespace NumDeck.Tampilan;

/// <summary>
/// Dua kegunaan:
///  • Kenali keyboard (pertama kali): minta tiap tombol numpad ditekan satu per satu, rekam kode fisiknya,
///    tandai yang tidak terdeteksi (rusak / tidak ada).
///  • Cek tombol: tekan bebas, tombol yang berfungsi menyala hijau. Tombol yang tertekan terus diberi peringatan.
/// Selama jendela ini terbuka, fungsi tombol tidak dijalankan.
/// </summary>
internal sealed class JendelaKenali : Form
{
    private readonly Setelan setelan;
    private readonly Kait kait;
    private bool modeKenali;

    private readonly PapanNumpad papan;
    private readonly Label lblJudul, lblPetunjuk, lblKemajuan, lblPeringatan;
    private readonly Button btnLewati, btnUlangi, btnSelesai, btnGanti;
    private readonly System.Windows.Forms.Timer jam = new() { Interval = 400 };

    // kenali
    private List<InfoTombol> urutan = new();
    private int langkah;
    private readonly Dictionary<string, KodeFisik> hasil = new();

    // tombol yang sedang ditahan (kode fisik) -> sejak kapan, untuk deteksi macet
    private readonly Dictionary<(uint, bool), (string Nama, long Sejak)> ditahan = new();
    private readonly object kunciTahan = new();

    public JendelaKenali(Setelan setelan, Kait kait, bool kenali)
    {
        this.setelan = setelan;
        this.kait = kait;
        Text = "NumDeck — " + (kenali ? "Kenali keyboard" : "Cek tombol");
        Icon = Tema.IkonAplikasi();
        BackColor = Tema.Latar;
        ForeColor = Tema.Teks;
        Font = Tema.Huruf;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(900, 600);
        MinimumSize = new Size(760, 520);
        KeyPreview = true;

        var tabel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(16), BackColor = Tema.Latar };
        tabel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        tabel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        papan = new PapanNumpad { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0), Cursor = Cursors.Default };
        tabel.Controls.Add(papan, 0, 0);

        var kanan = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Tema.Panel, Padding = new Padding(18) };
        lblJudul = Tema.Tulisan("", Tema.HurufJudul);
        lblPetunjuk = Tema.Tulisan("", Tema.HurufBesar, Tema.Kuning, false);
        lblPetunjuk.Size = new Size(380, 90);
        lblKemajuan = Tema.Tulisan("", Tema.Huruf, Tema.TeksRedup, false);
        lblKemajuan.Size = new Size(380, 110);
        lblPeringatan = Tema.Tulisan("", Tema.HurufTebal, Tema.Merah, false);
        lblPeringatan.Size = new Size(380, 50);
        btnLewati = Tema.TombolBaru("⏭ Lewati (tidak ada / rusak)", false, 300);
        btnUlangi = Tema.TombolBaru("⟲ Ulangi dari awal", false, 300);
        btnSelesai = Tema.TombolBaru("✓ Simpan & selesai", true, 300);
        btnGanti = Tema.TombolBaru("", false, 300);
        foreach (var b in new[] { btnLewati, btnUlangi, btnSelesai, btnGanti }) b.Margin = new Padding(0, 0, 0, 8);
        btnLewati.Click += (_, _) => Lewati();
        btnUlangi.Click += (_, _) => MulaiKenali();
        btnSelesai.Click += (_, _) => Selesai();
        btnGanti.Click += (_, _) =>
        {
            if (modeKenali) MulaiTes(); else MulaiKenali();
        };
        kanan.Controls.AddRange(new Control[] { lblJudul, lblPetunjuk, lblKemajuan, lblPeringatan, btnLewati, btnUlangi, btnSelesai, btnGanti });
        tabel.Controls.Add(kanan, 1, 0);
        Controls.Add(tabel);

        jam.Tick += (_, _) => CekMacet();
        jam.Start();

        if (kenali) MulaiKenali(); else MulaiTes();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        kait.Perekam = Rekam;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.JudulGelap(this);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        kait.Perekam = null;
        jam.Stop();
        jam.Dispose();
        base.OnFormClosed(e);
    }

    // ------------------------------------------------------------------ kenali
    private void MulaiKenali()
    {
        modeKenali = true;
        Text = "NumDeck — Kenali keyboard";
        urutan = Tombol.UrutanKenali.ToList();
        langkah = 0;
        hasil.Clear();
        papan.Mode = PapanNumpad.Gaya.Kenali;
        papan.Ok.Clear();
        papan.Gagal.Clear();
        lblJudul.Text = "Kenali keyboard";
        btnLewati.Visible = true;
        btnUlangi.Visible = true;
        btnSelesai.Visible = false;
        btnSelesai.Text = "✓ Simpan & selesai";
        btnGanti.Text = "🔍 Ganti ke cek tombol bebas";
        lblPeringatan.Text = "";
        TampilkanLangkah();
    }

    private void TampilkanLangkah()
    {
        if (langkah >= urutan.Count)
        {
            papan.Diminta = null;
            papan.Invalidate();
            int ok = papan.Ok.Count, gagal = papan.Gagal.Count;
            lblPetunjuk.Text = gagal == 0 ? "✓ Semua tombol berfungsi!" : $"Selesai — {gagal} tombol tidak terdeteksi";
            lblPetunjuk.ForeColor = gagal == 0 ? Tema.Hijau : Tema.Kuning;
            lblKemajuan.Text = $"✓ {ok} tombol OK" + (gagal > 0
                ? $"\n✗ Tidak terdeteksi: {string.Join(", ", papan.Gagal.Select(NamaId))}\n\nTombol yang tidak terdeteksi mungkin rusak atau memang tidak ada di keyboard ini (mis. keyboard tanpa numpad)."
                : "\n\nKeyboard siap dipakai NumDeck.");
            btnLewati.Visible = false;
            btnSelesai.Visible = true;
            return;
        }
        var t = urutan[langkah];
        papan.Diminta = t.Id;
        papan.Invalidate();
        lblPetunjuk.ForeColor = Tema.Kuning;
        lblPetunjuk.Text = $"Tekan tombol  {NamaId(t.Id)}  di numpad";
        lblKemajuan.Text = $"Langkah {langkah + 1} dari {urutan.Count}\n\nTombol yang ditekan akan menyala hijau. Kalau tombol itu tidak ada atau tidak merespons, klik Lewati.";
    }

    private static string NamaId(string id) => Tombol.Info(id)?.Label.Replace("\n", " ") ?? id;

    private void Lewati()
    {
        if (!modeKenali || langkah >= urutan.Count) return;
        papan.Gagal.Add(urutan[langkah].Id);
        langkah++;
        TampilkanLangkah();
    }

    private void TerimaKenali(int vk, uint sc, bool ext)
    {
        if (langkah >= urutan.Count) return;
        var t = urutan[langkah];
        if (t.Id == Tombol.NumLock)
        {
            if (vk != Win32.VK_NUMLOCK)
            {
                lblPeringatan.Text = "Itu bukan NumLock. Tekan tombol Num Lock (pojok kiri atas numpad).";
                return;
            }
        }
        else
        {
            if (vk == Win32.VK_NUMLOCK)
            {
                lblPeringatan.Text = "Itu NumLock — yang diminta tombol " + NamaId(t.Id) + ".";
                return;
            }
            var dipakai = hasil.FirstOrDefault(h => h.Value.Sama(sc, ext)).Key;
            if (dipakai != null)
            {
                lblPeringatan.Text = $"Tombol itu sudah dipakai untuk \"{NamaId(dipakai)}\". Tekan tombol {NamaId(t.Id)}.";
                return;
            }
            hasil[t.Id] = new KodeFisik(sc, ext);
        }
        lblPeringatan.Text = "";
        papan.Ok.Add(t.Id);
        langkah++;
        TampilkanLangkah();
    }

    private void Selesai()
    {
        if (modeKenali)
        {
            // tombol yang dilewati tetap memakai kode umum (siapa tahu hanya tidak sempat ditekan)
            var fisik = Tombol.FisikBawaan();
            foreach (var (id, k) in hasil) fisik[id] = k;
            setelan.AturFisik(fisik, papan.Gagal.ToList());
        }
        DialogResult = DialogResult.OK;
        Close();
    }

    // ------------------------------------------------------------------ cek tombol bebas
    private void MulaiTes()
    {
        modeKenali = false;
        Text = "NumDeck — Cek tombol";
        papan.Mode = PapanNumpad.Gaya.Tes;
        papan.Diminta = null;
        papan.Ok.Clear();
        papan.Gagal.Clear();
        lblJudul.Text = "Cek tombol";
        lblPetunjuk.ForeColor = Tema.Kuning;
        lblPetunjuk.Text = "Tekan semua tombol numpad satu per satu";
        btnLewati.Visible = false;
        btnUlangi.Visible = false;
        btnSelesai.Visible = true;
        btnSelesai.Text = "✓ Tutup";
        btnGanti.Text = "⌨ Kenali ulang keyboard";
        lblPeringatan.Text = "";
        PerbaruiTes();
    }

    private void PerbaruiTes()
    {
        var belum = Tombol.Semua.Where(t => !papan.Ok.Contains(t.Id)).Select(t => NamaId(t.Id)).ToList();
        lblKemajuan.Text = $"Berfungsi: {papan.Ok.Count} dari {Tombol.Semua.Count}" +
                           (belum.Count == 0 ? "\n\n✓ Semua tombol berfungsi!" : "\nBelum ditekan: " + string.Join(", ", belum)) +
                           "\n\nSelama jendela ini terbuka, fungsi tombol tidak dijalankan.";
        if (belum.Count == 0)
        {
            lblPetunjuk.Text = "✓ Semua tombol berfungsi!";
            lblPetunjuk.ForeColor = Tema.Hijau;
        }
        papan.Invalidate();
    }

    // ------------------------------------------------------------------ dari penangkap tombol (thread lain)
    private bool Rekam(int vk, uint sc, bool ext, bool turun)
    {
        // Esc / Alt / Tab / Windows tetap normal supaya jendela bisa ditutup / dipindah
        if (vk is 0x1B or 0x09 or 0x12 or 0xA4 or 0xA5 or 0x5B or 0x5C) return false;

        string nama = vk == Win32.VK_NUMLOCK ? "Num Lock" : Win32.NamaTombol(sc, ext);
        bool ulang;
        lock (kunciTahan)
        {
            ulang = turun && ditahan.ContainsKey((sc, ext));
            if (turun) ditahan.TryAdd((sc, ext), (nama, Environment.TickCount64));
            else ditahan.Remove((sc, ext));
        }
        bool blok = vk == Win32.VK_NUMLOCK || setelan.CariFisik(sc, ext) != null || modeKenali;
        if (ulang) return blok;

        BeginInvoke(() =>
        {
            if (modeKenali)
            {
                if (turun) TerimaKenali(vk, sc, ext);
                return;
            }
            string? id = vk == Win32.VK_NUMLOCK ? Tombol.NumLock : setelan.CariFisik(sc, ext);
            if (id == null)
            {
                if (turun) lblPeringatan.Text = $"\"{nama}\" bukan tombol numpad.";
                return;
            }
            papan.Nyala(id, turun);
            if (turun && papan.Ok.Add(id)) PerbaruiTes();
        });
        // numpad & NumLock diblok supaya tidak mengetik / mengganti lampu selama dicek
        return blok;
    }

    private void CekMacet()
    {
        string? macet = null;
        lock (kunciTahan)
        {
            long kini = Environment.TickCount64;
            foreach (var v in ditahan.Values)
                if (kini - v.Sejak > 3000) macet = v.Nama;
        }
        if (macet != null)
            lblPeringatan.Text = $"⚠ Tombol \"{macet}\" tertekan terus lebih dari 3 detik — kemungkinan macet.";
        else if (lblPeringatan.Text.StartsWith("⚠"))
            lblPeringatan.Text = "";
    }
}

/// <summary>Tulisan kecil di pojok layar saat mode berganti (tidak mencuri fokus).</summary>
internal sealed class Osd : Form
{
    private readonly System.Windows.Forms.Timer jam = new() { Interval = 1300 };
    private string teks = "";
    private Color warna = Tema.Aksen;

    public Osd()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Tema.Panel;
        Size = new Size(300, 56);
        Opacity = 0.94;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        jam.Tick += (_, _) =>
        {
            jam.Stop();
            Hide();
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008 | 0x00000020; // NOACTIVATE | TOOLWINDOW | TOPMOST | TRANSPARENT (klik tembus)
            return cp;
        }
    }

    public void Tampil(string isi, Color w, int lama = 1300)
    {
        jam.Interval = lama;
        teks = isi;
        warna = w;
        var layar = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        using (var g = CreateGraphics())
        {
            var ukuran = g.MeasureString(isi, Tema.HurufJudul);
            Width = Math.Max(220, (int)ukuran.Width + 70);
        }
        Location = new Point(layar.Right - Width - 24, layar.Bottom - Height - 24);
        Invalidate();
        if (!Visible) Show();
        jam.Stop();
        jam.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Tema.Panel);
        using (var pena = new Pen(warna, 2)) g.DrawRectangle(pena, 1, 1, Width - 3, Height - 3);
        using (var b = new SolidBrush(warna)) g.FillEllipse(b, 18, Height / 2 - 7, 14, 14);
        using var t = new SolidBrush(Tema.Teks);
        using var fmt = new StringFormat { LineAlignment = StringAlignment.Center };
        g.DrawString(teks, Tema.HurufJudul, t, new RectangleF(44, 0, Width - 50, Height), fmt);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) jam.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>Penanda kecil yang tetap tampil di pojok layar selama berada di menu tambahan (Menu 3–5).</summary>
internal sealed class Penanda : Form
{
    private string teks = "";
    private string sisa = "";

    public Penanda()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Tema.Panel;
        Size = new Size(240, 40);
        Opacity = 0.92;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008 | 0x00000020;
            return cp;
        }
    }

    /// <summary>Tampilkan / perbarui. sisaDetik &lt; 0 = tanpa hitung mundur.</summary>
    public void Atur(string isi, int sisaDetik)
    {
        var s = sisaDetik >= 0 ? $"⏱ {sisaDetik}" : "";
        if (isi == teks && s == sisa && Visible) return;
        teks = isi;
        sisa = s;
        var layar = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        using (var g = CreateGraphics())
        {
            var u = g.MeasureString(teks + "   " + sisa, Tema.HurufTebal);
            Width = Math.Max(170, (int)u.Width + 50);
        }
        // di atas tulisan pergantian mode (Osd)
        Location = new Point(layar.Right - Width - 24, layar.Bottom - Height - 24 - 64);
        Invalidate();
        if (!Visible) Show();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Tema.Panel);
        using (var pena = new Pen(Tema.Ungu, 2)) g.DrawRectangle(pena, 1, 1, Width - 3, Height - 3);
        using (var b = new SolidBrush(Tema.Ungu)) g.FillRectangle(b, 0, 0, 6, Height);
        using var t = new SolidBrush(Tema.Teks);
        using var r = new SolidBrush(Tema.TeksRedup);
        using var fmt = new StringFormat { LineAlignment = StringAlignment.Center };
        using var kanan = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Far };
        g.DrawString(teks, Tema.HurufTebal, t, new RectangleF(16, 0, Width - 20, Height), fmt);
        if (sisa.Length > 0) g.DrawString(sisa, Tema.HurufKecil, r, new RectangleF(0, 0, Width - 10, Height), kanan);
    }
}
