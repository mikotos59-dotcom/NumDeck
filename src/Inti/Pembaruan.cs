using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace NumDeck.Inti;

/// <summary>
/// Cek & pasang versi baru dari GitHub Releases.
/// versi.json diambil lewat releases/latest/download (bukan API GitHub) supaya tidak kena batas 60 permintaan/jam.
/// </summary>
public static class Pembaruan
{
    public sealed record Info(int Kode, string Nama, string Catatan, string File, long Ukuran);

    private static readonly HttpClient Http = BuatHttp();

    private static HttpClient BuatHttp()
    {
        var h = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromSeconds(30) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("NumDeck/" + Versi.Nama);
        return h;
    }

    private static string UrlRilis => $"https://github.com/{Versi.RepoGithub}/releases/latest/download/";

    /// <summary>null = sudah versi terbaru. Melempar galat kalau gagal cek.</summary>
    public static async Task<Info?> Cek()
    {
        var json = await Http.GetStringAsync(UrlRilis + "versi.json");
        using var d = JsonDocument.Parse(json);
        var r = d.RootElement;
        var info = new Info(
            r.GetProperty("kode").GetInt32(),
            r.TryGetProperty("nama", out var n) ? n.GetString() ?? "" : "",
            r.TryGetProperty("catatan", out var c) ? c.GetString() ?? "" : "",
            r.GetProperty("file").GetString() ?? "",
            r.TryGetProperty("ukuran", out var u) ? u.GetInt64() : 0);
        return info.Kode > Versi.Kode ? info : null;
    }

    /// <summary>Unduh installer ke folder sementara. kemajuan: 0..100.</summary>
    public static async Task<string> Unduh(Info info, IProgress<int>? kemajuan = null)
    {
        var folder = Path.Combine(Path.GetTempPath(), "NumDeck-pembaruan");
        Directory.CreateDirectory(folder);
        foreach (var lama in Directory.GetFiles(folder, "*.exe")) { try { File.Delete(lama); } catch { } }
        var tujuan = Path.Combine(folder, info.File);
        using var resp = await Http.GetAsync(UrlRilis + info.File, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? info.Ukuran;
        await using (var masuk = await resp.Content.ReadAsStreamAsync())
        await using (var keluar = File.Create(tujuan))
        {
            var buf = new byte[81920];
            long dapat = 0;
            int n;
            while ((n = await masuk.ReadAsync(buf)) > 0)
            {
                await keluar.WriteAsync(buf.AsMemory(0, n));
                dapat += n;
                if (total > 0) kemajuan?.Report((int)(dapat * 100 / total));
            }
        }
        return tujuan;
    }

    /// <summary>
    /// Jalankan installer SETELAH NumDeck benar-benar tertutup (menunggu proses ini selesai lewat PowerShell),
    /// supaya tidak ada file terkunci saat dipasang. Pemanggil lalu menutup aplikasi.
    /// </summary>
    public static void Pasang(string installer)
    {
        int pid = Environment.ProcessId;
        string log = Path.Combine(Path.GetDirectoryName(installer) ?? Path.GetTempPath(), "pasang.log");
        static string Kutip(string t) => "'" + t.Replace("'", "''") + "'";
        var argumen = string.Join(",", new[] { "/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CLOSEAPPLICATIONS", "/LOG=\"" + log + "\"" }.Select(Kutip));
        var skrip = $"Wait-Process -Id {pid} -Timeout 90 -ErrorAction SilentlyContinue; Start-Sleep -Seconds 1; " +
                    $"Start-Process -FilePath {Kutip(installer)} -ArgumentList {argumen}";
        try
        {
            var psi = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-Command", skrip })
                psi.ArgumentList.Add(a);
            Process.Start(psi);
        }
        catch
        {
            Process.Start(new ProcessStartInfo(installer, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS") { UseShellExecute = true });
        }
    }
}
