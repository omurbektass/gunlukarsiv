using System.Windows.Input;
using System.Windows.Media;
using GunlukArsiv.Helpers;
using GunlukArsiv.Models;
using GunlukArsiv.Services;

namespace GunlukArsiv.ViewModels;

/// <summary>Görünüm ve dil ayarları. Değişiklikler anında uygulanır ve kısa bir gecikmeyle kaydedilir.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly AppSettings _settings;
    private readonly Action _scheduleSave;
    private IReadOnlyList<string>? _fontFamilies;

    public SettingsViewModel(AppSettings settings, Action scheduleSave)
    {
        _settings = settings;
        _scheduleSave = scheduleSave;
        RestoreDefaultFontCommand = new RelayCommand(() => FontFamilyName = JournalFonts.Default);
        PreviewSoundCommand = new RelayCommand(() => PlaySound?.Invoke(TypingSoundKind.Key), () => TypewriterSound);
    }

    /// <summary>Ses çalma işlevi (pencere bağlar; testler değiştirir).</summary>
    internal Action<TypingSoundKind>? PlaySound { get; set; }

    /// <summary>Ayarlanan düzeyde kısa bir daktilo sesi çalar. Kaydırıcı oynarken ses çalınmaz.</summary>
    public ICommand PreviewSoundCommand { get; }

    public ICommand RestoreDefaultFontCommand { get; }

    public bool CanRestoreDefaultFont => !string.Equals(_settings.FontFamily, JournalFonts.Default, StringComparison.OrdinalIgnoreCase);

    public double MinFontSize => AppSettings.MinFontSize;

    public double MaxFontSize => AppSettings.MaxFontSize;

    public double MinLineSpacing => AppSettings.MinLineSpacing;

    public double MaxLineSpacing => AppSettings.MaxLineSpacing;

    public string Version => AppInfo.Version;

    public string GitHubUrl => AppInfo.GitHubUrl;

    /// <summary>Ayar açıldığında hemen bir denetim yapılabilmesi için.</summary>
    public event EventHandler? CheckForUpdatesEnabled;

    /// <summary>İsteğe bağlı güncelleme denetimi (varsayılan kapalı).</summary>
    public bool CheckForUpdates
    {
        get => _settings.CheckForUpdates;
        set
        {
            if (_settings.CheckForUpdates == value)
            {
                return;
            }

            _settings.CheckForUpdates = value;
            OnPropertyChanged();
            if (!value)
            {
                AutoInstallUpdates = false; // denetim kapalıyken otomatik kurulum da kapalıdır
            }

            _scheduleSave();
            if (value)
            {
                CheckForUpdatesEnabled?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Yeni sürümü indirip hemen kur (varsayılan kapalı; yalnızca denetim açıkken etkili).</summary>
    public bool AutoInstallUpdates
    {
        get => _settings.AutoInstallUpdates;
        set
        {
            if (_settings.AutoInstallUpdates == value)
            {
                return;
            }

            _settings.AutoInstallUpdates = value;
            OnPropertyChanged();
            _scheduleSave();
            if (value && _settings.CheckForUpdates)
            {
                CheckForUpdatesEnabled?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string LastUpdateCheckText => _settings.LastUpdateCheckUtc is DateTime last
        ? Loc.F("Update_LastChecked", last.ToLocalTime().ToString("g", Loc.Culture))
        : Loc.T("Update_NeverChecked");

    internal void RefreshUpdateInfo() => OnPropertyChanged(nameof(LastUpdateCheckText));

    /// <summary>Daktilo modu ayarlarından biri değişti (görünüm hemen uygular).</summary>
    public event EventHandler? TypewriterSettingsChanged;

    public double MinTypewriterIdleSeconds => AppSettings.MinTypewriterIdleSeconds;

    public double MaxTypewriterIdleSeconds => AppSettings.MaxTypewriterIdleSeconds;

    public bool TypewriterMode
    {
        get => _settings.TypewriterMode;
        set
        {
            if (_settings.TypewriterMode == value)
            {
                return;
            }

            _settings.TypewriterMode = value;
            OnPropertyChanged();
            _scheduleSave();
            TypewriterSettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool StartupAnimation
    {
        get => _settings.StartupAnimation;
        set
        {
            if (_settings.StartupAnimation == value)
            {
                return;
            }

            _settings.StartupAnimation = value;
            OnPropertyChanged();
            _scheduleSave();
        }
    }

    public bool StartupAnimationSound
    {
        get => _settings.StartupAnimationSound;
        set
        {
            if (_settings.StartupAnimationSound == value)
            {
                return;
            }

            _settings.StartupAnimationSound = value;
            OnPropertyChanged();
            _scheduleSave();
        }
    }

    public bool TypewriterSound
    {
        get => _settings.TypewriterSound;
        set
        {
            if (_settings.TypewriterSound == value)
            {
                return;
            }

            _settings.TypewriterSound = value;
            OnPropertyChanged();
            CommandManager.InvalidateRequerySuggested();
            _scheduleSave();
        }
    }

    /// <summary>Daktilo seslerinin düzeyi (%0–100); sonraki tuştan itibaren geçerlidir.</summary>
    public double TypewriterSoundVolume
    {
        get => _settings.TypewriterSoundVolume;
        set
        {
            var volume = (int)Math.Round(Math.Clamp(value, 0, 100));
            if (_settings.TypewriterSoundVolume == volume)
            {
                return;
            }

            _settings.TypewriterSoundVolume = volume;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TypewriterSoundVolumeText));
            _scheduleSave();
        }
    }

    public bool TypewriterSoundReturn
    {
        get => _settings.TypewriterSoundReturn;
        set
        {
            if (_settings.TypewriterSoundReturn == value)
            {
                return;
            }

            _settings.TypewriterSoundReturn = value;
            OnPropertyChanged();
            _scheduleSave();
        }
    }

    public bool TypewriterSoundSpace
    {
        get => _settings.TypewriterSoundSpace;
        set
        {
            if (_settings.TypewriterSoundSpace == value)
            {
                return;
            }

            _settings.TypewriterSoundSpace = value;
            OnPropertyChanged();
            _scheduleSave();
        }
    }

    public bool TypewriterSoundDelete
    {
        get => _settings.TypewriterSoundDelete;
        set
        {
            if (_settings.TypewriterSoundDelete == value)
            {
                return;
            }

            _settings.TypewriterSoundDelete = value;
            OnPropertyChanged();
            _scheduleSave();
        }
    }

    /// <summary>Yazma sesi profili; sonraki tuştan itibaren duyulur (yeniden başlatma gerekmez).</summary>
    public string TypewriterSoundProfile
    {
        get => _settings.TypewriterSoundProfile;
        set
        {
            var profile = TypingSoundProfiles.Normalize(value);
            if (_settings.TypewriterSoundProfile == profile)
            {
                return;
            }

            _settings.TypewriterSoundProfile = profile;
            OnPropertyChanged();
            _scheduleSave();
        }
    }

    public bool TypewriterSoundVariation
    {
        get => _settings.TypewriterSoundVariation;
        set
        {
            if (_settings.TypewriterSoundVariation == value)
            {
                return;
            }

            _settings.TypewriterSoundVariation = value;
            OnPropertyChanged();
            _scheduleSave();
        }
    }

    /// <summary>Normale dönme süresi (saniye, tam sayı, 5–30).</summary>
    public double TypewriterIdleSeconds
    {
        get => _settings.TypewriterIdleSeconds;
        set
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            value = Math.Clamp(Math.Round(value), AppSettings.MinTypewriterIdleSeconds, AppSettings.MaxTypewriterIdleSeconds);
            if (_settings.TypewriterIdleSeconds.Equals(value))
            {
                return;
            }

            _settings.TypewriterIdleSeconds = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TypewriterIdleText));
            _scheduleSave();
            TypewriterSettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string TypewriterIdleText => Loc.F("Settings_TypewriterDelayValue", _settings.TypewriterIdleSeconds.ToString("0", Loc.Culture));

    /// <summary>Dile göre yüzde: Türkçede "%20", İngilizcede "20%".</summary>
    public string TypewriterSoundVolumeText => (_settings.TypewriterSoundVolume / 100.0).ToString("P0", Loc.Culture);

    internal void RefreshTypewriterText()
    {
        OnPropertyChanged(nameof(TypewriterIdleText));
        OnPropertyChanged(nameof(TypewriterSoundVolumeText));
    }

    public AppTheme Theme
    {
        get => _settings.Theme;
        set
        {
            if (_settings.Theme == value)
            {
                return;
            }

            _settings.Theme = value;
            ThemeService.Apply(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDarkTheme));
            _scheduleSave();
        }
    }

    /// <summary>Yazı alanındaki hızlı tema düğmesi: koyu ↔ açık.</summary>
    public bool IsDarkTheme
    {
        get => _settings.Theme == AppTheme.Dark || (_settings.Theme == AppTheme.System && ThemeService.IsDark);
        set => Theme = value ? AppTheme.Dark : AppTheme.Light;
    }

    /// <summary>Sistem teması değişince hızlı tema düğmesini günceller.</summary>
    internal void RefreshThemeState() => OnPropertyChanged(nameof(IsDarkTheme));

    public string Language
    {
        get => _settings.Language;
        set
        {
            value = value == "en" ? "en" : "tr";
            if (_settings.Language == value)
            {
                return;
            }

            _settings.Language = value;
            Loc.Apply(value);
            OnPropertyChanged();
            _scheduleSave();
        }
    }

    /// <summary>Gömülü daktilo fontları, ardından sistemde yüklü yazı tipleri (ayarlar ilk açıldığında yüklenir).</summary>
    public IReadOnlyList<string> FontFamilies => _fontFamilies ??= LoadFontFamilies();

    public string FontFamilyName
    {
        get => _settings.FontFamily;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || _settings.FontFamily == value)
            {
                return;
            }

            _settings.FontFamily = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EditorFontFamily));
            OnPropertyChanged(nameof(CanRestoreDefaultFont));
            _scheduleSave();
        }
    }

    public FontFamily EditorFontFamily => JournalFonts.Create(_settings.FontFamily);

    public double FontSize
    {
        get => _settings.FontSize;
        set
        {
            value = Math.Round(Math.Clamp(value, AppSettings.MinFontSize, AppSettings.MaxFontSize));
            if (_settings.FontSize.Equals(value))
            {
                return;
            }

            _settings.FontSize = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EditorLineHeight));
            _scheduleSave();
        }
    }

    public double LineSpacing
    {
        get => _settings.LineSpacing;
        set
        {
            value = Math.Round(Math.Clamp(value, AppSettings.MinLineSpacing, AppSettings.MaxLineSpacing), 1);
            if (_settings.LineSpacing.Equals(value))
            {
                return;
            }

            _settings.LineSpacing = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EditorLineHeight));
            _scheduleSave();
        }
    }

    public double EditorLineHeight => Math.Round(_settings.FontSize * _settings.LineSpacing, 1);

    private IReadOnlyList<string> LoadFontFamilies()
    {
        var system = Fonts.SystemFontFamilies
            .Select(f => f.Source)
            .Where(n => !string.IsNullOrWhiteSpace(n) && !n.StartsWith('@') && !JournalFonts.IsBundled(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.Create(Loc.Culture, ignoreCase: true));
        var names = JournalFonts.Bundled.Concat(system).ToList();
        if (!names.Contains(_settings.FontFamily, StringComparer.OrdinalIgnoreCase))
        {
            names.Insert(JournalFonts.Bundled.Count, _settings.FontFamily);
        }

        return names;
    }
}
