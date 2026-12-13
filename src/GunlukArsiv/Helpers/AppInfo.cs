using System.Reflection;

namespace GunlukArsiv.Helpers;

public static class AppInfo
{
    /// <summary>Projenin GitHub adresi. Depoyu kendi hesabınızda yayımlarsanız bu adresi güncelleyin.</summary>
    public const string GitHubUrl = "https://github.com/omurbektass/gunlukarsiv";

    public static string Version { get; } = ReadVersion();

    public static string ReadLicenseText()
    {
        using var stream = typeof(AppInfo).Assembly.GetManifestResourceStream("GunlukArsiv.LICENSE.txt");
        if (stream is null)
        {
            return "MIT License";
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string ReadVersion()
    {
        var info = typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrEmpty(info))
        {
            return typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        }

        var plus = info.IndexOf('+');
        return plus > 0 ? info[..plus] : info;
    }
}
