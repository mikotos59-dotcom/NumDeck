using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using NumDeck.Inti;
using NumDeck.Tampilan;

namespace NumDeck;

internal static class Program
{
    private const string NamaMutex = "NumDeck-SuS-satu-jendela";
    private const string NamaSinyal = "NumDeck-SuS-tampilkan";

    [STAThread]
    private static void Main(string[] args)
    {
        // hanya satu NumDeck: yang kedua cukup memunculkan jendela yang pertama
        using var mutex = new Mutex(true, NamaMutex, out bool pertama);
        if (!pertama && args.Contains("--admin"))
        {
            // dijalankan ulang sebagai administrator: tunggu NumDeck lama selesai menutup
            try { pertama = mutex.WaitOne(15000); }
            catch (AbandonedMutexException) { pertama = true; }
        }
        if (!pertama)
        {
            try
            {
                using var sinyal = EventWaitHandle.OpenExisting(NamaSinyal);
                sinyal.Set();
            }
            catch { }
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Catat(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Catat(e.ExceptionObject as Exception);

        using var sinyalTampil = new EventWaitHandle(false, EventResetMode.AutoReset, NamaSinyal);
        using var app = new AplikasiNumDeck(latar: args.Contains("--latar"), sinyalTampil);
        Application.Run(app);
    }

    private static void Catat(Exception? e)
    {
        if (e == null) return;
        try
        {
            Directory.CreateDirectory(Setelan.FolderData);
            File.AppendAllText(Path.Combine(Setelan.FolderData, "galat.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e}\n\n");
        }
        catch { }
    }
}

/// <summary>Aplikasi di tray: memegang penangkap tombol, ikon tray, jendela-jendela, dan pengecek pembaruan.</summary>
internal sealed class AplikasiNumDeck : ApplicationContext
{
    private readonly Setelan setelan;
    private readonly Pelaksana pelaksana;
    private readonly Kait kait;
    private readonly NotifyIcon baki;
    private readonly Osd osd = new();
    private readonly Penanda penanda = new();
    private readonly System.Windows.Forms.Timer jamMenu = new() { Interval = 250 };
    private readonly Control penyambung = new();     // untuk memindahkan kejadian ke thread tampilan
    private readonly System.Windows.Forms.Timer jamPembaruan = new() { Interval = 12 * 60 * 60 * 1000 };
    private readonly Dictionary<string, Icon> ikonBaki = new();
    private JendelaUtama? utama;
    private JendelaPengaturan? pengaturan;
    private JendelaKenali? kenali;
    private DialogPembaruan? dialogPembaruan;
    private bool keluar;

    public AplikasiNumDeck(bool latar, EventWaitHandle sinyalTampil)
    {
        penyambung.CreateControl();
        _ = penyambung.Handle;

        setelan = Setelan.Muat();
        if (setelan.Baru) setelan.Simpan();
        if (setelan.MulaiBersamaWindows) Sistem.AturMulaiBersamaWindows(true);

        pelaksana = new Pelaksana();
        pelaksana.Galat += pesan => Jalankan(() => Balon("Tidak bisa menjalankan fungsi tombol", pesan, ToolTipIcon.Warning));
        kait = new Kait(setelan, pelaksana);

        baki = new NotifyIcon { Visible = true, Text = "NumDeck" };
        baki.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) TampilkanUtama();
        };
        baki.ContextMenuStrip = BuatMenu();

        try
        {
            kait.Mulai();
        }
        catch (Exception e)
        {
            MessageBox.Show("NumDeck tidak bisa membaca keyboard:\n" + e.Message, "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        kait.KeadaanBerubah += () => Jalankan(KeadaanBerubah);
        kait.AksiDijalankan += (lapis, id, aksi) =>
        {
            // mixer punya tulisannya sendiri; tombol "tanpa notif" diam
            if (!setelan.OsdAksi || aksi.Jenis == JenisAksi.Mixer || aksi.TanpaNotif) return;
            var ikon = aksi.IkonOtomatis();          // "app:..." = ikon asli aplikasinya
            if (ikon.Length == 0) ikon = "▶";
            var nama = string.IsNullOrWhiteSpace(aksi.Nama) ? aksi.Keterangan() : aksi.Nama;
            var teks = setelan.GayaOsd == "ikon" ? "" : nama;
            Jalankan(() =>
            {
                Osd.Ukuran = setelan.UkuranOsd;
                osd.Tampil(ikon, teks, lapis == Lapis.Tahan ? Tema.Kuning : lapis == Lapis.Mode2 ? Tema.Hijau : Tema.Aksen, 900);
            });
        };
        Mixer.BatasDetik = setelan.BatasWaktuMixer;
        Mixer.Langkah = setelan.LangkahMixer;
        Osd.Ukuran = setelan.UkuranOsd;
        Mixer.Kabar += (ikon, teks, pendek) => Jalankan(() =>
        {
            Osd.Ukuran = setelan.UkuranOsd;
            osd.Tampil(ikon, setelan.GayaOsd == "ikon" ? pendek : teks, Tema.Ungu, 2200);
        });
        PerbaruiBaki();
        _ = Sistem.DaftarAplikasi();   // siapkan daftar aplikasi di latar belakang

        // jendela lain minta NumDeck ditampilkan (aplikasi dibuka dua kali)
        var tunggu = new Thread(() =>
        {
            while (!keluar)
            {
                try
                {
                    if (sinyalTampil.WaitOne(1000)) Jalankan(TampilkanUtama);
                }
                catch
                {
                    break;
                }
            }
        }) { IsBackground = true, Name = "NumDeck-sinyal" };
        tunggu.Start();

        if (!setelan.SudahKenali)
        {
            // pertama kali: kenali keyboard dulu
            Jalankan(() =>
            {
                TampilkanUtama();
                MessageBox.Show(utama,
                    "Selamat datang di NumDeck! 👋\n\nSebelum mulai, NumDeck perlu mengenali tombol numpad keyboard Anda " +
                    "sekaligus mengecek apakah ada tombol yang rusak.\n\nTekan tombol yang diminta satu per satu.",
                    "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Information);
                BukaKenali(true);
            });
        }
        else if (!latar)
        {
            Jalankan(TampilkanUtama);
        }
        else
        {
            Balon("NumDeck aktif", $"{setelan.NamaLapis(kait.ModeKini)} · ketuk NumLock untuk ganti mode", ToolTipIcon.None);
        }

        // menu tambahan: batas waktu kembali ke Mode 2 + penanda di pojok layar
        jamMenu.Tick += (_, _) =>
        {
            kait.CekMenu();
            Osd.Ukuran = setelan.UkuranOsd;
            Mixer.BatasDetik = setelan.BatasWaktuMixer;
            Mixer.Langkah = setelan.LangkahMixer;
            if (Mixer.CekWaktu()) osd.Tampil("🔈", setelan.GayaOsd == "ikon" ? "Semua" : "Kembali ke Semua suara", Tema.Ungu, 1500);
            var m = kait.MenuAktif;
            if (m != null && setelan.PenandaMenu && !kait.Tidur)
                penanda.Atur($"📂 {setelan.NamaLapis(m.Value)}", kait.SisaDetikMenu);
            else if (Mixer.SedangPilihAplikasi && !kait.Tidur)
                penanda.Atur($"🎚 {Mixer.NamaSasaran}", Mixer.SisaDetik);
            else if (penanda.Visible)
                penanda.Hide();
        };
        jamMenu.Start();

        // cek pembaruan: ± 4 detik setelah dibuka, lalu tiap 12 jam
        var awal = new System.Windows.Forms.Timer { Interval = 4000 };
        awal.Tick += (_, _) =>
        {
            awal.Stop();
            awal.Dispose();
            _ = CekPembaruan(manual: false);
        };
        awal.Start();
        jamPembaruan.Tick += (_, _) => _ = CekPembaruan(manual: false);
        jamPembaruan.Start();
    }

    private void Jalankan(Action a)
    {
        if (penyambung.IsDisposed) return;
        try { penyambung.BeginInvoke(a); } catch { }
    }

    // ------------------------------------------------------------------ tray
    private ToolStripMenuItem? menuMode, menuTidur;

    private ContextMenuStrip BuatMenu()
    {
        var m = new ContextMenuStrip { ShowImageMargin = false, Font = Tema.Huruf };
        m.Items.Add("Buka NumDeck", null, (_, _) => TampilkanUtama());
        m.Items.Add(new ToolStripSeparator());
        menuMode = new ToolStripMenuItem("Ganti mode", null, (_, _) => kait.GantiMode());
        menuTidur = new ToolStripMenuItem("Tidurkan NumDeck", null, (_, _) => kait.AturTidur(!kait.Tidur));
        m.Items.Add(menuMode);
        m.Items.Add(menuTidur);
        var menuProfil = new ToolStripMenuItem("Profil");
        menuProfil.DropDownItems.Add("(memuat)");
        menuProfil.DropDownOpening += (_, _) =>
        {
            menuProfil.DropDownItems.Clear();
            foreach (var nama in setelan.DaftarProfil())
            {
                var item = new ToolStripMenuItem(nama) { Checked = nama == setelan.ProfilAktif };
                item.Click += (_, _) =>
                {
                    if (nama == setelan.ProfilAktif) return;
                    setelan.GantiProfil(nama);
                    utama?.Segarkan();
                    ProfilBerganti();
                };
                menuProfil.DropDownItems.Add(item);
            }
        };
        m.Items.Add(menuProfil);
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Cek tombol", null, (_, _) => BukaKenali(false));
        m.Items.Add("Pengaturan", null, (_, _) => BukaPengaturan());
        m.Items.Add("Cek pembaruan", null, (_, _) => _ = CekPembaruan(manual: true));
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Keluar", null, (_, _) => Keluar());
        m.Opening += (_, _) =>
        {
            menuMode!.Text = $"Mode sekarang: {setelan.NamaLapis(kait.ModeKini)} (klik untuk ganti)";
            menuProfil.Text = $"Profil: {setelan.ProfilAktif}";
            menuMode.Enabled = !kait.Tidur;
            menuTidur!.Text = kait.Tidur ? "Bangunkan NumDeck" : "Tidurkan NumDeck (numpad normal)";
        };
        return m;
    }

    private void ProfilBerganti()
    {
        PerbaruiBaki();
        if (setelan.Osd) osd.Tampil("📁 " + setelan.ProfilAktif, Tema.Kuning);
    }

    private void KeadaanBerubah()
    {
        PerbaruiBaki();
        if (!setelan.Osd) return;
        if (kait.Tidur) osd.Tampil("😴 NumDeck tidur", Tema.TeksRedup);
        else osd.Tampil(setelan.NamaLapis(kait.ModeKini),
            Tombol.AdalahMenuTambahan(kait.ModeKini) ? Tema.Ungu : kait.ModeKini == Lapis.Mode2 ? Tema.Hijau : Tema.Aksen);
    }

    private void PerbaruiBaki()
    {
        string kunci = kait.Tidur ? "z" : kait.ModeKini switch
        {
            Lapis.Mode2 => "2",
            Lapis.Menu3 => "3",
            Lapis.Menu4 => "4",
            Lapis.Menu5 => "5",
            _ => "1",
        };
        if (!ikonBaki.TryGetValue(kunci, out var ikon))
        {
            var warna = kunci switch
            {
                "z" => Color.FromArgb(110, 116, 130),
                "2" => Tema.Hijau,
                "1" => Tema.Aksen,
                _ => Tema.Ungu,
            };
            ikon = BuatIkonBaki(kunci, warna);
            ikonBaki[kunci] = ikon;
        }
        baki.Icon = ikon;
        var teks = kait.Tidur ? "NumDeck — tidur (numpad normal)" : $"NumDeck — {setelan.ProfilAktif} · {setelan.NamaLapis(kait.ModeKini)}";
        baki.Text = teks.Length > 63 ? teks[..63] : teks;
    }

    private static Icon BuatIkonBaki(string huruf, Color warna)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var jalur = Tema.Bulat(new RectangleF(1, 1, 30, 30), 7);
            using var b = new SolidBrush(warna);
            g.FillPath(b, jalur);
            using var f = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(huruf, f, Brushes.White, new RectangleF(0, 1, 32, 32), fmt);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    private void Balon(string judul, string isi, ToolTipIcon ikon)
    {
        try { baki.ShowBalloonTip(3000, judul, isi, ikon); } catch { }
    }

    // ------------------------------------------------------------------ jendela
    private void TampilkanUtama()
    {
        if (utama == null || utama.IsDisposed)
        {
            utama = new JendelaUtama(setelan, pelaksana, kait);
            utama.MintaPengaturan += BukaPengaturan;
            utama.MintaCekTombol += () => BukaKenali(false);
            utama.ProfilBerganti += ProfilBerganti;
        }
        if (!utama.Visible) utama.Show();
        if (utama.WindowState == FormWindowState.Minimized) utama.WindowState = FormWindowState.Normal;
        utama.Activate();
        utama.BringToFront();
    }

    private void BukaPengaturan()
    {
        if (pengaturan != null && !pengaturan.IsDisposed)
        {
            pengaturan.Activate();
            return;
        }
        pengaturan = new JendelaPengaturan(setelan);
        pengaturan.MintaKenaliUlang += () => BukaKenali(true);
        pengaturan.MintaCekPembaruan += () => _ = CekPembaruan(manual: true);
        pengaturan.SetelanBerubah += () => utama?.Segarkan();
        pengaturan.FormClosed += (_, _) => pengaturan = null;
        if (utama is { Visible: true }) pengaturan.Show(utama);
        else pengaturan.Show();
    }

    private void BukaKenali(bool kenaliUlang)
    {
        if (kenali != null && !kenali.IsDisposed)
        {
            kenali.Activate();
            return;
        }
        kenali = new JendelaKenali(setelan, kait, kenaliUlang);
        kenali.FormClosed += (_, _) =>
        {
            kenali = null;
            utama?.Segarkan();
        };
        kenali.Show();
        kenali.Activate();
    }

    // ------------------------------------------------------------------ pembaruan
    private bool sedangCek;

    private async Task CekPembaruan(bool manual)
    {
        if (sedangCek) return;
        sedangCek = true;
        try
        {
            var info = await Pembaruan.Cek();
            if (info == null)
            {
                if (manual) MessageBox.Show($"NumDeck sudah versi terbaru (v{Versi.Nama}).", "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!manual && info.Kode == setelan.PembaruanDilewati) return;
            if (dialogPembaruan != null && !dialogPembaruan.IsDisposed) return;
            dialogPembaruan = new DialogPembaruan(info, setelan, Keluar);
            dialogPembaruan.FormClosed += (_, _) => dialogPembaruan = null;
            dialogPembaruan.Show();
            dialogPembaruan.Activate();
        }
        catch (Exception e)
        {
            if (manual) MessageBox.Show("Gagal cek pembaruan: " + e.Message, "NumDeck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            sedangCek = false;
        }
    }

    // ------------------------------------------------------------------ keluar
    private void Keluar()
    {
        keluar = true;
        kait.Dispose();
        pelaksana.Dispose();
        baki.Visible = false;
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            keluar = true;
            jamPembaruan.Dispose();
            jamMenu.Dispose();
            penanda.Dispose();
            baki.Dispose();
            osd.Dispose();
            penyambung.Dispose();
            foreach (var i in ikonBaki.Values) i.Dispose();
        }
        base.Dispose(disposing);
    }
}
