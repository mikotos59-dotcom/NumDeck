using System.Reflection;

namespace NumDeck.Inti;

public static class Versi
{
    private static readonly Assembly Asm = typeof(Versi).Assembly;

    private static string Meta(string kunci, string bawaan) =>
        Asm.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == kunci)?.Value ?? bawaan;

    /// <summary>Mis. "0.1.0".</summary>
    public static string Nama
    {
        get
        {
            var v = Asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            int plus = v.IndexOf('+');
            return plus > 0 ? v[..plus] : v;
        }
    }

    /// <summary>Nomor build dari GitHub Actions (naik terus). 0 = build lokal.</summary>
    public static int Kode => int.TryParse(Meta("KodeBuild", "0"), out var k) ? k : 0;

    public static string RepoGithub => Meta("RepoGithub", "mikotos59-dotcom/numdeck");

    public const string Pencipta = "@SuS_X_x";
    public const string Discord = "https://discord.gg/VRqw9EGUpb";
    public static string HalamanGithub => "https://github.com/" + RepoGithub;
}
