using System.Drawing;
using System.Windows.Forms;
using NumDeck.Inti;

namespace NumDeck.Tampilan;

/// <summary>
/// Panel kanan: pengaturan satu tombol. Isinya berubah sesuai jenis fungsi yang dipilih
/// (folder, aplikasi, website, tombol tambahan, shortcut, media, teks, kunci PC).
/// </summary>
internal sealed class PanelAtur : Panel
{
    private enum Pilihan { Folder, Aplikasi, Website, Tombol, Shortcut, Media, Mixer, Teks, KunciPc }

    private static readonly (Pilihan P, string Teks)[] DaftarJenis =
    {
        (Pilihan.Folder, "📁 Buka folder"),
        (Pilihan.Aplikasi, "🚀 Buka aplikasi / file"),
        (Pilihan.Website, "🌐 Buka website"),
        (Pilihan.Tombol, "👻 Tombol tambahan"),
        (Pilihan.Shortcut, "⌨ Shortcut"),
        (Pilihan.Media, "🎵 Media / musik"),
        (Pilihan.Mixer, "🎚 Volume per aplikasi"),
        (Pilihan.Teks, "✏ Ketik teks"),
        (Pilihan.KunciPc, "🔒 Kunci PC"),
    };

    private readonly Setelan setelan;
    private readonly Pelaksana pelaksana;
    private readonly Kait kait;

    private Lapis lapis = Lapis.Mode1;
    private string? id;
    private Aksi draf = new();
    private Pilihan? pilihan;
    private string namaOtomatis = "";
    private bool memuat;

    private readonly Label lblJudul;
    private readonly Label lblSub;
    private readonly TextBox txtNama;
    private readonly Button btnIkon;
    private readonly FlowLayoutPanel flowJenis;
    private readonly Panel panelDetail;
    private readonly Label lblPesan;
    private readonly Button btnCoba, btnKosongkan, btnSimpan;
    private readonly CheckBox chkDiam;
    private readonly Label lblKosong;
    private readonly TableLayoutPanel isi;

    /// <summary>Fungsi tombol disimpan / dikosongkan.</summary>
    public event Action? Berubah;

    public PanelAtur(Setelan setelan, Pelaksana pelaksana, Kait kait)
    {
        this.setelan = setelan;
        this.pelaksana = pelaksana;
        this.kait = kait;
        BackColor = Tema.Panel;
        Padding = new Padding(18, 14, 18, 14);
        Font = Tema.Huruf;
        ForeColor = Tema.Teks;

        lblKosong = Tema.Tulisan("Klik tombol di gambar numpad\n— atau tekan tombol aslinya di keyboard —\nuntuk mengatur fungsinya.", Tema.HurufTebal, Tema.TeksRedup, false);
        lblKosong.Dock = DockStyle.Fill;
        lblKosong.TextAlign = ContentAlignment.MiddleCenter;

        isi = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, BackColor = Tema.Panel, Visible = false };
        for (int i = 0; i < 7; i++) isi.RowStyles.Add(new RowStyle(i == 4 ? SizeType.Percent : SizeType.AutoSize, 100));

        // judul
        var judul = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
        lblJudul = Tema.Tulisan("Tombol", Tema.HurufJudul);
        lblSub = Tema.Tulisan("", Tema.HurufKecil, Tema.TeksRedup);
        judul.Controls.Add(lblJudul);
        judul.Controls.Add(lblSub);
        isi.Controls.Add(judul, 0, 0);

        // nama + ikon
        var barisNama = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 6) };
        barisNama.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        barisNama.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        barisNama.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var lblNama = Tema.Tulisan("Nama:");
        lblNama.Margin = new Padding(0, 7, 6, 0);
        txtNama = new TextBox { Dock = DockStyle.Fill, MaxLength = 24, Margin = new Padding(0, 3, 8, 0) };
        Tema.KotakTeks(txtNama);
        btnIkon = Tema.TombolBaru("Ikon ▾");
        btnIkon.AutoSize = false;
        btnIkon.Size = new Size(92, 34);
        btnIkon.Click += (_, _) => PilihIkon();
        barisNama.Controls.Add(lblNama, 0, 0);
        barisNama.Controls.Add(txtNama, 1, 0);
        barisNama.Controls.Add(btnIkon, 2, 0);
        isi.Controls.Add(barisNama, 0, 1);

        var lblJenis = Tema.Tulisan("Fungsi tombol:", Tema.HurufTebal);
        lblJenis.Margin = new Padding(0, 6, 0, 4);
        isi.Controls.Add(lblJenis, 0, 2);

        flowJenis = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, Margin = new Padding(0, 0, 0, 8) };
        foreach (var (p, teks) in DaftarJenis)
        {
            var rb = new RadioButton
            {
                Text = teks, Tag = p, Appearance = Appearance.Button, AutoSize = true, Font = Tema.Huruf,
                Margin = new Padding(0, 0, 6, 6), Padding = new Padding(4, 2, 4, 2), TextAlign = ContentAlignment.MiddleCenter,
            };
            Tema.Datar(rb);
            rb.FlatAppearance.CheckedBackColor = Tema.Aksen;
            rb.CheckedChanged += (_, _) =>
            {
                if (rb.Checked && !memuat) PilihJenis((Pilihan)rb.Tag!, true);
            };
            flowJenis.Controls.Add(rb);
        }
        isi.Controls.Add(flowJenis, 0, 3);

        panelDetail = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Panel, AutoScroll = true, Margin = new Padding(0) };
        isi.Controls.Add(panelDetail, 0, 4);

        lblPesan = Tema.Tulisan("", Tema.HurufKecil, Tema.TeksRedup, false);
        lblPesan.Dock = DockStyle.Top;
        lblPesan.Height = 34;
        isi.Controls.Add(lblPesan, 0, 5);

        var barisTombol = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 4, 0, 0) };
        btnSimpan = Tema.TombolBaru("💾 Simpan", true);
        btnKosongkan = Tema.TombolBaru("⟲ Kosongkan");
        btnCoba = Tema.TombolBaru("▶ Coba");
        btnSimpan.Click += (_, _) => Simpan();
        btnKosongkan.Click += (_, _) => Kosongkan();
        btnCoba.Click += (_, _) => Coba();
        barisTombol.Controls.Add(btnSimpan);
        barisTombol.Controls.Add(btnKosongkan);
        barisTombol.Controls.Add(btnCoba);
        chkDiam = new CheckBox
        {
            Text = "🔕 Tanpa notif", AutoSize = true, Font = Tema.HurufKecil, ForeColor = Tema.TeksRedup, Margin = new Padding(0, 9, 10, 0),
        };
        new ToolTip().SetToolTip(chkDiam, "Jangan tampilkan tulisan di pojok layar saat tombol ini ditekan (mis. tombol volume yang sering ditekan).");
        chkDiam.CheckedChanged += (_, _) =>
        {
            if (!memuat) draf.TanpaNotif = chkDiam.Checked;
        };
        barisTombol.Controls.Add(chkDiam);
        isi.Controls.Add(barisTombol, 0, 6);

        Controls.Add(isi);
        Controls.Add(lblKosong);
    }

    // ------------------------------------------------------------------ memuat tombol
    public string? IdTombol => id;

    public void Muat(Lapis l, string idTombol)
    {
        BerhentiRekam();
        lapis = l;
        id = idTombol;
        lblKosong.Visible = false;
        isi.Visible = true;
        var info = Tombol.Info(idTombol);
        lblJudul.Text = $"Tombol  {info?.Label.Replace("\n", " ") ?? idTombol}";
        lblSub.Text = $"{setelan.NamaLapis(l)}  ·  {Tombol.NamaLapis(l)}";
        Pesan("");

        var ada = setelan.Ambil(l, idTombol);
        draf = ada?.Salin() ?? new Aksi();
        txtNama.Text = draf.Nama;
        namaOtomatis = draf.Nama;
        memuat = true;
        chkDiam.Checked = draf.TanpaNotif;
        memuat = false;
        PerbaruiIkon();
        btnKosongkan.Enabled = ada != null;

        Pilihan? p = draf.Jenis switch
        {
            JenisAksi.Folder => Pilihan.Folder,
            JenisAksi.Buka => EsWeb(draf.Nilai) ? Pilihan.Website : Pilihan.Aplikasi,
            JenisAksi.Tombol => Pilihan.Tombol,
            JenisAksi.Shortcut => Pilihan.Shortcut,
            JenisAksi.Media => Pilihan.Media,
            JenisAksi.Mixer => Pilihan.Mixer,
            JenisAksi.Teks => Pilihan.Teks,
            JenisAksi.KunciPc => Pilihan.KunciPc,
            _ => null,
        };
        pilihan = null;
        memuat = true;
        foreach (RadioButton rb in flowJenis.Controls) rb.Checked = p != null && (Pilihan)rb.Tag! == p;
        memuat = false;
        if (p == null)
        {
            panelDetail.Controls.Clear();
            var petunjuk = Tema.Tulisan("Tombol ini belum diatur. Pilih fungsinya di atas.", Tema.Huruf, Tema.TeksRedup);
            petunjuk.Margin = new Padding(0, 8, 0, 0);
            panelDetail.Controls.Add(petunjuk);
        }
        else if (pilihan != p)
        {
            PilihJenis(p.Value, false);
        }
    }

    public void Kosong()
    {
        BerhentiRekam();
        id = null;
        isi.Visible = false;
        lblKosong.Visible = true;
    }

    private static bool EsWeb(string s) =>
        s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------------ jenis & detail
    private void PilihJenis(Pilihan p, bool olehPengguna)
    {
        if (pilihan == p) return;
        BerhentiRekam();
        pilihan = p;
        if (olehPengguna)
        {
            // jenis diganti: mulai dari kosong (nama & ikon pilihan pengguna dipertahankan)
            var nama = txtNama.Text;
            var ikon = draf.Ikon;
            draf = new Aksi { Nama = nama, Ikon = ikon, TanpaNotif = chkDiam.Checked };
            if (p == Pilihan.KunciPc) UsulNama("Kunci PC");
        }
        draf.Jenis = p switch
        {
            Pilihan.Folder => JenisAksi.Folder,
            Pilihan.Aplikasi or Pilihan.Website => JenisAksi.Buka,
            Pilihan.Tombol => JenisAksi.Tombol,
            Pilihan.Shortcut => JenisAksi.Shortcut,
            Pilihan.Media => JenisAksi.Media,
            Pilihan.Mixer => JenisAksi.Mixer,
            Pilihan.Teks => JenisAksi.Teks,
            _ => JenisAksi.KunciPc,
        };
        panelDetail.SuspendLayout();
        panelDetail.Controls.Clear();
        Control detail = p switch
        {
            Pilihan.Folder => DetailFolder(),
            Pilihan.Aplikasi => DetailAplikasi(),
            Pilihan.Website => DetailWebsite(),
            Pilihan.Tombol => DetailTombol(),
            Pilihan.Shortcut => DetailShortcut(),
            Pilihan.Media => DetailMedia(),
            Pilihan.Mixer => DetailMixer(),
            Pilihan.Teks => DetailTeks(),
            _ => Keterangan("Tombol ini mengunci PC (sama seperti Win + L). Buka lagi dengan PIN / kata sandi Windows."),
        };
        detail.Dock = DockStyle.Fill;
        panelDetail.Controls.Add(detail);
        panelDetail.ResumeLayout();
        PerbaruiIkon();
    }

    private static FlowLayoutPanel Kolom() => new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Tema.Panel, Padding = new Padding(0, 4, 0, 0),
    };

    private static Label Keterangan(string teks)
    {
        var l = Tema.Tulisan(teks, Tema.HurufKecil, Tema.TeksRedup, false);
        l.MaximumSize = new Size(460, 0);
        l.AutoSize = true;
        l.Margin = new Padding(0, 4, 0, 6);
        return l;
    }

    private Control DetailFolder()
    {
        var k = Kolom();
        k.Controls.Add(Tema.Tulisan("Folder cepat:", Tema.HurufTebal));
        var flow = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(470, 0), WrapContents = true, Margin = new Padding(0, 4, 0, 6) };
        foreach (var f in Folder.Khusus)
        {
            var b = Tema.TombolBaru($"{f.Ikon} {f.Nama}");
            b.Margin = new Padding(0, 0, 6, 6);
            if (draf.Nilai == "khusus:" + f.Kunci) b.BackColor = Tema.Aksen;
            b.Click += (_, _) =>
            {
                draf.Nilai = "khusus:" + f.Kunci;
                UsulNama(f.Nama);
                PilihJenisUlang();
            };
            flow.Controls.Add(b);
        }
        k.Controls.Add(flow);
        var lain = Tema.TombolBaru("📂 Pilih folder lain…");
        lain.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { Description = "Pilih folder yang dibuka tombol ini", UseDescriptionForTitle = true };
            if (!draf.Nilai.StartsWith("khusus:") && Directory.Exists(draf.Nilai)) dlg.SelectedPath = draf.Nilai;
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                draf.Nilai = dlg.SelectedPath;
                UsulNama(new DirectoryInfo(dlg.SelectedPath).Name);
                PilihJenisUlang();
            }
        };
        k.Controls.Add(lain);
        if (!string.IsNullOrEmpty(draf.Nilai))
        {
            string jalur;
            try { jalur = Folder.Jalur(draf.Nilai); } catch { jalur = draf.Nilai; }
            k.Controls.Add(Keterangan("Dipilih: " + jalur));
        }
        k.Controls.Add(PilihanPerilaku());
        return k;
    }

    /// <summary>"Kalau sudah terbuka": seperti ikon taskbar (bawa ke depan / ciutkan), tutup, atau selalu buka baru.</summary>
    private Control PilihanPerilaku(string? catatan = null)
    {
        var panel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 12, 0, 0) };
        panel.Controls.Add(Tema.Tulisan("Kalau sudah terbuka:", Tema.HurufTebal));
        var pilihan = new (string Nilai, string Teks)[]
        {
            ("", "Bawa ke depan · tekan lagi = ciutkan (seperti taskbar)"),
            ("tutup", "Bawa ke depan · tekan lagi = tutup"),
            ("depan", "Bawa ke depan saja (beberapa jendela = bergantian)"),
            ("baru", "Selalu buka jendela baru"),
        };
        var cmb = new ComboBox
        {
            Width = 440, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Tema.Kartu, ForeColor = Tema.Teks,
            FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 4, 0, 2),
        };
        foreach (var p in pilihan) cmb.Items.Add(p.Teks);
        var kini = draf.Perilaku == "ciutkan" ? "" : draf.Perilaku;
        int i = Array.FindIndex(pilihan, p => p.Nilai == kini);
        cmb.SelectedIndex = i < 0 ? 0 : i;
        cmb.SelectedIndexChanged += (_, _) =>
        {
            if (cmb.SelectedIndex >= 0) draf.Perilaku = pilihan[cmb.SelectedIndex].Nilai;
        };
        panel.Controls.Add(cmb);
        panel.Controls.Add(Keterangan(catatan ?? "Jendela yang tertutup jendela lain atau diciutkan langsung muncul di depan; tekan lagi saat sudah di depan untuk menciutkannya."));
        return panel;
    }

    private Control DetailAplikasi()
    {
        var k = Kolom();
        var judul = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        judul.Controls.Add(Tema.Tulisan("Aplikasi di komputer ini:", Tema.HurufTebal));
        var pindai = Tema.TombolBaru("🔄 Pindai ulang");
        pindai.Margin = new Padding(10, 0, 0, 0);
        judul.Controls.Add(pindai);
        k.Controls.Add(judul);
        // ketik untuk menyaring: hanya aplikasi yang namanya cocok yang tersisa di daftar (satu daftar saja)
        var cmb = new ComboBox
        {
            Width = 440, DropDownStyle = ComboBoxStyle.DropDown, BackColor = Tema.Kartu, ForeColor = Tema.Teks, FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 4, 0, 6), DisplayMember = "Nama", MaxDropDownItems = 16,
        };
        var semua = new List<Sistem.AplikasiTerpasang>();
        bool menyaring = false;

        void TampilkanDaftar(IEnumerable<Sistem.AplikasiTerpasang> isi)
        {
            cmb.BeginUpdate();
            cmb.Items.Clear();
            foreach (var a in isi) cmb.Items.Add(a);
            cmb.EndUpdate();
        }

        void Isi(bool ulang)
        {
            var tugas = Sistem.DaftarAplikasi(ulang);
            if (tugas.IsCompletedSuccessfully)
            {
                // sudah pernah dipindai: langsung tampil
                semua = tugas.Result;
                TampilkanDaftar(semua);
                return;
            }
            cmb.Items.Clear();
            cmb.Items.Add("Mencari aplikasi… (hanya sekali)");
            pindai.Enabled = false;
            tugas.ContinueWith(t =>
            {
                if (cmb.IsDisposed) return;
                cmb.BeginInvoke(() =>
                {
                    pindai.Enabled = true;
                    cmb.Items.Clear();
                    if (t.IsFaulted)
                    {
                        cmb.Items.Add("Gagal membaca daftar — klik 🔄 Pindai ulang atau pakai Pilih file");
                        return;
                    }
                    semua = t.Result;
                    TampilkanDaftar(semua);
                });
            });
        }
        pindai.Click += (_, _) => Isi(true);
        Isi(false);

        void Pakai(Sistem.AplikasiTerpasang a)
        {
            draf.Nilai = a.Jalur;
            UsulNama(a.Nama);
            GambarIkon.Lupakan("app:" + a.Jalur);
            PerbaruiIkon();
            PerbaruiDipilih(k);
            BeginInvoke(() => ModeAdmin.SarankanUntuk(a.Jalur, setelan, FindForm()));
        }

        cmb.TextUpdate += (_, _) =>
        {
            if (menyaring || semua.Count == 0) return;
            menyaring = true;
            try
            {
                var teks = cmb.Text;
                var cocok = teks.Length == 0 ? semua : semua.Where(x => x.Nama.Contains(teks, StringComparison.OrdinalIgnoreCase)).ToList();
                TampilkanDaftar(cocok);
                if (cocok.Count > 0 && !cmb.DroppedDown)
                {
                    cmb.DroppedDown = true;
                    Cursor.Current = Cursors.Default;   // kursor mouse kadang hilang saat daftar dibuka dari kode
                }
                else if (cocok.Count == 0 && cmb.DroppedDown)
                {
                    cmb.DroppedDown = false;
                }
                // kembalikan tulisan yang sedang diketik (daftar yang dibuka bisa menggantinya)
                cmb.Text = teks;
                cmb.SelectionStart = teks.Length;
                cmb.SelectionLength = 0;
            }
            finally
            {
                menyaring = false;
            }
        };
        cmb.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            e.Handled = true;
            // Enter: pakai yang disorot, kalau tidak ada pakai hasil saringan pertama
            var pilih = cmb.SelectedItem as Sistem.AplikasiTerpasang
                        ?? semua.FirstOrDefault(x => string.Equals(x.Nama, cmb.Text.Trim(), StringComparison.OrdinalIgnoreCase))
                        ?? cmb.Items.OfType<Sistem.AplikasiTerpasang>().FirstOrDefault();
            cmb.DroppedDown = false;
            if (pilih == null) return;
            menyaring = true;
            cmb.Text = pilih.Nama;
            menyaring = false;
            Pakai(pilih);
        };
        cmb.SelectionChangeCommitted += (_, _) =>
        {
            if (cmb.SelectedItem is Sistem.AplikasiTerpasang a) Pakai(a);
        };
        cmb.DropDownClosed += (_, _) =>
        {
            // daftar ditutup tanpa memilih: kembalikan daftar lengkap untuk pencarian berikutnya
            if (cmb.SelectedItem == null && cmb.Text.Length == 0) TampilkanDaftar(semua);
        };
        k.Controls.Add(cmb);
        var file = Tema.TombolBaru("📄 Pilih file / .exe…");
        file.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Pilih aplikasi atau file yang dibuka tombol ini",
                Filter = "Aplikasi (*.exe;*.lnk;*.bat)|*.exe;*.lnk;*.bat|Semua file (*.*)|*.*",
            };
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                draf.Nilai = dlg.FileName;
                UsulNama(Path.GetFileNameWithoutExtension(dlg.FileName));
                GambarIkon.Lupakan("app:" + dlg.FileName);
                PerbaruiIkon();
                PerbaruiDipilih(k);
                ModeAdmin.SarankanUntuk(dlg.FileName, setelan, FindForm());
            }
        };
        k.Controls.Add(file);
        k.Controls.Add(Keterangan("Ikon tombol otomatis memakai ikon asli aplikasinya. Daftar dipindai sekali lalu disimpan; " +
                                  "baru memasang aplikasi? klik 🔄 Pindai ulang."));
        var dipilih = Keterangan(string.IsNullOrEmpty(draf.Nilai) ? "" : "Dipilih: " + draf.Nilai);
        dipilih.Name = "dipilih";
        k.Controls.Add(dipilih);
        k.Controls.Add(PilihanPerilaku(
            "Jendela yang tertutup jendela lain atau diciutkan langsung muncul di depan; tekan lagi saat sudah di depan untuk menciutkannya. " +
            "(Aplikasi dari Microsoft Store seperti Kalkulator kadang selalu dibuka baru.)"));
        return k;
    }

    private void PerbaruiDipilih(Control k)
    {
        if (k.Controls["dipilih"] is Label l) l.Text = "Dipilih: " + draf.Nilai;
    }

    private Control DetailWebsite()
    {
        var k = Kolom();
        k.Controls.Add(Tema.Tulisan("Alamat website:", Tema.HurufTebal));
        var txt = new TextBox { Width = 440, Margin = new Padding(0, 4, 0, 6), PlaceholderText = "mis. youtube.com" };
        Tema.KotakTeks(txt);
        txt.Text = draf.Nilai;
        txt.TextChanged += (_, _) =>
        {
            draf.Nilai = txt.Text.Trim();
            var host = txt.Text.Trim().Replace("https://", "").Replace("http://", "").Replace("www.", "").Split('/')[0];
            if (host.Length > 0) UsulNama(host.Split('.')[0] is { Length: > 0 } n ? char.ToUpper(n[0]) + n[1..] : host);
        };
        k.Controls.Add(txt);
        var flow = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(470, 0), Margin = new Padding(0, 4, 0, 0) };
        foreach (var (nama, url) in new[] { ("Google", "https://www.google.com"), ("YouTube", "https://www.youtube.com"), ("Gmail", "https://mail.google.com"), ("WhatsApp Web", "https://web.whatsapp.com") })
        {
            var b = Tema.TombolBaru(nama);
            b.Margin = new Padding(0, 0, 6, 6);
            b.Click += (_, _) => { txt.Text = url; UsulNama(nama, paksa: true); };
            flow.Controls.Add(b);
        }
        k.Controls.Add(flow);
        k.Controls.Add(Keterangan("Dibuka di browser bawaan Windows."));
        return k;
    }

    private Control DetailTombol()
    {
        var k = new TableLayoutPanel { ColumnCount = 1, RowCount = 4, BackColor = Tema.Panel };
        k.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        k.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        k.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        k.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        k.Controls.Add(Keterangan("Tombol numpad ini akan menjadi tombol lain. Ditahan = ikut ditahan (cocok untuk push-to-talk). " +
                                  "⭐ F13–F24 = tombol hantu: tidak ada di keyboard biasa, aman dipasang di Discord / OBS / game."), 0, 0);
        var lv = new ListView
        {
            View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, HeaderStyle = ColumnHeaderStyle.Nonclickable,
            BackColor = Tema.Kartu, ForeColor = Tema.Teks, BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Fill, Font = Tema.Huruf,
        };
        lv.Columns.Add("Tombol", 130);
        lv.Columns.Add("Keterangan", 600);
        var grup = new Dictionary<string, ListViewGroup>();
        foreach (var r in Katalog.Rekomendasi)
        {
            if (!grup.TryGetValue(r.Kelompok, out var g))
            {
                g = new ListViewGroup(r.Kelompok, r.Kelompok);
                grup[r.Kelompok] = g;
                lv.Groups.Add(g);
            }
            var item = new ListViewItem(new[] { $"{r.Ikon}  {r.Nama}", r.Keterangan }, g) { Tag = r, ToolTipText = r.Keterangan };
            lv.Items.Add(item);
            if (draf.Vk == r.Vk) item.Selected = true;
        }
        lv.ShowItemToolTips = true;
        // tahan bersama Ctrl / Shift / Alt (mis. Shift+F13) — tetap bisa ditahan
        var barisMod = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
        barisMod.Controls.Add(new Label { Text = "Sekalian tahan:", AutoSize = true, ForeColor = Tema.TeksRedup, Font = Tema.Huruf, Margin = new Padding(0, 5, 6, 0) });
        var namaUsul = () => Katalog.TeksShortcut(draf.Pengubah, draf.Vk).Replace(" + ", "+");
        foreach (var (teks, vkMod) in new[] { ("Ctrl", Katalog.VK_LCONTROL), ("Shift", Katalog.VK_LSHIFT), ("Alt", Katalog.VK_LMENU) })
        {
            var cb = new CheckBox { Text = teks, AutoSize = true, ForeColor = Tema.Teks, Font = Tema.Huruf, Checked = draf.Pengubah.Contains(vkMod), Margin = new Padding(0, 3, 10, 0) };
            cb.CheckedChanged += (_, _) =>
            {
                draf.Pengubah.Remove(vkMod);
                if (cb.Checked) draf.Pengubah.Add(vkMod);
                // urutan tetap rapi: Ctrl, Alt, Shift
                draf.Pengubah = draf.Pengubah.OrderBy(m => m == Katalog.VK_LCONTROL ? 0 : m == Katalog.VK_LMENU ? 1 : 2).ToList();
                if (draf.Vk != 0) UsulNama(namaUsul());
            };
            barisMod.Controls.Add(cb);
        }
        lv.SelectedIndexChanged += (_, _) =>
        {
            if (lv.SelectedItems.Count == 0 || lv.SelectedItems[0].Tag is not Katalog.PilihanTombol r) return;
            draf.Vk = r.Vk;
            draf.Ext = r.Ext;
            UsulNama(draf.Pengubah.Count > 0 ? namaUsul() : r.Nama);
            PerbaruiIkon();
        };
        k.Controls.Add(lv, 0, 1);
        k.Controls.Add(barisMod, 0, 2);
        var tiru = Tema.TombolBaru("🎙 Tiru tombol dari keyboard…");
        tiru.Margin = new Padding(0, 6, 0, 0);
        tiru.Click += (_, _) => MulaiTiru(lv);
        k.Controls.Add(tiru, 0, 3);
        lv.HandleCreated += (_, _) => lv.SelectedItems.Cast<ListViewItem>().FirstOrDefault()?.EnsureVisible();
        return k;
    }

    private Control DetailShortcut()
    {
        var k = Kolom();
        k.Controls.Add(Tema.Tulisan("Kombinasi tombol:", Tema.HurufTebal));
        var tampil = Tema.Tulisan(draf.Vk == 0 ? "(belum direkam)" : Katalog.TeksShortcut(draf.Pengubah, draf.Vk), Tema.HurufBesar, Tema.Aksen);
        tampil.Margin = new Padding(0, 6, 0, 6);
        tampil.Name = "tampil";
        k.Controls.Add(tampil);
        var rekam = Tema.TombolBaru("⏺ Rekam kombinasi", true);
        rekam.Click += (_, _) => MulaiRekamShortcut(tampil, rekam);
        k.Controls.Add(rekam);
        k.Controls.Add(Keterangan("Klik Rekam, lalu tekan kombinasinya di keyboard (mis. Win + Shift + S). Esc = batal."));
        k.Controls.Add(Tema.Tulisan("Contoh cepat:", Tema.HurufTebal));
        var flow = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(470, 0), Margin = new Padding(0, 4, 0, 0) };
        var contoh = new (string Nama, string Usul, int Vk, int[] Mod)[]
        {
            ("Snip layar (Win+Shift+S)", "Snip layar", 0x53, new[] { Katalog.VK_LWIN, Katalog.VK_LSHIFT }),
            ("Salin (Ctrl+C)", "Salin", 0x43, new[] { Katalog.VK_LCONTROL }),
            ("Tempel (Ctrl+V)", "Tempel", 0x56, new[] { Katalog.VK_LCONTROL }),
            ("Batal (Ctrl+Z)", "Undo", 0x5A, new[] { Katalog.VK_LCONTROL }),
            ("Ganti jendela (Alt+Tab)", "Alt+Tab", 0x09, new[] { Katalog.VK_LMENU }),
            ("Lihat desktop (Win+D)", "Desktop", 0x44, new[] { Katalog.VK_LWIN }),
            ("Tutup jendela (Alt+F4)", "Tutup", 0x73, new[] { Katalog.VK_LMENU }),
        };
        foreach (var c in contoh)
        {
            var b = Tema.TombolBaru(c.Nama);
            b.Margin = new Padding(0, 0, 6, 6);
            b.Click += (_, _) =>
            {
                draf.Vk = c.Vk;
                draf.Pengubah = c.Mod.ToList();
                tampil.Text = Katalog.TeksShortcut(draf.Pengubah, draf.Vk);
                UsulNama(c.Usul, paksa: true);
            };
            flow.Controls.Add(b);
        }
        k.Controls.Add(flow);
        return k;
    }

    private Control DetailMedia()
    {
        var k = Kolom();
        k.Controls.Add(Keterangan("Mengendalikan pemutar musik yang sedang jalan (Ruang Putar, Spotify, YouTube di browser, dll) — sama seperti tombol Fn + media di keyboard, tapi cukup satu tombol."));
        foreach (var m in Katalog.Media)
        {
            var rb = new RadioButton { Text = $"{m.Ikon}  {m.Nama}", AutoSize = true, Font = Tema.Huruf, ForeColor = Tema.Teks, Checked = draf.Vk == m.Vk, Margin = new Padding(0, 2, 0, 2) };
            rb.CheckedChanged += (_, _) =>
            {
                if (!rb.Checked) return;
                draf.Vk = m.Vk;
                UsulNama(m.Pendek);
                PerbaruiIkon();
            };
            k.Controls.Add(rb);
        }
        return k;
    }

    private Control DetailMixer()
    {
        var k = Kolom();
        k.Controls.Add(Keterangan("Atur volume tiap aplikasi (Edge, Steam, game, Ruang Putar, …) seperti Volume mixer Windows. " +
                                  "Tombol \"Ganti aplikasi\" memilih sasarannya: Semua suara → aplikasi 1 → aplikasi 2 → … " +
                                  "Tombol naik / turun / bisu lalu mengubah aplikasi yang terpilih (nama & volumenya muncul di pojok layar). " +
                                  "Kalau tidak disentuh beberapa detik, sasaran kembali ke Semua suara (atur di Pengaturan)."));
        foreach (var m in Mixer.Pilihan)
        {
            var rb = new RadioButton { Text = $"{m.Ikon}  {m.Nama}", AutoSize = true, Font = Tema.Huruf, ForeColor = Tema.Teks, Checked = draf.Nilai == m.Nilai, Margin = new Padding(0, 2, 0, 2) };
            rb.CheckedChanged += (_, _) =>
            {
                if (!rb.Checked) return;
                draf.Nilai = m.Nilai;
                UsulNama(m.Pendek);
                PerbaruiIkon();
            };
            k.Controls.Add(rb);
        }
        k.Controls.Add(Keterangan("Saran susunan: satu tombol \"Ganti aplikasi\", lalu Vol +, Vol −, dan Bisu di dekatnya. Vol + / Vol − bisa ditahan."));
        return k;
    }

    private Control DetailTeks()
    {
        var k = Kolom();
        k.Controls.Add(Tema.Tulisan("Teks yang diketik:", Tema.HurufTebal));
        var txt = new TextBox { Multiline = true, Width = 440, Height = 110, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, Margin = new Padding(0, 4, 0, 6) };
        Tema.KotakTeks(txt);
        txt.Text = draf.Nilai;
        txt.TextChanged += (_, _) =>
        {
            draf.Nilai = txt.Text;
            var awal = txt.Text.Split('\n')[0].Trim();
            UsulNama(awal.Length > 12 ? awal[..12] + "…" : awal);
        };
        k.Controls.Add(txt);
        k.Controls.Add(Keterangan("Cocok untuk alamat email, nomor rekening, template chat, dll. Enter di teks ikut diketik sebagai Enter."));
        return k;
    }

    /// <summary>Gambar ulang detail (mis. setelah memilih folder).</summary>
    private void PilihJenisUlang()
    {
        if (pilihan is not { } p) return;
        pilihan = null;
        PilihJenis(p, false);
    }

    // ------------------------------------------------------------------ nama & ikon
    /// <summary>Isi nama otomatis, kecuali pengguna sudah mengetik nama sendiri.</summary>
    private void UsulNama(string usul, bool paksa = false)
    {
        var kini = txtNama.Text.Trim();
        if (paksa || kini.Length == 0 || kini == namaOtomatis)
        {
            if (usul.Length > 24) usul = usul[..24];
            txtNama.Text = usul;
            namaOtomatis = usul;
        }
    }

    private void PerbaruiIkon()
    {
        var ikon = draf.IkonOtomatis();
        var img = GambarIkon.Ambil(ikon);
        var lama = btnIkon.Image;
        if (img != null)
        {
            btnIkon.Image = new Bitmap(img, new Size(22, 22));
            btnIkon.Text = "▾";
            btnIkon.ImageAlign = ContentAlignment.MiddleLeft;
            btnIkon.Font = Tema.Huruf;
        }
        else
        {
            btnIkon.Image = null;
            btnIkon.Text = string.IsNullOrEmpty(ikon) ? "Ikon ▾" : ikon + " ▾";
            btnIkon.Font = string.IsNullOrEmpty(ikon) ? Tema.Huruf : Tema.Emoji(12f);
        }
        if (lama != null && !ReferenceEquals(lama, btnIkon.Image)) lama.Dispose();
    }

    private static readonly string[] PilihanEmoji =
    {
        "📷", "⬇", "📄", "🖥", "🖼", "🎬", "🎵", "📁", "📂", "🌐", "🎮", "💬", "🎙", "🎧", "📞",
        "⏯", "⏭", "⏮", "⏹", "🔊", "🔉", "🔇", "🔒", "✂", "📋", "✏", "🧮", "⚙", "🗑", "💾",
        "⭐", "❤", "🔥", "⚡", "💡", "🕹", "🛒", "📦", "🏠", "💼", "📊", "📅", "⏰", "🔔", "🚀",
    };

    private void PilihIkon()
    {
        using var f = new Form
        {
            Text = "Pilih ikon", FormBorderStyle = FormBorderStyle.FixedToolWindow, StartPosition = FormStartPosition.Manual,
            BackColor = Tema.Panel, ForeColor = Tema.Teks, ClientSize = new Size(420, 300), ShowInTaskbar = false, KeyPreview = true,
        };
        f.Location = btnIkon.PointToScreen(new Point(btnIkon.Width - 420, btnIkon.Height + 4));
        f.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) f.Close(); };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), AutoScroll = true };
        string? hasil = null;
        foreach (var emo in PilihanEmoji)
        {
            var b = Tema.TombolBaru(emo);
            b.AutoSize = false;
            b.Size = new Size(48, 44);
            b.Font = Tema.Emoji(15f);
            b.Margin = new Padding(3);
            b.Click += (_, _) => { hasil = emo; f.Close(); };
            flow.Controls.Add(b);
        }
        var bawah = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(8, 6, 8, 6) };
        var gambar = Tema.TombolBaru("🖼 Gambar / foto sendiri…");
        gambar.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Title = "Pilih gambar untuk ikon", Filter = "Gambar (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico" };
            if (dlg.ShowDialog(f) != DialogResult.OK) return;
            try
            {
                Directory.CreateDirectory(Setelan.FolderIkon);
                var tujuan = Path.Combine(Setelan.FolderIkon, $"{Guid.NewGuid():N}.png");
                using (var asli = Image.FromFile(dlg.FileName))
                using (var kotak = GambarIkon.Kotak(asli, 96))
                    kotak.Save(tujuan, System.Drawing.Imaging.ImageFormat.Png);
                hasil = "file:" + tujuan;
                f.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(f, "Gambar tidak bisa dibuka: " + ex.Message, "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        var otomatis = Tema.TombolBaru("↺ Otomatis");
        otomatis.Click += (_, _) => { hasil = ""; f.Close(); };
        bawah.Controls.Add(gambar);
        bawah.Controls.Add(otomatis);
        f.Controls.Add(flow);
        f.Controls.Add(bawah);
        f.Shown += (_, _) => Tema.JudulGelap(f);
        f.ShowDialog(FindForm());
        if (hasil == null) return;
        draf.Ikon = hasil;
        PerbaruiIkon();
    }

    // ------------------------------------------------------------------ rekam dari keyboard
    private void BerhentiRekam()
    {
        kait.Perekam = null;
    }

    private void MulaiRekamShortcut(Label tampil, Button tombol)
    {
        var tahan = new HashSet<int>();
        tampil.Text = "Tekan kombinasinya… (Esc = batal)";
        tampil.ForeColor = Tema.Kuning;
        tombol.Enabled = false;
        void Selesai(Action ui) => BeginInvoke(() =>
        {
            ui();
            tampil.ForeColor = Tema.Aksen;
            tombol.Enabled = true;
        });
        kait.Perekam = (vk, sc, ext, turun) =>
        {
            if (vk == Win32.VK_NUMLOCK || setelan.CariFisik(sc, ext) != null) return true;  // numpad diabaikan
            if (Katalog.AdalahPengubah(vk))
            {
                var baku = Katalog.PengubahBaku(vk);
                if (turun) tahan.Add(baku); else tahan.Remove(baku);
                var teks = Katalog.TeksShortcut(tahan, 0) + " + …";
                BeginInvoke(() => tampil.Text = teks);
                return true;
            }
            if (!turun) return true;
            kait.Perekam = null;
            if (vk == 0x1B && tahan.Count == 0)
            {
                Selesai(() => tampil.Text = draf.Vk == 0 ? "(belum direkam)" : Katalog.TeksShortcut(draf.Pengubah, draf.Vk));
                return true;
            }
            var mod = tahan.ToList();
            Selesai(() =>
            {
                draf.Vk = vk;
                draf.Ext = ext && Katalog.PerluExt(vk);
                draf.Pengubah = mod;
                tampil.Text = Katalog.TeksShortcut(mod, vk);
                UsulNama(Katalog.TeksShortcut(mod, vk));
            });
            return true;
        };
    }

    /// <summary>"Tiru tombol": tekan tombol apa saja (termasuk Fn + media) — kode yang sampai ke Windows dipakai.</summary>
    private void MulaiTiru(ListView lv)
    {
        Pesan("Tekan tombol yang mau ditiru (mis. Fn + lagu berikutnya)… Esc = batal", Tema.Kuning);
        kait.Perekam = (vk, sc, ext, turun) =>
        {
            if (!turun) return true;
            if (vk == Win32.VK_NUMLOCK || setelan.CariFisik(sc, ext) != null)
            {
                BeginInvoke(() => Pesan("Itu tombol numpad — pilih tombol lain di keyboard.", Tema.Kuning));
                return true;
            }
            kait.Perekam = null;
            BeginInvoke(() =>
            {
                if (vk == 0x1B)
                {
                    Pesan("");
                    return;
                }
                var media = Katalog.Media.FirstOrDefault(m => m.Vk == vk);
                if (media != null)
                {
                    // tombol media: pindah ke jenis Media
                    foreach (RadioButton rb in flowJenis.Controls) rb.Checked = (Pilihan)rb.Tag! == Pilihan.Media;
                    draf.Vk = vk;
                    UsulNama(media.Pendek, paksa: true);
                    PilihJenisUlang();
                    Pesan($"✓ Ditiru: {media.Nama}", Tema.Hijau);
                    return;
                }
                draf.Vk = vk;
                draf.Ext = ext && Katalog.PerluExt(vk);
                foreach (ListViewItem it in lv.Items) it.Selected = it.Tag is Katalog.PilihanTombol r && r.Vk == vk;
                UsulNama(Katalog.NamaVk(vk), paksa: true);
                PerbaruiIkon();
                Pesan($"✓ Ditiru: {Katalog.NamaVk(vk)}", Tema.Hijau);
            });
            return true;
        };
        // kalau dalam 10 detik tidak ada tombol yang sampai: kemungkinan fungsi khusus chip keyboard
        var t = new System.Windows.Forms.Timer { Interval = 10_000 };
        t.Tick += (_, _) =>
        {
            t.Stop();
            t.Dispose();
            if (kait.Perekam == null) return;
            kait.Perekam = null;
            Pesan("Tidak ada tombol yang sampai ke Windows. Fungsi itu hanya bisa dari keyboard sendiri (diolah chip keyboard).", Tema.Kuning);
        };
        t.Start();
    }

    // ------------------------------------------------------------------ simpan / coba / kosongkan
    private void Pesan(string teks, Color? warna = null)
    {
        lblPesan.Text = teks;
        lblPesan.ForeColor = warna ?? Tema.TeksRedup;
    }

    /// <summary>Lengkapi & cek isian. null = siap; selain itu = pesan kesalahan.</summary>
    private string? Periksa()
    {
        draf.Nama = txtNama.Text.Trim();
        switch (draf.Jenis)
        {
            case JenisAksi.Kosong:
                return "Pilih dulu fungsi tombolnya.";
            case JenisAksi.Folder when string.IsNullOrEmpty(draf.Nilai):
                return "Pilih foldernya dulu.";
            case JenisAksi.Buka when string.IsNullOrWhiteSpace(draf.Nilai):
                return pilihan == Pilihan.Website ? "Isi alamat websitenya dulu." : "Pilih aplikasi / file dulu.";
            case JenisAksi.Buka when pilihan == Pilihan.Website && !EsWeb(draf.Nilai):
                draf.Nilai = "https://" + draf.Nilai.Trim();
                return null;
            case JenisAksi.Tombol when draf.Vk == 0:
                return "Pilih tombolnya dulu dari daftar.";
            case JenisAksi.Shortcut when draf.Vk == 0:
                return "Rekam kombinasinya dulu.";
            case JenisAksi.Media when draf.Vk == 0:
                return "Pilih fungsi medianya dulu.";
            case JenisAksi.Mixer when string.IsNullOrEmpty(draf.Nilai):
                return "Pilih fungsi mixernya dulu.";
            case JenisAksi.Teks when string.IsNullOrEmpty(draf.Nilai):
                return "Isi teksnya dulu.";
        }
        return null;
    }

    private void Simpan()
    {
        if (id == null) return;
        var salah = Periksa();
        if (salah != null)
        {
            Pesan(salah, Tema.Kuning);
            return;
        }
        if (string.IsNullOrWhiteSpace(draf.Nama)) draf.Nama = draf.Keterangan();
        setelan.Atur(lapis, id, draf.Salin());
        btnKosongkan.Enabled = true;
        Pesan("✓ Tersimpan", Tema.Hijau);
        Berubah?.Invoke();
    }

    private void Coba()
    {
        var salah = Periksa();
        if (salah != null)
        {
            Pesan(salah, Tema.Kuning);
            return;
        }
        if (draf.Jenis is JenisAksi.Tombol or JenisAksi.Shortcut or JenisAksi.Teks)
        {
            Pesan("Mencoba dalam 2 detik — klik ke tempat yang mau dicoba (mis. Notepad)…", Tema.Kuning);
            var salinan = draf.Salin();
            var t = new System.Windows.Forms.Timer { Interval = 2000 };
            t.Tick += (_, _) =>
            {
                t.Stop();
                t.Dispose();
                pelaksana.Coba(salinan);
                Pesan("▶ Sudah dicoba", Tema.TeksRedup);
            };
            t.Start();
            return;
        }
        pelaksana.Coba(draf.Salin());
        Pesan("▶ Dicoba", Tema.TeksRedup);
    }

    private void Kosongkan()
    {
        if (id == null) return;
        setelan.Atur(lapis, id, null);
        Berubah?.Invoke();
        Muat(lapis, id);
        Pesan("Tombol dikosongkan.", Tema.TeksRedup);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) BerhentiRekam();
        base.Dispose(disposing);
    }
}
