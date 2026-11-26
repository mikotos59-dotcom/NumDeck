using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NumDeck.Inti;

/// <summary>
/// Volume per aplikasi (seperti "Volume mixer" Windows).
/// Ada satu "sasaran": Semua suara (volume utama Windows) atau satu aplikasi (Edge, Steam, Ruang Putar, …).
/// Tombol "Ganti aplikasi" memutar sasarannya; tombol naik/turun/bisu mengubah sasaran itu.
/// Kalau lama tidak disentuh, sasaran kembali ke Semua suara.
/// </summary>
public static class Mixer
{
    public const string Ganti = "ganti", GantiBalik = "ganti-balik", Naik = "naik", Turun = "turun", Bisu = "bisu", KeSemua = "semua";

    public static readonly (string Nilai, string Nama, string Pendek, string Ikon)[] Pilihan =
    {
        (Ganti, "Ganti aplikasi berikutnya (Semua → Edge → Steam → …)", "Mixer ▶", "🎚"),
        (GantiBalik, "Ganti aplikasi sebelumnya", "Mixer ◀", "🎚"),
        (Naik, "Volume naik (aplikasi terpilih)", "Vol +", "🔊"),
        (Turun, "Volume turun (aplikasi terpilih)", "Vol −", "🔉"),
        (Bisu, "Bisu / bunyikan (aplikasi terpilih)", "Bisu", "🔇"),
        (KeSemua, "Langsung kembali ke Semua suara", "Semua", "🔈"),
    };

    private static readonly object kunci = new();
    private static string sasaran = "";          // "" = semua suara, selain itu = nama proses (huruf kecil)
    private static string namaSasaran = "Semua suara";
    private static long waktuTerakhir;

    /// <summary>Detik tanpa tekanan sebelum kembali ke Semua suara (0 = tidak pernah).</summary>
    public static int BatasDetik { get; set; } = 10;
    /// <summary>Besar langkah naik/turun dalam persen.</summary>
    public static int Langkah { get; set; } = 5;

    /// <summary>Tulisan untuk pojok layar: (ikon, teks lengkap, teks pendek mis. "40%").</summary>
    public static event Action<string, string, string>? Kabar;

    private static bool diam;   // tombol yang menekan diatur "tanpa notif"

    private static void Kirim(string ikon, string teks, string pendek)
    {
        if (!diam) Kabar?.Invoke(ikon, teks, pendek);
    }

    public static string NamaSasaran
    {
        get { lock (kunci) return namaSasaran; }
    }

    public static bool SedangPilihAplikasi
    {
        get { lock (kunci) return sasaran != ""; }
    }

    /// <summary>Dipanggil berkala: kembali ke Semua suara kalau sudah lewat batas waktu. true = baru saja kembali.</summary>
    public static bool CekWaktu()
    {
        lock (kunci)
        {
            if (sasaran == "" || BatasDetik <= 0) return false;
            if (Environment.TickCount64 - waktuTerakhir < BatasDetik * 1000L) return false;
            sasaran = "";
            namaSasaran = "Semua suara";
        }
        return true;
    }

    /// <summary>Sisa detik sebelum kembali ke Semua suara (-1 = tidak berlaku).</summary>
    public static int SisaDetik
    {
        get
        {
            lock (kunci)
            {
                if (sasaran == "" || BatasDetik <= 0) return -1;
                long sisa = BatasDetik * 1000L - (Environment.TickCount64 - waktuTerakhir);
                return (int)Math.Max(0, (sisa + 999) / 1000);
            }
        }
    }

    /// <summary>Jalankan satu perintah mixer (dipanggil dari thread pelaksana).</summary>
    public static void Jalankan(string perintah, bool tanpaNotif = false)
    {
        diam = tanpaNotif;
        CekWaktu();
        lock (kunci) waktuTerakhir = Environment.TickCount64;
        switch (perintah)
        {
            case Ganti: Putar(+1); break;
            case GantiBalik: Putar(-1); break;
            case Naik: Ubah(+Langkah); break;
            case Turun: Ubah(-Langkah); break;
            case Bisu: Bisukan(); break;
            case KeSemua:
                lock (kunci) { sasaran = ""; namaSasaran = "Semua suara"; }
                Lapor("🔈", null);
                break;
        }
    }

    // ------------------------------------------------------------------ perintah

    private static void Putar(int arah)
    {
        var daftar = new List<(string Kunci, string Nama)> { ("", "Semua suara") };
        daftar.AddRange(Aplikasi().Select(g => (g.Key, g.Value.Nama)));
        int i;
        lock (kunci) i = daftar.FindIndex(d => d.Kunci == sasaran);
        if (i < 0) i = 0;
        i = ((i + arah) % daftar.Count + daftar.Count) % daftar.Count;
        lock (kunci)
        {
            sasaran = daftar[i].Kunci;
            namaSasaran = daftar[i].Nama;
        }
        Lapor("🎚", $"{i + 1}/{daftar.Count}");
    }

    private static void Ubah(int persen)
    {
        string s;
        lock (kunci) s = sasaran;
        if (s == "")
        {
            var ep = Utama();
            ep.GetMasterVolumeLevelScalar(out var v);
            var baru = Math.Clamp(v + persen / 100f, 0f, 1f);
            var g = Guid.Empty;
            ep.SetMasterVolumeLevelScalar(baru, ref g);
            if (persen > 0) ep.SetMute(false, ref g);
            Lapor(persen > 0 ? "🔊" : "🔉", null);
            return;
        }
        var app = CariSasaran();
        if (app == null) return;
        app.Value.Vol[0].GetMasterVolume(out var lama);
        var nilai = Math.Clamp(lama + persen / 100f, 0f, 1f);
        var kosong = Guid.Empty;
        foreach (var vol in app.Value.Vol)
        {
            vol.SetMasterVolume(nilai, ref kosong);
            if (persen > 0) vol.SetMute(false, ref kosong);
        }
        Lapor(persen > 0 ? "🔊" : "🔉", null);
    }

    private static void Bisukan()
    {
        string s;
        lock (kunci) s = sasaran;
        var g = Guid.Empty;
        if (s == "")
        {
            var ep = Utama();
            ep.GetMute(out var bisu);
            ep.SetMute(!bisu, ref g);
            Lapor(bisu ? "🔊" : "🔇", null);
            return;
        }
        var app = CariSasaran();
        if (app == null) return;
        app.Value.Vol[0].GetMute(out var sekarang);
        foreach (var vol in app.Value.Vol) vol.SetMute(!sekarang, ref g);
        Lapor(sekarang ? "🔊" : "🔇", null);
    }

    /// <summary>Aplikasi sasaran (null = sudah tidak ada → kembali ke Semua suara).</summary>
    private static (string Nama, List<ISimpleAudioVolume> Vol)? CariSasaran()
    {
        string s;
        lock (kunci) s = sasaran;
        if (Aplikasi().TryGetValue(s, out var app)) return app;
        string nama;
        lock (kunci)
        {
            nama = namaSasaran;
            sasaran = "";
            namaSasaran = "Semua suara";
        }
        Kirim("🔈", $"{nama} sudah tidak bersuara — kembali ke Semua suara", "Semua");
        return null;
    }

    /// <summary>Kirim tulisan "🔊 Edge · ▮▮▮▮▯▯▯▯▯▯ 40%".</summary>
    private static void Lapor(string ikon, string? urutan)
    {
        string s, nama;
        lock (kunci)
        {
            s = sasaran;
            nama = namaSasaran;
        }
        float v;
        bool bisu;
        try
        {
            if (s == "")
            {
                var ep = Utama();
                ep.GetMasterVolumeLevelScalar(out v);
                ep.GetMute(out bisu);
            }
            else
            {
                var app = Aplikasi().GetValueOrDefault(s);
                if (app.Vol == null || app.Vol.Count == 0)
                {
                    Kirim(ikon, nama, "");
                    return;
                }
                app.Vol[0].GetMasterVolume(out v);
                app.Vol[0].GetMute(out bisu);
            }
        }
        catch
        {
            Kirim(ikon, nama, "");
            return;
        }
        int persen = (int)Math.Round(v * 100);
        int isi = (int)Math.Round(v * 10);
        var batang = new string('▮', isi) + new string('▯', 10 - isi);
        var keadaan = bisu ? "🔇 bisu" : $"{batang} {persen}%";
        var depan = urutan != null ? $"[{urutan}] " : "";
        Kirim(ikon, $"{depan}{nama}  ·  {keadaan}", bisu ? "bisu" : $"{persen}%");
    }

    // ------------------------------------------------------------------ Windows Core Audio

    private const int eRender = 0, eMultimedia = 1, CLSCTX_ALL = 23;

    private static IMMDevice Perangkat()
    {
        var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        Marshal.ThrowExceptionForHR(en.GetDefaultAudioEndpoint(eRender, eMultimedia, out var dev));
        return dev;
    }

    private static IAudioEndpointVolume Utama()
    {
        var iid = typeof(IAudioEndpointVolume).GUID;
        Marshal.ThrowExceptionForHR(Perangkat().Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out var o));
        return (IAudioEndpointVolume)o;
    }

    private static readonly Dictionary<uint, (string Kunci, string Nama)> namaProses = new();

    /// <summary>Aplikasi yang punya suara di speaker utama, dikelompokkan per program (Edge punya banyak proses).</summary>
    private static SortedDictionary<string, (string Nama, List<ISimpleAudioVolume> Vol)> Aplikasi()
    {
        var hasil = new SortedDictionary<string, (string Nama, List<ISimpleAudioVolume> Vol)>(StringComparer.OrdinalIgnoreCase);
        var iid = typeof(IAudioSessionManager2).GUID;
        Marshal.ThrowExceptionForHR(Perangkat().Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out var o));
        var manajer = (IAudioSessionManager2)o;
        Marshal.ThrowExceptionForHR(manajer.GetSessionEnumerator(out var daftar));
        daftar.GetCount(out int jumlah);
        for (int i = 0; i < jumlah; i++)
        {
            try
            {
                daftar.GetSession(i, out var sesi);
                sesi.GetState(out int keadaan);
                if (keadaan == 2) continue;                       // sudah berakhir
                string kunciApp, nama;
                if (sesi.IsSystemSoundsSession() == 0)
                {
                    kunciApp = "~sistem";
                    nama = "Suara sistem Windows";
                }
                else
                {
                    sesi.GetProcessId(out uint pid);
                    if (pid == 0) continue;
                    (kunciApp, nama) = NamaProses(pid);
                    if (kunciApp == "") continue;
                }
                var vol = (ISimpleAudioVolume)sesi;
                if (!hasil.TryGetValue(kunciApp, out var app))
                {
                    app = (nama, new List<ISimpleAudioVolume>());
                    hasil[kunciApp] = app;
                }
                app.Vol.Add(vol);
            }
            catch
            {
                // sesi aneh / proses sudah tutup: lewati
            }
        }
        return hasil;
    }

    private static (string Kunci, string Nama) NamaProses(uint pid)
    {
        lock (namaProses)
        {
            if (namaProses.TryGetValue(pid, out var ada)) return ada;
        }
        (string, string) hasil;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            var kunciApp = p.ProcessName.ToLowerInvariant();
            var nama = p.ProcessName;
            try
            {
                var jalur = p.MainModule?.FileName;
                if (!string.IsNullOrEmpty(jalur))
                {
                    var info = FileVersionInfo.GetVersionInfo(jalur);
                    if (!string.IsNullOrWhiteSpace(info.FileDescription)) nama = info.FileDescription.Trim();
                }
            }
            catch
            {
                // program berhak admin: cukup nama prosesnya
            }
            if (nama.Length > 28) nama = nama[..28] + "…";
            hasil = (kunciApp, nama);
        }
        catch
        {
            return ("", "");
        }
        lock (namaProses)
        {
            if (namaProses.Count > 300) namaProses.Clear();
            namaProses[pid] = hasil;
        }
        return hasil;
    }

    // ---- antarmuka COM (urutan fungsi harus sama persis dengan Windows)

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, int streamFlags, out IntPtr sessionControl);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, int streamFlags, out IntPtr audioVolume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessionEnum);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        void GetCount(out int count);
        void GetSession(int index, out IAudioSessionControl2 session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        // IAudioSessionControl
        void GetState(out int state);
        void GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid eventContext);
        void GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
        void SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid eventContext);
        void GetGroupingParam(out Guid grouping);
        void SetGroupingParam(ref Guid grouping, ref Guid eventContext);
        void RegisterAudioSessionNotification(IntPtr notifications);
        void UnregisterAudioSessionNotification(IntPtr notifications);
        // IAudioSessionControl2
        void GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetProcessId(out uint pid);
        /// <summary>0 (S_OK) = sesi suara sistem, 1 (S_FALSE) = bukan.</summary>
        [PreserveSig] int IsSystemSoundsSession();
        void SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        void SetMasterVolume(float level, ref Guid eventContext);
        void GetMasterVolume(out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid eventContext);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr notify);
        void UnregisterControlChangeNotify(IntPtr notify);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float levelDb, ref Guid eventContext);
        void SetMasterVolumeLevelScalar(float level, ref Guid eventContext);
        void GetMasterVolumeLevel(out float levelDb);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint channel, float levelDb, ref Guid eventContext);
        void SetChannelVolumeLevelScalar(uint channel, float level, ref Guid eventContext);
        void GetChannelVolumeLevel(uint channel, out float levelDb);
        void GetChannelVolumeLevelScalar(uint channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid eventContext);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
