using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using NumDeck.Inti;

namespace NumDeck.Tampilan;

/// <summary>Pengaturan umum: mulai bersama Windows, tombol kosong, program "jangan disentuh", cadangan, pembaruan, tentang.</summary>
internal sealed class JendelaPengaturan : Form
{
    private readonly Setelan setelan;
    private readonly ListBox lstKecuali;

    public event Action? MintaKenaliUlang;
    public event Action? MintaCekPembaruan;
    public event Action? SetelanBerubah;

    public JendelaPengaturan(Setelan setelan)
    {
        this.setelan = setelan;
        Text = "NumDeck — Pengaturan";
        Icon = Tema.IkonAplikasi();
        BackColor = Tema.Latar;
        ForeColor = Tema.Teks;
        Font = Tema.Huruf;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(620, 680);
        MinimumSize = new Size(560, 520);
        ShowInTaskbar = false;

        var k = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(20, 14, 20, 20) };

        // ---------------- umum
        k.Controls.Add(Judul("Umum"));
        var mulai = Centang("Jalankan NumDeck saat Windows menyala (di tray, tanpa jendela)", setelan.MulaiBersamaWindows);
        mulai.CheckedChanged += (_, _) =>
        {
            setelan.Ubah(s => s.MulaiBersamaWindows = mulai.Checked);
            Sistem.AturAutoStart(mulai.Checked, setelan.SelaluAdmin);
        };
        k.Controls.Add(mulai);
        var osd = Centang("Tampilkan tulisan kecil di pojok layar saat mode berganti", setelan.Osd);
        osd.CheckedChanged += (_, _) => setelan.Ubah(s => s.Osd = osd.Checked);
        k.Controls.Add(osd);
        var osdAksi = Centang("Tampilkan nama fungsi di pojok layar saat tombol ditekan", setelan.OsdAksi);
        osdAksi.CheckedChanged += (_, _) => setelan.Ubah(s => s.OsdAksi = osdAksi.Checked);
        k.Controls.Add(osdAksi);
        k.Controls.Add(Ket("Isi tulisan saat tombol ditekan:"));
        var flowGaya = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
        foreach (var (nilai, teks) in new[] { ("lengkap", "Ikon + nama"), ("ikon", "Ikon saja (lebih ringkas)") })
        {
            var rb = Pilih(teks, setelan.GayaOsd == nilai);
            rb.Margin = new Padding(0, 0, 14, 0);
            rb.CheckedChanged += (_, _) =>
            {
                if (rb.Checked) setelan.Ubah(s => s.GayaOsd = nilai);
            };
            flowGaya.Controls.Add(rb);
        }
        k.Controls.Add(flowGaya);
        k.Controls.Add(Ket("Besar tulisan di pojok layar:"));
        var flowUkuran = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
        foreach (var (nilai, teks) in new[] { ("kecil", "Kecil"), ("sedang", "Sedang"), ("besar", "Besar") })
        {
            var rb = Pilih(teks, setelan.UkuranOsd == nilai);
            rb.Margin = new Padding(0, 0, 14, 0);
            rb.CheckedChanged += (_, _) =>
            {
                if (rb.Checked) setelan.Ubah(s => s.UkuranOsd = nilai);
            };
            flowUkuran.Controls.Add(rb);
        }
        k.Controls.Add(flowUkuran);
        k.Controls.Add(Ket("Tombol tertentu bisa dibuat diam: centang \"🔕 Tanpa notif\" di bawah pengaturan tombolnya (cocok untuk tombol volume)."));

        k.Controls.Add(Ket("Tombol numpad yang belum diatur:"));
        var angka = Pilih("Tetap jadi angka biasa (walau lampu NumLock mati)", setelan.TombolKosong != "mati");
        var mati = Pilih("Tidak melakukan apa-apa", setelan.TombolKosong == "mati");
        angka.CheckedChanged += (_, _) => { if (angka.Checked) setelan.Ubah(s => s.TombolKosong = "angka"); };
        mati.CheckedChanged += (_, _) => { if (mati.Checked) setelan.Ubah(s => s.TombolKosong = "mati"); };
        var grupKosong = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = new Padding(16, 0, 0, 6) };
        grupKosong.Controls.Add(angka);
        grupKosong.Controls.Add(mati);
        k.Controls.Add(grupKosong);

        // ---------------- menu tambahan
        k.Controls.Add(Judul("Menu tambahan (di Mode 2)"));
        k.Controls.Add(Ket("Saat lampu NumLock nyala (Mode 2), tombol / * − bisa dipakai untuk pindah ke Menu 3, 4, 5 — seperti halaman di Stream Deck. " +
                           "Tekan tombol yang sama lagi untuk kembali ke Mode 2. Kalau terlalu banyak, kurangi jumlahnya: tombol yang tidak dipakai untuk menu kembali jadi tombol biasa."));
        var flowJumlah = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
        foreach (var (n, teks) in new[] { (0, "Mati (2 menu saja)"), (1, "1 menu ( / )"), (2, "2 menu ( / * )"), (3, "3 menu ( / * − )") })
        {
            var rb = Pilih(teks, setelan.JumlahMenu == n);
            rb.Margin = new Padding(0, 0, 14, 0);
            rb.CheckedChanged += (_, _) =>
            {
                if (!rb.Checked) return;
                setelan.Ubah(s => s.JumlahMenu = n);
                SetelanBerubah?.Invoke();
            };
            flowJumlah.Controls.Add(rb);
        }
        k.Controls.Add(flowJumlah);
        k.Controls.Add(Ket("Kembali otomatis ke Mode 2 kalau tidak ada tombol ditekan selama:"));
        var flowWaktu = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
        foreach (var (d, teks) in new[] { (0, "Tidak"), (5, "5 detik"), (10, "10 detik"), (20, "20 detik"), (30, "30 detik"), (60, "1 menit") })
        {
            var rb = Pilih(teks, setelan.BatasWaktuMenu == d);
            rb.Margin = new Padding(0, 0, 14, 0);
            rb.CheckedChanged += (_, _) =>
            {
                if (rb.Checked) setelan.Ubah(s => s.BatasWaktuMenu = d);
            };
            flowWaktu.Controls.Add(rb);
        }
        k.Controls.Add(flowWaktu);
        var penanda = Centang("Tampilkan penanda menu di pojok layar selama berada di Menu 3–5", setelan.PenandaMenu);
        penanda.CheckedChanged += (_, _) => setelan.Ubah(s => s.PenandaMenu = penanda.Checked);
        k.Controls.Add(penanda);

        // ---------------- mixer
        k.Controls.Add(Judul("Volume per aplikasi (mixer)"));
        k.Controls.Add(Ket("Untuk tombol berfungsi \"🎚 Volume per aplikasi\". Setelah memilih aplikasi dengan tombol Ganti aplikasi, " +
                           "sasaran kembali ke Semua suara kalau tidak ada tombol mixer ditekan selama:"));
        var flowMixer = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
        foreach (var (d, teks) in new[] { (0, "Tidak"), (5, "5 detik"), (10, "10 detik"), (20, "20 detik"), (30, "30 detik"), (60, "1 menit") })
        {
            var rb = Pilih(teks, setelan.BatasWaktuMixer == d);
            rb.Margin = new Padding(0, 0, 14, 0);
            rb.CheckedChanged += (_, _) =>
            {
                if (rb.Checked) setelan.Ubah(s => s.BatasWaktuMixer = d);
            };
            flowMixer.Controls.Add(rb);
        }
        k.Controls.Add(flowMixer);
        k.Controls.Add(Ket("Besar langkah tiap tekan Vol + / Vol −:"));
        var flowLangkah = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
        foreach (var n in new[] { 2, 5, 10 })
        {
            var rb = Pilih(n + "%", setelan.LangkahMixer == n);
            rb.Margin = new Padding(0, 0, 14, 0);
            rb.CheckedChanged += (_, _) =>
            {
                if (rb.Checked) setelan.Ubah(s => s.LangkahMixer = n);
            };
            flowLangkah.Controls.Add(rb);
        }
        k.Controls.Add(flowLangkah);

        // ---------------- jangan disentuh
        k.Controls.Add(Judul("Program \"jangan disentuh\""));
        k.Controls.Add(Ket("Saat program di daftar ini sedang aktif (mis. game online dengan anti-cheat ketat), NumDeck diam dan numpad kembali normal. Begitu pindah ke program lain, NumDeck aktif lagi."));
        lstKecuali = new ListBox { Width = 540, Height = 110, BackColor = Tema.Kartu, ForeColor = Tema.Teks, BorderStyle = BorderStyle.FixedSingle };
        foreach (var x in setelan.Kecualikan) lstKecuali.Items.Add(x);
        k.Controls.Add(lstKecuali);
        var barisKecuali = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 6, 0, 6) };
        var cmb = new ComboBox { Width = 250, DropDownStyle = ComboBoxStyle.DropDown, BackColor = Tema.Kartu, ForeColor = Tema.Teks, FlatStyle = FlatStyle.Flat };
        cmb.DropDown += (_, _) =>
        {
            cmb.Items.Clear();
            foreach (var p in Sistem.ProgramBerjalan()) cmb.Items.Add(p);
        };
        var tambah = Tema.TombolBaru("+ Tambah");
        tambah.Click += (_, _) =>
        {
            var nama = cmb.Text.Trim();
            if (nama.Length == 0) return;
            if (!nama.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) nama += ".exe";
            if (setelan.Kecualikan.Contains(nama, StringComparer.OrdinalIgnoreCase)) return;
            setelan.Ubah(s => s.Kecualikan.Add(nama));
            lstKecuali.Items.Add(nama);
            cmb.Text = "";
        };
        var hapus = Tema.TombolBaru("Hapus");
        hapus.Click += (_, _) =>
        {
            if (lstKecuali.SelectedItem is not string nama) return;
            setelan.Ubah(s => s.Kecualikan.RemoveAll(x => string.Equals(x, nama, StringComparison.OrdinalIgnoreCase)));
            lstKecuali.Items.Remove(nama);
        };
        barisKecuali.Controls.AddRange(new Control[] { cmb, tambah, hapus });
        k.Controls.Add(barisKecuali);
        k.Controls.Add(Ket("Pilih dari program yang sedang berjalan (buka dulu gamenya), atau ketik namanya, mis. valorant.exe."));

        // ---------------- keyboard
        k.Controls.Add(Judul("Keyboard"));
        var kenali = Tema.TombolBaru("⌨ Kenali ulang keyboard / cek tombol rusak");
        kenali.Click += (_, _) => MintaKenaliUlang?.Invoke();
        k.Controls.Add(kenali);
        if (setelan.Rusak.Count > 0)
            k.Controls.Add(Ket("Tidak terdeteksi saat terakhir dicek: " + string.Join(", ", setelan.Rusak.Select(id => Tombol.Info(id)?.Label.Replace("\n", " ") ?? id))));
        // ---------------- administrator
        k.Controls.Add(Judul("🛡 Hak administrator"));
        k.Controls.Add(Ket("Program yang berjalan sebagai administrator — Task Manager, Registry Editor, sebagian game & launcher — " +
                           "dilindungi Windows: selama jendelanya di depan, numpad tidak terbaca NumDeck biasa, dan tombol " +
                           "tidak bisa menciutkan / menutupnya."));
        var admin = Centang("Selalu jalankan NumDeck sebagai administrator", setelan.SelaluAdmin);
        k.Controls.Add(admin);
        k.Controls.Add(Ket("NYALA: numpad tetap jalan di atas program admin, dan tombol Task Manager bisa muncul / ciut / tutup. " +
                           "Izin Windows (Yes/No) hanya diminta SEKALI saat menyalakan; setelah itu NumDeck menyala bersama Windows " +
                           "sudah sebagai admin tanpa pertanyaan. Aplikasi yang dibuka tombol tetap berjalan sebagai pengguna biasa.\n" +
                           "MATI (bawaan): NumDeck berjalan biasa. Cukup untuk hampir semua kebutuhan."));
        var statusAdmin = Ket(Sistem.SayaAdmin ? "Status: NumDeck sekarang berjalan sebagai administrator ✔" : "Status: NumDeck sekarang berjalan sebagai pengguna biasa");
        k.Controls.Add(statusAdmin);
        bool gantiAdmin = false;
        admin.CheckedChanged += (_, _) =>
        {
            if (gantiAdmin) return;
            bool berhasil = admin.Checked ? ModeAdmin.Nyalakan(setelan, this) : ModeAdmin.Matikan(setelan, this);
            if (!berhasil)
            {
                gantiAdmin = true;
                admin.Checked = !admin.Checked;                 // dibatalkan / ditolak
                gantiAdmin = false;
            }
        };

        // ---------------- cadangan
        k.Controls.Add(Judul("Cadangan semua profil"));
        k.Controls.Add(Ket("Semua profil & pengaturan dalam satu file. Untuk menyimpan / memuat satu profil saja, pakai tombol 📁 Profil di jendela utama."));
        var barisCadangan = new FlowLayoutPanel { AutoSize = true };
        var ekspor = Tema.TombolBaru("⬆ Simpan cadangan…");
        ekspor.Click += (_, _) =>
        {
            using var dlg = new SaveFileDialog { Filter = "Pengaturan NumDeck (*.numdeck.json)|*.numdeck.json", FileName = "NumDeck.numdeck.json" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                setelan.Ekspor(dlg.FileName);
                MessageBox.Show(this, "Pengaturan tersimpan.", "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Gagal menyimpan: " + ex.Message, "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        var impor = Tema.TombolBaru("⬇ Muat cadangan…");
        impor.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Pengaturan NumDeck (*.numdeck.json;*.json)|*.numdeck.json;*.json" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                setelan.Impor(dlg.FileName);
                SetelanBerubah?.Invoke();
                MessageBox.Show(this, "Pengaturan dimuat.", "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "File tidak bisa dibaca: " + ex.Message, "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        var reset = Tema.TombolBaru("⟲ Reset semua");
        reset.Click += (_, _) =>
        {
            if (MessageBox.Show(this, "Kembalikan SEMUA mode & pengaturan seperti baru dipasang?\n(Hasil kenali keyboard tetap disimpan.)",
                    "Reset semua", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            setelan.ResetSemua();
            SetelanBerubah?.Invoke();
        };
        barisCadangan.Controls.AddRange(new Control[] { ekspor, impor, reset });
        foreach (Control c in barisCadangan.Controls) c.Margin = new Padding(0, 0, 6, 0);
        k.Controls.Add(barisCadangan);

        // ---------------- pembaruan & tentang
        k.Controls.Add(Judul("Pembaruan"));
        k.Controls.Add(Ket($"Versi terpasang: v{Versi.Nama}" + (Versi.Kode > 0 ? $" (build {Versi.Kode})" : " (build lokal)")));
        var cek = Tema.TombolBaru("🔄 Cek pembaruan sekarang");
        cek.Click += (_, _) => MintaCekPembaruan?.Invoke();
        k.Controls.Add(cek);

        k.Controls.Add(Judul("Tentang"));
        k.Controls.Add(Ket($"NumDeck — numpad jadi tombol pintasan.\nDibuat oleh {Versi.Pencipta} · Bengkel SuS"));
        var barisTentang = new FlowLayoutPanel { AutoSize = true };
        var discord = Tema.TombolBaru("💬 Gabung Discord");
        discord.Click += (_, _) => Buka(Versi.Discord);
        var github = Tema.TombolBaru("🐙 Halaman GitHub");
        github.Click += (_, _) => Buka(Versi.HalamanGithub);
        var folder = Tema.TombolBaru("📂 Folder data");
        folder.Click += (_, _) => Buka(Setelan.FolderData);
        barisTentang.Controls.AddRange(new Control[] { discord, github, folder });
        foreach (Control c in barisTentang.Controls) c.Margin = new Padding(0, 0, 6, 0);
        k.Controls.Add(barisTentang);

        Controls.Add(k);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.JudulGelap(this);
    }

    private static Label Judul(string teks)
    {
        var l = Tema.Tulisan(teks, Tema.HurufJudul, Tema.Teks);
        l.Margin = new Padding(0, 14, 0, 6);
        return l;
    }

    private static Label Ket(string teks)
    {
        var l = Tema.Tulisan(teks, Tema.HurufKecil, Tema.TeksRedup, false);
        l.MaximumSize = new Size(550, 0);
        l.AutoSize = true;
        l.Margin = new Padding(0, 2, 0, 6);
        return l;
    }

    private static CheckBox Centang(string teks, bool nilai) => new()
    {
        Text = teks, Checked = nilai, AutoSize = true, ForeColor = Tema.Teks, Font = Tema.Huruf, Margin = new Padding(0, 2, 0, 4),
    };

    private static RadioButton Pilih(string teks, bool nilai) => new()
    {
        Text = teks, Checked = nilai, AutoSize = true, ForeColor = Tema.Teks, Font = Tema.Huruf,
    };

    private static void Buka(string alamat)
    {
        try { Process.Start(new ProcessStartInfo(alamat) { UseShellExecute = true }); }
        catch { }
    }
}

/// <summary>Menyalakan / mematikan "Selalu jalankan sebagai administrator".</summary>
internal static class ModeAdmin
{
    /// <summary>true = berhasil (atau sedang dijalankan ulang sebagai admin).</summary>
    public static bool Nyalakan(Setelan setelan, IWin32Window? induk)
    {
        if (Sistem.SayaAdmin)
        {
            if (!Sistem.PasangTugasAdmin(setelan.MulaiBersamaWindows))
            {
                MessageBox.Show(induk, "Gagal mendaftarkan NumDeck di Task Scheduler Windows.", "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            setelan.Ubah(s => s.SelaluAdmin = true);
            Sistem.AturAutoStart(setelan.MulaiBersamaWindows, true);
            MessageBox.Show(induk, "Selesai! NumDeck sekarang selalu berjalan sebagai administrator.\n\n" +
                                   "Mulai sekarang Windows tidak akan bertanya Yes/No lagi.", "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }
        var jawab = MessageBox.Show(induk,
            "NumDeck akan dijalankan ulang sebagai administrator.\n\nWindows akan bertanya \"Izinkan aplikasi ini membuat perubahan?\" — " +
            "pilih Yes. Ini hanya SEKALI; setelah itu NumDeck menyala sebagai admin tanpa pertanyaan.\n\nLanjutkan?",
            "NumDeck", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
        if (jawab != DialogResult.OK) return false;
        setelan.Ubah(s => s.SelaluAdmin = true);       // NumDeck admin yang baru akan mendaftarkan tugasnya
        try
        {
            var exe = Environment.ProcessPath;
            if (exe == null) throw new InvalidOperationException();
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas", Arguments = "--admin" });
        }
        catch
        {
            setelan.Ubah(s => s.SelaluAdmin = false);  // pertanyaan Windows ditolak
            MessageBox.Show(induk, "Dibatalkan: izin administrator tidak diberikan.", "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        Application.Exit();
        return true;
    }

    public static bool Matikan(Setelan setelan, IWin32Window? induk)
    {
        // menghapus tugas admin butuh izin admin (NumDeck biasa: Windows bertanya Yes/No)
        if (Sistem.HapusTugasAdmin(!Sistem.SayaAdmin) == -1)
        {
            MessageBox.Show(induk, "Tidak bisa mematikan: izin administrator tidak diberikan.", "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        setelan.Ubah(s => s.SelaluAdmin = false);
        Sistem.AturAutoStart(setelan.MulaiBersamaWindows, false);
        if (Sistem.SayaAdmin)
            MessageBox.Show(induk, "Dimatikan. NumDeck yang sekarang masih admin sampai ditutup; mulai berikutnya berjalan biasa.",
                "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return true;
    }

    /// <summary>Tombol ini membuka program admin (Task Manager dll.) padahal NumDeck bukan admin: beri tahu & tawarkan.</summary>
    public static void SarankanUntuk(string target, Setelan setelan, IWin32Window? induk)
    {
        if (!Sistem.PerluAdmin(target) || Sistem.SayaAdmin || setelan.SelaluAdmin) return;
        var nama = Path.GetFileNameWithoutExtension(target.Trim().Trim('"'));
        var jawab = MessageBox.Show(induk,
            $"{nama} selalu berjalan sebagai administrator.\n\n" +
            "Tombol ini tetap bisa MEMBUKA dan memunculkannya, tapi selama jendelanya di depan Windows tidak meneruskan numpad ke NumDeck — " +
            "jadi tombol tidak bisa menciutkan / menutupnya, dan tombol lain tidak berfungsi sampai Anda pindah jendela.\n\n" +
            "Supaya normal, nyalakan \"Selalu jalankan NumDeck sebagai administrator\" (Pengaturan → Hak administrator).\n\n" +
            "Nyalakan sekarang? (Simpan tombol ini dulu kalau belum.)",
            "NumDeck — perlu hak administrator", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (jawab == DialogResult.Yes) Nyalakan(setelan, induk);
    }
}

/// <summary>Jendela "Pembaruan tersedia".</summary>
internal sealed class DialogPembaruan : Form
{
    private readonly ProgressBar kemajuan;
    private readonly Button btnPerbarui, btnNanti, btnLewati;
    private readonly Label lblStatus;

    public DialogPembaruan(Pembaruan.Info info, Setelan setelan, Action tutupAplikasi)
    {
        Text = "NumDeck — Pembaruan tersedia";
        Icon = Tema.IkonAplikasi();
        BackColor = Tema.Panel;
        ForeColor = Tema.Teks;
        Font = Tema.Huruf;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        ClientSize = new Size(480, 250);

        var judul = Tema.Tulisan("🎉 Versi baru tersedia", Tema.HurufJudul);
        judul.Location = new Point(20, 16);
        var isi = Tema.Tulisan($"{info.Nama}\nTerpasang sekarang: v{Versi.Nama} (build {Versi.Kode})\n\n{info.Catatan}", Tema.Huruf, Tema.TeksRedup, false);
        isi.SetBounds(20, 50, 440, 100);
        kemajuan = new ProgressBar { Visible = false };
        kemajuan.SetBounds(20, 156, 440, 14);
        lblStatus = Tema.Tulisan("", Tema.HurufKecil, Tema.TeksRedup, false);
        lblStatus.SetBounds(20, 174, 440, 20);
        btnPerbarui = Tema.TombolBaru("⬇ Perbarui sekarang", true, 170);
        btnPerbarui.Location = new Point(20, 202);
        btnNanti = Tema.TombolBaru("Nanti", false, 100);
        btnNanti.Location = new Point(198, 202);
        btnLewati = Tema.TombolBaru("Lewati versi ini", false, 150);
        btnLewati.Location = new Point(306, 202);
        Controls.AddRange(new Control[] { judul, isi, kemajuan, lblStatus, btnPerbarui, btnNanti, btnLewati });

        btnNanti.Click += (_, _) => Close();
        btnLewati.Click += (_, _) =>
        {
            setelan.Ubah(s => s.PembaruanDilewati = info.Kode);
            Close();
        };
        btnPerbarui.Click += async (_, _) =>
        {
            btnPerbarui.Enabled = btnNanti.Enabled = btnLewati.Enabled = false;
            kemajuan.Visible = true;
            lblStatus.Text = "Mengunduh…";
            try
            {
                var p = new Progress<int>(n =>
                {
                    kemajuan.Value = Math.Clamp(n, 0, 100);
                    lblStatus.Text = $"Mengunduh… {n}%";
                });
                var file = await Pembaruan.Unduh(info, p);
                lblStatus.Text = "Memasang — NumDeck akan tertutup dan terbuka lagi sendiri…";
                await Task.Delay(600);
                Pembaruan.Pasang(file);
                tutupAplikasi();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Gagal: " + ex.Message;
                lblStatus.ForeColor = Tema.Merah;
                btnPerbarui.Enabled = btnNanti.Enabled = btnLewati.Enabled = true;
            }
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.JudulGelap(this);
    }
}
