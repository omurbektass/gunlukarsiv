using System.Text.Json;
using System.Text.Json.Serialization;
using GunlukArsiv.Helpers;
using GunlukArsiv.Models;

namespace GunlukArsiv.Services;

/// <summary>
/// Ayarları %APPDATA%\GunlukArsiv\settings.json dosyasında saklar. Bu konum kaldırma ve yükseltme işlemlerinden etkilenmez.
/// </summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public SettingsService(string filePath)
    {
        FilePath = filePath;
    }

    public string FilePath { get; }

    public static string DefaultSettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        AppEdition.Id,
        "settings.json");

    /// <summary>Kurulum sihirbazının seçilen günlük klasörünü yazdığı dosya (uygulama klasöründe).</summary>
    public static string InstallerDefaultsPath => Path.Combine(AppContext.BaseDirectory, "defaults.ini");

    /// <summary>
    /// Varsayılan günlük klasörü: kullanıcının gerçek Belgeler klasörü (Windows Bilinen Klasör API'si ile bulunur)
    /// altında GunlukArsiv\Gunlukler. Kullanıcı adı veya sürücü harfi sabit kodlanmaz.
    /// </summary>
    public static string DefaultJournalFolder()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify);
        if (string.IsNullOrWhiteSpace(documents))
        {
            documents = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents");
        }

        return Path.Combine(documents, AppEdition.Id, "Gunlukler");
    }

    /// <summary>defaults.ini içindeki JournalFolder değerini okur (yoksa null).</summary>
    public static string? ReadInstallerDefault(string iniPath)
    {
        try
        {
            if (!File.Exists(iniPath))
            {
                return null;
            }

            foreach (var raw in TextFile.ReadAllText(iniPath).Split('\n'))
            {
                var line = raw.Trim();
                if (!line.StartsWith("JournalFolder", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var eq = line.IndexOf('=');
                if (eq < 0)
                {
                    continue;
                }

                var value = Environment.ExpandEnvironmentVariables(line[(eq + 1)..].Trim().Trim('"'));
                return Path.IsPathFullyQualified(value) ? value : null;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return null;
    }

    public AppSettings Load()
    {
        AppSettings? settings = null;
        try
        {
            if (File.Exists(FilePath))
            {
                settings = JsonSerializer.Deserialize<AppSettings>(TextFile.ReadAllText(FilePath), JsonOptions);
            }
        }
        catch (JsonException)
        {
            // Bozuk ayar dosyası: incelenebilmesi için yedeklenir, varsayılanlarla devam edilir.
            TryBackupCorruptFile();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        settings ??= new AppSettings();
        settings.Normalize();
        return settings;
    }

    public void Save(AppSettings settings) =>
        TextFile.WriteAllTextAtomic(FilePath, JsonSerializer.Serialize(settings, JsonOptions));

    /// <summary>Ayarda kayıtlı klasör yoksa: kurulumda seçilen klasör, o da yoksa Belgeler altındaki varsayılan.</summary>
    public static string ResolveJournalFolder(AppSettings settings, string? installerDefaultsPath = null) =>
        settings.JournalFolder
        ?? (AppEdition.IsTest ? null : ReadInstallerDefault(installerDefaultsPath ?? InstallerDefaultsPath))
        ?? DefaultJournalFolder();

    private void TryBackupCorruptFile()
    {
        try
        {
            File.Copy(FilePath, FilePath + ".bozuk.bak", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
