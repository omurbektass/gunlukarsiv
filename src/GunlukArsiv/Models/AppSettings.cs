using GunlukArsiv.Helpers;

namespace GunlukArsiv.Models;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>Kullanıcı ayarları. %APPDATA%\GunlukArsiv\settings.json dosyasında saklanır.</summary>
public sealed class AppSettings
{
    public const double MinFontSize = 12;
    public const double MaxFontSize = 32;
    public const double MinLineSpacing = 1.0;
    public const double MaxLineSpacing = 2.4;
    public const double MinTypewriterIdleSeconds = 5;
    public const double MaxTypewriterIdleSeconds = 60;

    public string? JournalFolder { get; set; }

    public AppTheme Theme { get; set; } = AppTheme.System;

    public string FontFamily { get; set; } = JournalFonts.Default;

    public double FontSize { get; set; } = 17;

    public double LineSpacing { get; set; } = 1.6;

    public string Language { get; set; } = "tr";

    public bool SidebarOpen { get; set; } = true;

    public double WindowWidth { get; set; } = 1120;

    public double WindowHeight { get; set; } = 740;

    public double? WindowLeft { get; set; }

    public double? WindowTop { get; set; }

    public bool WindowMaximized { get; set; }

    /// <summary>İsteğe bağlı güncelleme denetimi. Varsayılan olarak kapalıdır (gizlilik).</summary>
    public bool CheckForUpdates { get; set; }

    public DateTime? LastUpdateCheckUtc { get; set; }

    /// <summary>Yeni sürüm bulununca indirip hemen kur (yalnızca denetim açıkken; varsayılan kapalı).</summary>
    public bool AutoInstallUpdates { get; set; }

    /// <summary>Kullanıcının "Bu sürümü atla" dediği sürüm (ör. "1.1.0").</summary>
    public string? SkippedUpdateVersion { get; set; }

    /// <summary>Daktilo modu: yazarken görünüm yakınlaşır ve imleci izler, üst satırlar silikleşir.</summary>
    public bool TypewriterMode { get; set; } = true;

    /// <summary>Açılışta logotype animasyonu (varsayılan açık).</summary>
    public bool StartupAnimation { get; set; } = true;

    /// <summary>Açılış animasyonunda hafif daktilo sesleri (varsayılan açık; kullanıcının kapattığı seçim korunur).</summary>
    public bool StartupAnimationSound { get; set; } = true;

    /// <summary>Günlük yazarken mekanik daktilo sesleri (ana anahtar; alt seçenekler kapatılınca silinmez).</summary>
    public bool TypewriterSound { get; set; } = true;

    /// <summary>Daktilo seslerinin düzeyi, %0–100.</summary>
    public int TypewriterSoundVolume { get; set; } = 20;

    public bool TypewriterSoundReturn { get; set; } = true;

    public bool TypewriterSoundSpace { get; set; } = true;

    public bool TypewriterSoundDelete { get; set; } = true;

    /// <summary>Yazma sesi profili (<see cref="Services.TypingSoundProfiles"/>); eski ayar dosyalarında yoksa varsayılan.</summary>
    public string TypewriterSoundProfile { get; set; } = Services.TypingSoundProfiles.Default;

    /// <summary>Doğal ses varyasyonları: her tuşta başka kayıt, çok hafif düzey ve perde farkı.</summary>
    public bool TypewriterSoundVariation { get; set; } = true;

    /// <summary>Yazma bırakıldıktan kaç saniye sonra görünüm normale döner.</summary>
    public double TypewriterIdleSeconds { get; set; } = 20;

    /// <summary>Geçersiz veya elle bozulmuş değerleri güvenli aralıklara çeker.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Theme))
        {
            Theme = AppTheme.System;
        }

        FontFamily = string.IsNullOrWhiteSpace(FontFamily) ? JournalFonts.Default : FontFamily.Trim();
        FontSize = Clamp(FontSize, MinFontSize, MaxFontSize, 17);
        LineSpacing = Clamp(LineSpacing, MinLineSpacing, MaxLineSpacing, 1.6);
        TypewriterIdleSeconds = Clamp(TypewriterIdleSeconds, MinTypewriterIdleSeconds, MaxTypewriterIdleSeconds, 20);
        TypewriterSoundVolume = Math.Clamp(TypewriterSoundVolume, 0, 100);
        TypewriterSoundProfile = Services.TypingSoundProfiles.Normalize(TypewriterSoundProfile);
        Language = Language is "en" ? "en" : "tr";
        WindowWidth = Clamp(WindowWidth, 520, 10000, 1120);
        WindowHeight = Clamp(WindowHeight, 400, 10000, 740);
        if (string.IsNullOrWhiteSpace(JournalFolder))
        {
            JournalFolder = null;
        }
    }

    private static double Clamp(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
