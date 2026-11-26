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
    private readonly Dictionary<Lapis, RadioButton> tabMode = new();
    private readonly FlowLayoutPanel flowTab;
    private readonly Button btnGantiNama;
    private readonly Label lblStatus;
    private readonly Button btnProfil;
    private Lapis lapis = Lapis.Mode1;

    /// <summary>Minta jendela lain dibuka (diisi oleh AplikasiNumDeck).</summary>
    public event Action? MintaPengaturan;
    public event Action? MintaCekTombol;
    /// <summary>Profil berganti (untuk tray / tulisan pojok).</summary>
    public event Action? ProfilBerganti;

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

        // ---------------- bar atas: tab mode (kiri), profil + tombol (kanan), status (baris kedua)
        var atas = new TableLayoutPanel { Dock = DockStyle.Top, Height = 88, AutoSize = true, ColumnCount = 2, RowCount = 2, BackColor = Tema.Latar, Padding = new Padding(14, 12, 14, 4) };
        atas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        atas.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        atas.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        atas.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        flowTab = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(760, 0), Margin = new Padding(0) };
        btnGantiNama = Tema.TombolBaru("✎");
        btnGantiNama.Margin = new Padding(0, 0, 6, 4);
        new ToolTip().SetToolTip(btnGantiNama, "Ganti nama mode / menu ini (atau klik kanan tab-nya)");
        btnGantiNama.Click += (_, _) => GantiNamaMode(lapis);
        BangunTab();
        atas.Controls.Add(flowTab, 0, 0);

        var flowKanan = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        btnProfil = Tema.TombolBaru("📁 Profil ▾");
        btnProfil.Click += (_, _) => MenuProfil().Show(btnProfil, new Point(0, btnProfil.Height));
        var cek = Tema.TombolBaru("🔍 Cek tombol");
        cek.Click += (_, _) => MintaCekTombol?.Invoke();
        var atur2 = Tema.TombolBaru("⚙ Pengaturan");
        atur2.Click += (_, _) => MintaPengaturan?.Invoke();
        foreach (var b in new[] { btnProfil, cek, atur2 })
        {
            b.Margin = new Padding(6, 0, 0, 0);
            flowKanan.Controls.Add(b);
        }
        atas.Controls.Add(flowKanan, 1, 0);

        lblStatus = Tema.Tulisan("", Tema.Huruf, Tema.TeksRedup, false);
        lblStatus.Dock = DockStyle.Fill;
        lblStatus.AutoEllipsis = true;
        lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        lblStatus.Margin = new Padding(2, 6, 0, 0);
        atas.Controls.Add(lblStatus, 0, 1);
        atas.SetColumnSpan(lblStatus, 2);

        // ---------------- isi: numpad kiri, pengaturan kanan
        var tengah = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Tema.Latar, Padding = new Padding(14, 0, 14, 8) };
        tengah.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        tengah.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));

        var kiri = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, BackColor = Tema.Panel, Margin = new Padding(0, 0, 10, 0) };
        kiri.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        kiri.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        kiri.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var aksiMode = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(10, 10, 10, 0), Margin = new Padding(0) };
        var hantu = Tema.TombolBaru("👻 Isi tombol hantu");
        new ToolTip().SetToolTip(hantu, "Isi tombol di mode ini dengan tombol tambahan F13–F24 sekaligus (semuanya beda, bisa dipasang di Discord / OBS / game)");
        hantu.Click += (_, _) => IsiHantu();
        var reset = Tema.TombolBaru("⟲ Reset mode");
        reset.Click += (_, _) => ResetMode();
        hantu.Margin = new Padding(0, 0, 6, 0);
        aksiMode.Controls.Add(hantu);
        aksiMode.Controls.Add(reset);
        kiri.Controls.Add(aksiMode, 0, 0);
        papan = new PapanNumpad { Dock = DockStyle.Fill };
        papan.TombolDiklik += KlikTombol;
        kiri.Controls.Add(papan, 0, 1);
        var legenda = Tema.Tulisan(
            "Ketuk NumLock = ganti mode   ·   Tahan NumLock + tombol = lapis Tahan\n" +
            "Tahan NumLock 2 detik = tidur (numpad jadi angka biasa)\n" +
            "Garis putus-putus = tombol belum diatur",
            Tema.HurufKecil, Tema.TeksRedup, false);
        legenda.Dock = DockStyle.Fill;
        legenda.Height = 56;
        legenda.TextAlign = ContentAlignment.MiddleCenter;
        kiri.Controls.Add(legenda, 0, 2);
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

        PilihTab(kait.ModeKini);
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
                if (kait.NumLockDitahan && lapis != Lapis.Tahan) PilihTab(Lapis.Tahan);
                else if (!kait.NumLockDitahan && lapis != kait.ModeKini && lapis != Lapis.Tahan) PilihTab(kait.ModeKini);
                if (setelan.MenuDariTombol(lapis, id) != null)
                {
                    KlikTombol(id);
                    return;
                }
                Pilih(id);
                Status($"Tombol {Tombol.Info(id)?.Label} dipilih (fungsinya tidak dijalankan karena jendela NumDeck sedang aktif — klik jendela lain untuk mencoba).");
            }
        });
    }

    private void KeadaanBerubah()
    {
        if (!IsHandleCreated || IsDisposed) return;
        BeginInvoke(() =>
        {
            // tab mengikuti lampu NumLock (kecuali sedang mengatur lapis Tahan)
            if (lapis != Lapis.Tahan) PilihTab(kait.ModeKini);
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

    /// <summary>Tombol di gambar diklik (atau tombol asli ditekan saat jendela aktif).</summary>
    private void KlikTombol(string id)
    {
            if (id == Tombol.NumLock)
            {
                atur.Kosong();
                papan.Terpilih = null;
                Status("NumLock dipakai untuk mengganti mode — tidak bisa diberi fungsi lain.");
                return;
            }
            if (setelan.MenuDariTombol(lapis, id) is { } tujuan)
            {
                // tombol pindah menu: buka tab menu tujuannya (atau kembali ke Mode 2)
                PilihTab(tujuan == lapis ? Lapis.Mode2 : tujuan);
                Status($"Tombol {Tombol.Info(id)?.Label} dipakai untuk pindah ke {setelan.NamaLapis(tujuan)} (atur jumlah menu di ⚙ Pengaturan).");
                return;
            }
            Pilih(id);
        }

    private void Pilih(string id)
    {
        papan.Terpilih = id;
        atur.Muat(lapis, id);
    }

    /// <summary>Tab: Mode 1, Mode 2, Menu 3–5 (sesuai pengaturan), Tahan NumLock.</summary>
    private void BangunTab()
    {
        flowTab.SuspendLayout();
        foreach (var rb in tabMode.Values) rb.Dispose();
        tabMode.Clear();
        flowTab.Controls.Clear();
        var urutan = new List<Lapis> { Lapis.Mode1, Lapis.Mode2 };
        urutan.AddRange(setelan.MenuTambahan);
        urutan.Add(Lapis.Tahan);
        foreach (var l in urutan)
        {
            var rb = new RadioButton { Appearance = Appearance.Button, AutoSize = true, Tag = l, Margin = new Padding(0, 0, 6, 4), Padding = new Padding(8, 4, 8, 4), TextAlign = ContentAlignment.MiddleCenter };
            Tema.Datar(rb);
            rb.FlatAppearance.CheckedBackColor = Tombol.AdalahMenuTambahan(l) ? Tema.Ungu : Tema.Aksen;
            rb.CheckedChanged += (_, _) =>
            {
                if (rb.Checked) PilihLapis((Lapis)rb.Tag!);
            };
            rb.MouseUp += (_, e) =>
            {
                if (e.Button == MouseButtons.Right) GantiNamaMode((Lapis)rb.Tag!);
            };
            tabMode[l] = rb;
            flowTab.Controls.Add(rb);
        }
        flowTab.Controls.Add(btnGantiNama);
        flowTab.ResumeLayout();
        PerbaruiNamaTab();
    }

    private void PilihTab(Lapis l)
    {
        if (tabMode.TryGetValue(l, out var rb)) rb.Checked = true;
        else if (tabMode.TryGetValue(Lapis.Mode2, out var m2) && Tombol.AdalahMenuTambahan(l)) m2.Checked = true;
    }

    private void PerbaruiNamaTab()
    {
        foreach (var (l, rb) in tabMode)
        {
            string ket = l switch
            {
                Lapis.Mode1 => "💡 mati",
                Lapis.Mode2 => "💡 nyala",
                Lapis.Tahan => "⇩ tahan",
                _ => "💡 + " + (Tombol.TombolMenu.FirstOrDefault(t => t.Menu == l).Id switch { "Bagi" => "/", "Kali" => "*", _ => "−" }),
            };
            rb.Text = $"{setelan.NamaLapis(l)}  ({ket})";
        }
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
        papan.TeksMode = setelan.NamaLapis(kait.ModeKini);
        lblStatus.Text = $"Profil: {setelan.ProfilAktif}   ·   Aktif: {setelan.NamaLapis(kait.ModeKini)}" +
                         (lapis == Lapis.Tahan ? "   ·   mengatur lapis Tahan NumLock" : "") +
                         "   ·   ⓘ Selama jendela ini aktif, numpad hanya MEMILIH tombol. Klik desktop / jendela lain untuk memakai fungsinya.";
        btnProfil.Text = $"📁 {Potong(setelan.ProfilAktif, 18)} ▾";
    }

    private static string Potong(string s, int n) => s.Length > n ? s[..(n - 1)] + "…" : s;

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
        setelan.AturNamaLapis(l, nama);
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

    private void IsiHantu()
    {
        var nama = setelan.NamaLapis(lapis);
        var r = MessageBox.Show(this,
            $"Isi tombol di \"{nama}\" dengan tombol hantu (F13–F24, tiap mode/menu memakai kombinasi berbeda)?\n\n" +
            "Semua tombol mendapat tombol tambahan yang berbeda — tinggal dipasang di pengaturan shortcut Discord / OBS / game " +
            "(klik kolom shortcut-nya, lalu tekan tombol numpadnya).\n\n" +
            "YES = timpa semua tombol di mode ini\nNO = isi tombol yang masih kosong saja\nCANCEL = batal",
            "Isi tombol hantu", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (r == DialogResult.Cancel) return;
        int n = setelan.IsiHantu(lapis, r == DialogResult.Yes);
        papan.Invalidate();
        if (atur.IdTombol is { } id) atur.Muat(lapis, id);
        Status(n == 0 ? "Tidak ada tombol kosong di mode ini." : $"👻 {n} tombol diisi tombol hantu.");
    }

    // ------------------------------------------------------------------ profil
    private ContextMenuStrip MenuProfil()
    {
        var m = new ContextMenuStrip { Font = Tema.Huruf, ShowCheckMargin = true, ShowImageMargin = false };
        foreach (var nama in setelan.DaftarProfil())
        {
            var item = new ToolStripMenuItem(nama) { Checked = nama == setelan.ProfilAktif };
            item.Click += (_, _) =>
            {
                if (nama == setelan.ProfilAktif) return;
                setelan.GantiProfil(nama);
                SetelahGantiProfil($"Pindah ke profil \"{nama}\"");
            };
            m.Items.Add(item);
        }
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("➕ Profil baru (kosong)…", null, (_, _) =>
        {
            var nama = Masukan.Tanya(this, "Profil baru", "Nama profil baru (mis. Game, Kerja, Streaming):", "Profil baru");
            if (string.IsNullOrWhiteSpace(nama)) return;
            var jadi = setelan.ProfilBaru(nama, null);
            SetelahGantiProfil($"Profil \"{jadi}\" dibuat (masih kosong)");
        });
        m.Items.Add("📋 Salin jadi profil baru…", null, (_, _) =>
        {
            var nama = Masukan.Tanya(this, "Salin profil", "Nama untuk salinan profil ini:", setelan.ProfilAktif + " (salinan)");
            if (string.IsNullOrWhiteSpace(nama)) return;
            var jadi = setelan.ProfilBaru(nama, setelan.AmbilIsi());
            SetelahGantiProfil($"Profil \"{jadi}\" dibuat dari salinan");
        });
        m.Items.Add("✎ Ganti nama profil…", null, (_, _) =>
        {
            var nama = Masukan.Tanya(this, "Ganti nama profil", "Nama baru:", setelan.ProfilAktif);
            if (string.IsNullOrWhiteSpace(nama)) return;
            setelan.GantiNamaProfil(nama);
            SetelahGantiProfil(null);
        });
        var hapus = new ToolStripMenuItem("🗑 Hapus profil ini…", null, (_, _) =>
        {
            if (MessageBox.Show(this, $"Hapus profil \"{setelan.ProfilAktif}\"? Semua fungsi tombol di profil ini hilang.",
                    "Hapus profil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            setelan.HapusProfilAktif();
            SetelahGantiProfil($"Profil dihapus. Sekarang: \"{setelan.ProfilAktif}\"");
        }) { Enabled = setelan.DaftarProfil().Count > 1 };
        m.Items.Add(hapus);
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("💾 Simpan profil ke file…", null, (_, _) =>
        {
            using var dlg = new SaveFileDialog { Filter = "Profil NumDeck (*.numdeck.json)|*.numdeck.json", FileName = setelan.ProfilAktif + ".numdeck.json" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                setelan.EksporProfil(dlg.FileName);
                Status($"💾 Profil disimpan ke {Path.GetFileName(dlg.FileName)}");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Gagal menyimpan: " + ex.Message, "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        });
        m.Items.Add("📂 Muat profil dari file…", null, (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Profil NumDeck (*.numdeck.json;*.json)|*.numdeck.json;*.json" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var jadi = setelan.ImporProfil(dlg.FileName);
                SetelahGantiProfil($"📂 Profil \"{jadi}\" dimuat");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "File tidak bisa dibaca: " + ex.Message, "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        });
        return m;
    }

    private void SetelahGantiProfil(string? pesan)
    {
        Segarkan();
        ProfilBerganti?.Invoke();
        if (pesan != null) Status(pesan);
    }

    public void Segarkan()
    {
        var lama = lapis;
        BangunTab();
        if (tabMode.ContainsKey(lama)) PilihTab(lama);
        else PilihTab(Lapis.Mode2);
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
