using System.Drawing;
using System.Windows.Forms;
using NumDeck.Inti;

namespace NumDeck.Tampilan;

/// <summary>Jendela utama: gambar numpad di kiri, pengaturan tombol di kanan, pilihan mode di atas.</summary>
internal sealed class JendelaUtama : Form
{
    private readonly Setelan setelan;
    private readonly Kait kait;
    private readonly PapanNumpad papan;
    private readonly PanelAtur atur;
    private readonly RadioButton[] tabMode = new RadioButton[3];
    private readonly Label lblStatus;
    private Lapis lapis = Lapis.Mode1;

    /// <summary>Minta jendela lain dibuka (diisi oleh AplikasiNumDeck).</summary>
    public event Action? MintaPengaturan;
    public event Action? MintaCekTombol;

    public JendelaUtama(Setelan setelan, Pelaksana pelaksana, Kait kait)
    {
        this.setelan = setelan;
        this.kait = kait;
        Text = "NumDeck";
        Icon = Tema.IkonAplikasi();
        BackColor = Tema.Latar;
        ForeColor = Tema.Teks;
        Font = Tema.Huruf;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1060, 660);
        MinimumSize = new Size(900, 600);
        KeyPreview = true;

        // ---------------- bar atas
        var atas = new TableLayoutPanel { Dock = DockStyle.Top, Height = 64, ColumnCount = 3, BackColor = Tema.Latar, Padding = new Padding(14, 12, 14, 8) };
        atas.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        atas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        atas.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var flowTab = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        for (int i = 0; i < 3; i++)
        {
            var l = (Lapis)i;
            var rb = new RadioButton { Appearance = Appearance.Button, AutoSize = true, Tag = l, Margin = new Padding(0, 0, 6, 0), Padding = new Padding(10, 4, 10, 4), TextAlign = ContentAlignment.MiddleCenter };
            Tema.Datar(rb);
            rb.FlatAppearance.CheckedBackColor = Tema.Aksen;
            rb.CheckedChanged += (_, _) =>
            {
                if (rb.Checked) PilihLapis((Lapis)rb.Tag!);
            };
            rb.MouseUp += (_, e) =>
            {
                if (e.Button == MouseButtons.Right) GantiNamaMode((Lapis)rb.Tag!);
            };
            tabMode[i] = rb;
            flowTab.Controls.Add(rb);
        }
        var ganti = Tema.TombolBaru("✎");
        ganti.Margin = new Padding(0, 0, 6, 0);
        new ToolTip().SetToolTip(ganti, "Ganti nama mode ini (atau klik kanan tab mode)");
        ganti.Click += (_, _) => GantiNamaMode(lapis);
        flowTab.Controls.Add(ganti);
        atas.Controls.Add(flowTab, 0, 0);

        lblStatus = Tema.Tulisan("", Tema.Huruf, Tema.TeksRedup);
        lblStatus.Margin = new Padding(12, 8, 0, 0);
        atas.Controls.Add(lblStatus, 1, 0);

        var flowKanan = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        var reset = Tema.TombolBaru("⟲ Reset mode");
        reset.Click += (_, _) => ResetMode();
        var cek = Tema.TombolBaru("🔍 Cek tombol");
        cek.Click += (_, _) => MintaCekTombol?.Invoke();
        var atur2 = Tema.TombolBaru("⚙ Pengaturan");
        atur2.Click += (_, _) => MintaPengaturan?.Invoke();
        foreach (var b in new[] { reset, cek, atur2 })
        {
            b.Margin = new Padding(6, 0, 0, 0);
            flowKanan.Controls.Add(b);
        }
        atas.Controls.Add(flowKanan, 2, 0);

        // ---------------- isi: numpad kiri, pengaturan kanan
        var tengah = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Tema.Latar, Padding = new Padding(14, 0, 14, 8) };
        tengah.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        tengah.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));

        var kiri = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, BackColor = Tema.Panel, Margin = new Padding(0, 0, 10, 0) };
        kiri.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        kiri.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        papan = new PapanNumpad { Dock = DockStyle.Fill };
        papan.TombolDiklik += id =>
        {
            if (id == Tombol.NumLock)
            {
                atur.Kosong();
                papan.Terpilih = null;
                Status("NumLock dipakai untuk mengganti mode — tidak bisa diberi fungsi lain.");
                return;
            }
            Pilih(id);
        };
        kiri.Controls.Add(papan, 0, 0);
        var legenda = Tema.Tulisan(
            "Ketuk NumLock = ganti Mode 1 ⇄ Mode 2   ·   Tahan NumLock + tombol = lapis Tahan\n" +
            "Tahan NumLock 2 detik = NumDeck tidur (numpad jadi angka biasa)   ·   Tombol garis putus-putus = belum diatur",
            Tema.HurufKecil, Tema.TeksRedup, false);
        legenda.Dock = DockStyle.Fill;
        legenda.Height = 44;
        legenda.TextAlign = ContentAlignment.MiddleCenter;
        kiri.Controls.Add(legenda, 0, 1);
        tengah.Controls.Add(kiri, 0, 0);

        atur = new PanelAtur(setelan, pelaksana, kait) { Dock = DockStyle.Fill, Margin = new Padding(0) };
        atur.Berubah += () => papan.Invalidate();
        tengah.Controls.Add(atur, 1, 0);

        // ---------------- bawah
        var bawah = Tema.Tulisan($"NumDeck v{Versi.Nama}  ·  {Versi.Pencipta}  ·  Bengkel SuS", Tema.HurufKecil, Tema.TeksRedup, false);
        bawah.Dock = DockStyle.Bottom;
        bawah.Height = 22;
        bawah.Padding = new Padding(16, 0, 0, 4);

        Controls.Add(tengah);
        Controls.Add(bawah);
        Controls.Add(atas);

        kait.TombolFisik += TombolFisik;
        kait.KeadaanBerubah += KeadaanBerubah;

        PerbaruiNamaTab();
        tabMode[(int)kait.ModeKini].Checked = true;
        PerbaruiStatus();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.JudulGelap(this);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        kait.SamakanNumLock();
        kait.HanyaPilih = true;      // selama jendela ini aktif: menekan numpad = memilih tombol, bukan menjalankan fungsi
        PerbaruiStatus();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        kait.HanyaPilih = false;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // tutup = sembunyikan ke tray; keluar lewat menu tray
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            kait.HanyaPilih = false;
            return;
        }
        kait.TombolFisik -= TombolFisik;
        kait.KeadaanBerubah -= KeadaanBerubah;
        base.OnFormClosing(e);
    }

    // ------------------------------------------------------------------ kejadian dari penangkap tombol
    private void TombolFisik(string id, bool turun)
    {
        if (!IsHandleCreated || IsDisposed) return;
        BeginInvoke(() =>
        {
            papan.Nyala(id, turun);
            if (turun && Visible && ContainsFocus && id != Tombol.NumLock && kait.HanyaPilih && atur.IdTombol != id)
            {
                // tombol asli ditekan saat jendela aktif: langsung pilih tombol itu (di lapis Tahan kalau NumLock ditahan)
                if (kait.NumLockDitahan && lapis != Lapis.Tahan) tabMode[(int)Lapis.Tahan].Checked = true;
                Pilih(id);
            }
        });
    }

    private void KeadaanBerubah()
    {
        if (!IsHandleCreated || IsDisposed) return;
        BeginInvoke(() =>
        {
            // tab mengikuti lampu NumLock (kecuali sedang mengatur lapis Tahan)
            if (lapis != Lapis.Tahan) tabMode[(int)kait.ModeKini].Checked = true;
            PerbaruiStatus();
        });
    }

    // ------------------------------------------------------------------ mode / tombol
    private void PilihLapis(Lapis l)
    {
        lapis = l;
        papan.Tampilkan(setelan, l);
        var id = atur.IdTombol;
        if (id != null) atur.Muat(l, id);
        PerbaruiStatus();
    }

    private void Pilih(string id)
    {
        papan.Terpilih = id;
        atur.Muat(lapis, id);
    }

    private void PerbaruiNamaTab()
    {
        string[] lampu = { "💡 mati", "💡 nyala", "⇩ tahan" };
        for (int i = 0; i < 3; i++)
            tabMode[i].Text = $"{setelan.NamaLapis((Lapis)i)}  ({lampu[i]})";
    }

    private void PerbaruiStatus()
    {
        papan.LampuNumLock = kait.NumLockNyala;
        papan.Tidur = kait.Tidur;
        papan.Invalidate();
        if (kait.Tidur)
        {
            lblStatus.Text = "😴 NumDeck tidur — numpad jadi angka biasa. Tahan NumLock 2 detik untuk bangun.";
            lblStatus.ForeColor = Tema.Kuning;
            return;
        }
        lblStatus.ForeColor = Tema.TeksRedup;
        lblStatus.Text = $"Aktif sekarang: {setelan.NamaLapis(kait.ModeKini)}" +
                         (lapis == Lapis.Tahan ? "   ·   sedang mengatur lapis Tahan NumLock" : "");
    }

    private void Status(string teks)
    {
        lblStatus.Text = teks;
        lblStatus.ForeColor = Tema.TeksRedup;
    }

    private void GantiNamaMode(Lapis l)
    {
        var nama = Masukan.Tanya(this, "Nama mode", $"Nama untuk {Tombol.NamaLapis(l)} (mis. Game, Kerja, Streaming):", setelan.NamaLapis(l));
        if (string.IsNullOrWhiteSpace(nama)) return;
        nama = nama.Trim();
        if (nama.Length > 20) nama = nama[..20];
        setelan.Ubah(s =>
        {
            switch (l)
            {
                case Lapis.Mode1: s.NamaMode1 = nama; break;
                case Lapis.Mode2: s.NamaMode2 = nama; break;
                default: s.NamaTahan = nama; break;
            }
        });
        PerbaruiNamaTab();
        PerbaruiStatus();
    }

    private void ResetMode()
    {
        var r = MessageBox.Show(this, $"Kosongkan SEMUA tombol di \"{setelan.NamaLapis(lapis)}\"?\nTombol di mode lain tidak berubah.",
            "Reset mode", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (r != DialogResult.Yes) return;
        setelan.KosongkanLapis(lapis);
        papan.Invalidate();
        if (atur.IdTombol is { } id) atur.Muat(lapis, id);
    }

    public void Segarkan()
    {
        PerbaruiNamaTab();
        papan.Tampilkan(setelan, lapis);
        if (atur.IdTombol is { } id) atur.Muat(lapis, id);
        PerbaruiStatus();
    }
}

/// <summary>Kotak isian sederhana.</summary>
internal static class Masukan
{
    public static string? Tanya(IWin32Window? pemilik, string judul, string pertanyaan, string awal)
    {
        using var f = new Form
        {
            Text = judul, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, BackColor = Tema.Panel, ForeColor = Tema.Teks,
            ClientSize = new Size(420, 140), Font = Tema.Huruf,
        };
        var l = Tema.Tulisan(pertanyaan, Tema.Huruf, Tema.Teks, false);
        l.SetBounds(16, 14, 388, 36);
        var t = new TextBox { Text = awal };
        Tema.KotakTeks(t);
        t.SetBounds(16, 54, 388, 28);
        var ok = Tema.TombolBaru("Simpan", true, 100);
        ok.SetBounds(196, 96, 100, 32);
        ok.DialogResult = DialogResult.OK;
        var batal = Tema.TombolBaru("Batal", false, 100);
        batal.SetBounds(304, 96, 100, 32);
        batal.DialogResult = DialogResult.Cancel;
        f.Controls.AddRange(new Control[] { l, t, ok, batal });
        f.AcceptButton = ok;
        f.CancelButton = batal;
        f.Shown += (_, _) => { Tema.JudulGelap(f); t.SelectAll(); t.Focus(); };
        return f.ShowDialog(pemilik) == DialogResult.OK ? t.Text : null;
    }
}
