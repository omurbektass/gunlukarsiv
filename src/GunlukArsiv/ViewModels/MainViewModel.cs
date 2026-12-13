using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using GunlukArsiv.Helpers;
using GunlukArsiv.Models;
using GunlukArsiv.Services;
using Microsoft.Win32;

namespace GunlukArsiv.ViewModels;

/// <summary>Ana pencerenin durumu: açık günlük, otomatik kayıt, kenar menüsü, arama, odak modu ve depolama işlemleri.</summary>
public sealed class MainViewModel : ObservableObject
{
    private const int AutoSaveDelayMs = 750;

    private readonly SettingsService _settingsService;
    private readonly AppSettings _settings;
    private readonly SearchService _search = new();
    private readonly DayWatcher _dayWatcher = new();
    private readonly DispatcherTimer _autoSaveTimer;
    private readonly DispatcherTimer _statsTimer;
    private readonly DispatcherTimer _dayTimer;
    private readonly DispatcherTimer _searchTimer;
    private readonly DispatcherTimer _settingsSaveTimer;
    private readonly DispatcherTimer _updateTimer;
    private bool _isInstallingUpdate;
    private readonly Dictionary<DateOnly, EntryItem> _entryIndex = [];

    private JournalStore _store = null!;
    private EditorSession _session = null!;
    private CancellationTokenSource? _searchCts;
    private ObservableCollection<EntryItem> _entries = [];
    private ICollectionView _entriesView;
    private bool _loadingText;
    private bool _failureNotified;

    private string _text = string.Empty;
    private DateOnly _currentDate;
    private EditorState _state = EditorState.Empty;
    private bool _isEditorEnabled = true;
    private bool _isFocusMode;
    private bool _isSettingsOpen;
    private bool _isNewDayBannerVisible;
    private UpdateInfo? _availableUpdate;
    private bool _isCheckingUpdate;
    private string _searchQuery = string.Empty;
    private bool _isSearchActive;
    private int _wordCount;
    private int _charCount;

    public MainViewModel(SettingsService settingsService, AppSettings settings)
    {
        _settingsService = settingsService;
        _settings = settings;
        Settings = new SettingsViewModel(settings, ScheduleSettingsSave);
        _entriesView = CreateView(_entries);

        _autoSaveTimer = CreateTimer(AutoSaveDelayMs, async () => await SaveNowAsync());
        _statsTimer = CreateTimer(200, UpdateStats);
        _dayTimer = CreateTimer(30_000, CheckDayChange, autoStop: false);
        _searchTimer = CreateTimer(250, async () => await RunSearchAsync());
        _settingsSaveTimer = CreateTimer(500, SaveSettingsNow);
        // Uygulama uzun süre açık kalırsa saatte bir bakılır; denetim yine de 24 saatte bir yapılır.
        _updateTimer = CreateTimer(3_600_000, () =>
        {
            if (UpdateService.ShouldAutoCheck(_settings, DateTime.UtcNow, atStartup: false))
            {
                _ = CheckForUpdatesAsync(userInitiated: false);
            }
        }, autoStop: false);

        SaveCommand = new AsyncRelayCommand(async () => await SaveNowAsync(userInitiated: true));
        TodayCommand = new AsyncRelayCommand(GoToTodayAsync);
        OpenEntryCommand = new AsyncRelayCommand(async p =>
        {
            if (p is DateOnly date)
            {
                await OpenEntryAsync(date);
            }
        });
        ToggleSidebarCommand = new RelayCommand(ToggleSidebar);
        ToggleFocusCommand = new RelayCommand(() => IsFocusMode = !IsFocusMode);
        EscapeCommand = new RelayCommand(HandleEscape);
        FocusSearchCommand = new RelayCommand(FocusSearch);
        ExportCommand = new AsyncRelayCommand(ExportCurrentAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteCurrentAsync, () => IsEditorEnabled && (Text.Length > 0 || _store?.Exists(CurrentDate) == true));
        OpenSettingsCommand = new RelayCommand(() => { IsFocusMode = false; IsSettingsOpen = true; });
        CloseSettingsCommand = new RelayCommand(() => IsSettingsOpen = false);
        DismissBannerCommand = new RelayCommand(() => IsNewDayBannerVisible = false);
        ClearSearchCommand = new RelayCommand(() => SearchQuery = string.Empty);
        ChangeFolderCommand = new AsyncRelayCommand(ChangeFolderAsync);
        OpenFolderCommand = new RelayCommand(OpenFolder);
        ExportAllCommand = new AsyncRelayCommand(ExportAllAsync);
        ImportCommand = new AsyncRelayCommand(ImportAsync);
        BackupCommand = new AsyncRelayCommand(BackupAsync);
        OpenGitHubCommand = new RelayCommand(() => OpenExternal(AppInfo.GitHubUrl));
        ShowLicenseCommand = new RelayCommand(() => LicenseRequested?.Invoke(this, EventArgs.Empty));
        CheckUpdatesNowCommand = new AsyncRelayCommand(() => CheckForUpdatesAsync(userInitiated: true), () => !_isCheckingUpdate);
        OpenUpdatePageCommand = new RelayCommand(() =>
        {
            if (_availableUpdate is { } update)
            {
                OpenExternal(update.PageUrl);
            }

            AvailableUpdate = null;
        });
        SkipUpdateCommand = new RelayCommand(() =>
        {
            if (_availableUpdate is { } update)
            {
                _settings.SkippedUpdateVersion = UpdateService.Display(update.Version);
                ScheduleSettingsSave();
            }

            AvailableUpdate = null;
        });
        DismissUpdateBannerCommand = new RelayCommand(() => AvailableUpdate = null);
        Settings.CheckForUpdatesEnabled += async (_, _) => await CheckForUpdatesAsync(userInitiated: false);

        Loc.LanguageChanged += (_, _) => OnLanguageChanged();
        SystemEvents.TimeChanged += OnSystemClockEvent;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    /// <summary>Bir günlük yüklendiğinde (geri alma geçmişini sıfırlamak ve odağı vermek için).</summary>
    public event EventHandler? EntryLoaded;

    public event EventHandler? SearchFocusRequested;

    /// <summary>Kurulum başlatıldı: pencere kapanmalı ki kurulum dosyaları değiştirebilsin.</summary>
    public event EventHandler? UpdateInstallStarted;

    public event EventHandler? LicenseRequested;

    public SettingsViewModel Settings { get; }

    public ICommand CheckUpdatesNowCommand { get; }

    public ICommand OpenUpdatePageCommand { get; }

    public ICommand SkipUpdateCommand { get; }

    public ICommand DismissUpdateBannerCommand { get; }

    /// <summary>Otomatik denetimde bulunan ve kullanıcının henüz kapatmadığı yeni sürüm.</summary>
    public UpdateInfo? AvailableUpdate
    {
        get => _availableUpdate;
        private set
        {
            if (SetProperty(ref _availableUpdate, value))
            {
                OnPropertyChanged(nameof(IsUpdateBannerVisible));
                OnPropertyChanged(nameof(UpdateBannerText));
                OnPropertyChanged(nameof(AreUpdateActionsVisible));
            }
        }
    }

    public bool IsUpdateBannerVisible => _availableUpdate is not null;

    public string UpdateBannerText => _availableUpdate is { } update
        ? Loc.F(_isInstallingUpdate ? "Update_Installing" : "Update_Available", UpdateService.Display(update.Version), AppInfo.Version)
        : string.Empty;

    /// <summary>Otomatik kurulum sürerken bildirimde düğme gösterilmez.</summary>
    public bool AreUpdateActionsVisible => !_isInstallingUpdate;

    private bool IsInstallingUpdate
    {
        set
        {
            _isInstallingUpdate = value;
            OnPropertyChanged(nameof(UpdateBannerText));
            OnPropertyChanged(nameof(AreUpdateActionsVisible));
        }
    }

    public ICommand SaveCommand { get; }

    public ICommand TodayCommand { get; }

    public ICommand OpenEntryCommand { get; }

    public ICommand ToggleSidebarCommand { get; }

    public ICommand ToggleFocusCommand { get; }

    public ICommand EscapeCommand { get; }

    public ICommand FocusSearchCommand { get; }

    public ICommand ExportCommand { get; }

    public ICommand DeleteCommand { get; }

    public ICommand OpenSettingsCommand { get; }

    public ICommand CloseSettingsCommand { get; }

    public ICommand DismissBannerCommand { get; }

    public ICommand ClearSearchCommand { get; }

    public ICommand ChangeFolderCommand { get; }

    public ICommand OpenFolderCommand { get; }

    public ICommand ExportAllCommand { get; }

    public ICommand ImportCommand { get; }

    public ICommand BackupCommand { get; }

    public ICommand OpenGitHubCommand { get; }

    public ICommand ShowLicenseCommand { get; }

    public ObservableCollection<SearchResultItem> SearchResults { get; } = [];

    public ICollectionView EntriesView
    {
        get => _entriesView;
        private set => SetProperty(ref _entriesView, value);
    }

    public bool IsListEmpty => _entries.Count == 0;

    public string JournalFolder => _store?.RootFolder ?? string.Empty;

    public string Text
    {
        get => _text;
        set
        {
            value ??= string.Empty;
            if (!SetProperty(ref _text, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsPlaceholderVisible));
            if (_loadingText || !IsEditorEnabled || _session is null || !_session.IsLoaded)
            {
                return;
            }

            _session.UpdateText(value);
            State = EditorState.Unsaved;
            Restart(_autoSaveTimer);
            Restart(_statsTimer);
        }
    }

    public DateOnly CurrentDate
    {
        get => _currentDate;
        private set
        {
            if (SetProperty(ref _currentDate, value))
            {
                OnPropertyChanged(nameof(HeaderTitle));
                OnPropertyChanged(nameof(IsToday));
            }
        }
    }

    public string HeaderTitle => _currentDate == default ? string.Empty : DateText.Long(_currentDate, Loc.Culture);

    public bool IsToday => _currentDate == _dayWatcher.Today;

    public bool IsPlaceholderVisible => _text.Length == 0 && IsEditorEnabled;

    public bool IsEditorEnabled
    {
        get => _isEditorEnabled;
        private set
        {
            if (SetProperty(ref _isEditorEnabled, value))
            {
                OnPropertyChanged(nameof(IsPlaceholderVisible));
            }
        }
    }

    public EditorState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string StatusText => _state switch
    {
        EditorState.Empty => Loc.T("Status_Empty"),
        EditorState.Unsaved => Loc.T("Status_Unsaved"),
        EditorState.Saving => Loc.T("Status_Saving"),
        EditorState.Saved => Loc.T("Status_Saved"),
        EditorState.Failed => Loc.T("Status_Failed"),
        EditorState.Locked => Loc.T("Status_Locked"),
        _ => string.Empty,
    };

    public string WordCountText => Loc.F("Stats_Words", _wordCount.ToString("N0", Loc.Culture));

    public string CharCountText => Loc.F("Stats_Chars", _charCount.ToString("N0", Loc.Culture));

    public bool IsSidebarOpen
    {
        get => _settings.SidebarOpen;
        set
        {
            if (_settings.SidebarOpen == value)
            {
                return;
            }

            _settings.SidebarOpen = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSidebarVisible));
            ScheduleSettingsSave();
        }
    }

    public bool IsSidebarVisible => IsSidebarOpen && !IsFocusMode;

    public bool IsFocusMode
    {
        get => _isFocusMode;
        set
        {
            if (SetProperty(ref _isFocusMode, value))
            {
                if (value)
                {
                    IsSettingsOpen = false;
                }

                OnPropertyChanged(nameof(IsSidebarVisible));
            }
        }
    }

    public bool IsSettingsOpen
    {
        get => _isSettingsOpen;
        set => SetProperty(ref _isSettingsOpen, value);
    }

    public bool IsNewDayBannerVisible
    {
        get => _isNewDayBannerVisible;
        private set => SetProperty(ref _isNewDayBannerVisible, value);
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            value ??= string.Empty;
            if (!SetProperty(ref _searchQuery, value))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(value))
            {
                _searchTimer.Stop();
                _searchCts?.Cancel();
                SearchResults.Clear();
                IsSearchActive = false;
            }
            else
            {
                Restart(_searchTimer);
            }
        }
    }

    public bool IsSearchActive
    {
        get => _isSearchActive;
        private set
        {
            if (SetProperty(ref _isSearchActive, value))
            {
                OnPropertyChanged(nameof(SearchSummary));
            }
        }
    }

    public string SearchSummary => SearchResults.Count == 0
        ? Loc.T("Search_NoResults")
        : Loc.F("Search_ResultCount", SearchResults.Count.ToString("N0", Loc.Culture));

    // ------------------------------------------------------------------ Başlatma

    /// <summary>Günlük klasörünü hazırlar, listeyi tarar ve bugünün günlüğünü açar. Devam edilemiyorsa false döner.</summary>
    public async Task<bool> InitializeAsync()
    {
        var folder = SettingsService.ResolveJournalFolder(_settings);
        var store = new JournalStore(folder);
        var persist = true;
        try
        {
            await Task.Run(store.EnsureWritable);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            var fallback = SettingsService.DefaultJournalFolder();
            if (string.Equals(Path.GetFullPath(fallback), store.RootFolder, StringComparison.OrdinalIgnoreCase)
                || !Dialogs.AskYesNo(Loc.F("Error_FolderUnavailable", store.RootFolder, Describe(ex), fallback)))
            {
                if (string.Equals(Path.GetFullPath(fallback), store.RootFolder, StringComparison.OrdinalIgnoreCase))
                {
                    Dialogs.Error(Loc.F("Folder_NotWritable", store.RootFolder + "\n\n" + Describe(ex)));
                }

                return false;
            }

            store = new JournalStore(fallback);
            persist = _settings.JournalFolder is null;
            try
            {
                await Task.Run(store.EnsureWritable);
            }
            catch (Exception ex2) when (IsFileError(ex2))
            {
                Dialogs.Error(Loc.F("Folder_NotWritable", store.RootFolder + "\n\n" + Describe(ex2)));
                return false;
            }
        }

        if (persist && _settings.JournalFolder is null)
        {
            _settings.JournalFolder = store.RootFolder;
            SaveSettingsNow();
        }

        UseStore(store);
        await ReloadEntriesAsync();
        await OpenEntryAsync(_dayWatcher.Today, force: true);
        _dayTimer.Start();
        if (UpdateService.ShouldAutoCheck(_settings, DateTime.UtcNow, atStartup: true))
        {
            _ = CheckForUpdatesAsync(userInitiated: false);
        }

        _updateTimer.Start();

        return true;
    }

    // ------------------------------------------------------------------ Kayıt

    /// <summary>Bekleyen değişiklikleri kaydeder.</summary>
    public async Task<SaveOutcome> SaveNowAsync(bool userInitiated = false)
    {
        _autoSaveTimer.Stop();
        if (_session is null || !_session.IsLoaded || !IsEditorEnabled)
        {
            return new SaveOutcome(SaveStatus.NothingToSave);
        }

        if (!_session.IsDirty)
        {
            if (userInitiated && State == EditorState.Failed)
            {
                State = StateForCleanText();
            }

            return new SaveOutcome(SaveStatus.NothingToSave);
        }

        State = EditorState.Saving;
        var date = _session.Date;
        var outcome = await _session.SaveAsync();
        HandleSaveOutcome(date, outcome, showDialog: !_failureNotified || userInitiated);
        return outcome;
    }

    /// <summary>Pencere kapanırken çağrılır. Kapatmaya izin verilecekse true döner.</summary>
    public bool ConfirmClose()
    {
        _autoSaveTimer.Stop();
        SaveSettingsNow();
        if (_session is null || !_session.IsLoaded || !_session.IsDirty)
        {
            return true;
        }

        var outcome = _session.Save();
        if (outcome.Succeeded)
        {
            return true;
        }

        State = EditorState.Failed;
        var recovery = TryWriteRecoveryCopy(_session.Date, _session.Text);
        var message = Loc.F("Error_CloseSaveFailed", _store.GetPath(_session.Date), Describe(outcome.Error))
            + "\n\n"
            + (recovery is null ? Loc.T("Recovery_NotWritten") : Loc.F("Recovery_Written", recovery));
        return Dialogs.Confirm(message);
    }

    /// <summary>Windows oturumu kapanırken iletişim kutusu göstermeden kaydeder.</summary>
    public void SaveOnSessionEnding()
    {
        _autoSaveTimer.Stop();
        SaveSettingsNow();
        if (_session is { IsLoaded: true, IsDirty: true })
        {
            var outcome = _session.Save();
            if (!outcome.Succeeded)
            {
                TryWriteRecoveryCopy(_session.Date, _session.Text);
            }
        }
    }

    public void Shutdown()
    {
        _dayTimer.Stop();
        _updateTimer.Stop();
        _searchCts?.Cancel();
        SystemEvents.TimeChanged -= OnSystemClockEvent;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }

    public void SaveSettingsNow()
    {
        _settingsSaveTimer.Stop();
        try
        {
            _settingsService.Save(_settings);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            Debug.WriteLine("Ayarlar kaydedilemedi: " + ex.Message);
        }
    }

    public void ScheduleSettingsSave() => Restart(_settingsSaveTimer);

    private void HandleSaveOutcome(DateOnly date, SaveOutcome outcome, bool showDialog)
    {
        CommandManager.InvalidateRequerySuggested();
        if (outcome.Succeeded)
        {
            _failureNotified = false;
            if (outcome.Status is SaveStatus.Saved or SaveStatus.Removed)
            {
                _search.Invalidate(_store.GetPath(date));
                UpdateEntryPresence(date, outcome.Status == SaveStatus.Saved);
            }

            if (_session.IsDirty)
            {
                State = EditorState.Unsaved;
                Restart(_autoSaveTimer);
            }
            else
            {
                State = StateForCleanText();
            }

            return;
        }

        State = EditorState.Failed;
        if (showDialog)
        {
            _failureNotified = true;
            Dialogs.Error(Loc.F("Error_SaveFailed", Describe(outcome.Error)));
        }
    }

    private EditorState StateForCleanText() => _text.Trim().Length == 0 ? EditorState.Empty : EditorState.Saved;

    private async Task<bool> FlushAsync()
    {
        var outcome = await SaveNowAsync();
        return outcome.Succeeded;
    }

    // ------------------------------------------------------------------ Gezinme

    public async Task<bool> OpenEntryAsync(DateOnly date, bool force = false)
    {
        if (!force && _session.IsLoaded && _session.Date == date && IsEditorEnabled && CurrentDate == date)
        {
            IsSettingsOpen = false;
            return true;
        }

        if (!await FlushAsync())
        {
            Dialogs.Error(Loc.T("Error_SwitchBlocked"));
            return false;
        }

        var enabled = true;
        try
        {
            await _session.OpenAsync(date);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            enabled = false;
            Dialogs.Error(Loc.F("Error_LoadFailed", _store.GetPath(date), Describe(ex)));
        }

        _autoSaveTimer.Stop();
        IsEditorEnabled = enabled;
        CurrentDate = date;
        _loadingText = true;
        Text = enabled ? _session.Text : string.Empty;
        _loadingText = false;
        State = enabled ? StateForCleanText() : EditorState.Locked;
        UpdateStats();
        UpdateCurrentMarkers();
        IsSettingsOpen = false;
        if (date == _dayWatcher.Today)
        {
            IsNewDayBannerVisible = false;
        }

        CommandManager.InvalidateRequerySuggested();
        EntryLoaded?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private async Task GoToTodayAsync()
    {
        _dayWatcher.CheckForNewDay();
        OnPropertyChanged(nameof(IsToday));
        IsNewDayBannerVisible = false;
        await OpenEntryAsync(_dayWatcher.Today);
    }

    private void CheckDayChange()
    {
        if (!_dayWatcher.CheckForNewDay())
        {
            return;
        }

        // Önce mevcut günlüğü güvenle kaydet; metni yeni güne taşıma.
        _ = SaveNowAsync();
        OnPropertyChanged(nameof(IsToday));
        if (CurrentDate != _dayWatcher.Today)
        {
            IsNewDayBannerVisible = true;
        }
    }

    private void OnSystemClockEvent(object? sender, EventArgs e) =>
        Application.Current?.Dispatcher.BeginInvoke(CheckDayChange);

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            Application.Current?.Dispatcher.BeginInvoke(CheckDayChange);
        }
    }

    private void ToggleSidebar()
    {
        if (IsFocusMode)
        {
            IsFocusMode = false;
            IsSidebarOpen = true;
            return;
        }

        IsSidebarOpen = !IsSidebarOpen;
    }

    private void FocusSearch()
    {
        IsFocusMode = false;
        IsSettingsOpen = false;
        IsSidebarOpen = true;
        SearchFocusRequested?.Invoke(this, EventArgs.Empty);
    }

    private void HandleEscape()
    {
        if (IsSettingsOpen)
        {
            IsSettingsOpen = false;
        }
        else if (IsFocusMode)
        {
            IsFocusMode = false;
        }
    }

    // ------------------------------------------------------------------ Liste

    private void UseStore(JournalStore store)
    {
        _store = store;
        _session = new EditorSession(store);
        _search.Clear();
        OnPropertyChanged(nameof(JournalFolder));
    }

    private async Task ReloadEntriesAsync()
    {
        IReadOnlyList<JournalEntryInfo> scanned;
        try
        {
            scanned = await Task.Run(_store.Scan);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            scanned = [];
            Dialogs.Error(Loc.F("Report_Failed", Describe(ex)));
        }

        var culture = Loc.Culture;
        _entryIndex.Clear();
        var items = new List<EntryItem>(scanned.Count);
        foreach (var entry in scanned)
        {
            var item = CreateEntryItem(entry.Date, culture);
            _entryIndex[entry.Date] = item;
            items.Add(item);
        }

        _entries = new ObservableCollection<EntryItem>(items);
        EntriesView = CreateView(_entries);
        UpdateCurrentMarkers();
        OnPropertyChanged(nameof(IsListEmpty));
        if (IsSearchActive)
        {
            await RunSearchAsync();
        }
    }

    private void UpdateEntryPresence(DateOnly date, bool exists)
    {
        if (exists && !_entryIndex.ContainsKey(date))
        {
            var item = CreateEntryItem(date, Loc.Culture);
            item.IsCurrent = date == CurrentDate;
            var index = 0;
            while (index < _entries.Count && _entries[index].Date > date)
            {
                index++;
            }

            _entries.Insert(index, item);
            _entryIndex[date] = item;
        }
        else if (!exists && _entryIndex.Remove(date, out var existing))
        {
            _entries.Remove(existing);
        }

        OnPropertyChanged(nameof(IsListEmpty));
    }

    private void UpdateCurrentMarkers()
    {
        foreach (var item in _entries)
        {
            item.IsCurrent = item.Date == CurrentDate;
        }

        foreach (var result in SearchResults)
        {
            result.IsCurrent = result.Date == CurrentDate;
        }
    }

    private static EntryItem CreateEntryItem(DateOnly date, CultureInfo culture) =>
        new(date, DateText.Short(date, culture), DateText.Month(date, culture));

    private static ICollectionView CreateView(ObservableCollection<EntryItem> items)
    {
        var view = new ListCollectionView(items);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(EntryItem.MonthTitle)));
        return view;
    }

    private async void OnLanguageChanged()
    {
        OnPropertyChanged(nameof(HeaderTitle));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(UpdateBannerText));
        Settings.RefreshUpdateInfo();
        Settings.RefreshTypewriterText();
        OnPropertyChanged(nameof(WordCountText));
        OnPropertyChanged(nameof(CharCountText));
        OnPropertyChanged(nameof(SearchSummary));
        if (_store is not null)
        {
            await ReloadEntriesAsync();
        }
    }

    // ------------------------------------------------------------------ Arama

    private async Task RunSearchAsync()
    {
        _searchTimer.Stop();
        var query = SearchQuery;
        if (string.IsNullOrWhiteSpace(query))
        {
            return;
        }

        _searchCts?.Cancel();
        var cts = new CancellationTokenSource();
        _searchCts = cts;
        var snapshot = _entries.Select(e => new JournalEntryInfo(e.Date, _store.GetPath(e.Date))).ToList();
        IReadOnlyList<SearchHit> hits;
        try
        {
            hits = await _search.SearchAsync(snapshot, query, Loc.Culture, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested)
        {
            return;
        }

        var culture = Loc.Culture;
        SearchResults.Clear();
        foreach (var hit in hits)
        {
            SearchResults.Add(new SearchResultItem(hit.Date, DateText.Long(hit.Date, culture), hit.Snippet)
            {
                IsCurrent = hit.Date == CurrentDate,
            });
        }

        IsSearchActive = true;
        OnPropertyChanged(nameof(SearchSummary));
    }

    // ------------------------------------------------------------------ Günlük işlemleri

    private async Task ExportCurrentAsync()
    {
        var text = Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            Dialogs.Info(Loc.T("Export_Nothing"));
            return;
        }

        var path = Dialogs.SaveFile(JournalStore.FileNameFor(CurrentDate), Loc.T("Filter_Text"));
        if (path is null)
        {
            return;
        }

        try
        {
            await Task.Run(() => TextFile.WriteAllTextAtomic(path, text));
            Dialogs.Info(Loc.F("Export_Done", path));
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            Dialogs.Error(Loc.F("Export_Failed", Describe(ex)));
        }
    }

    private async Task DeleteCurrentAsync()
    {
        if (!IsEditorEnabled || !_session.IsLoaded)
        {
            return;
        }

        var date = _session.Date;
        if (!Dialogs.Confirm(Loc.F("Confirm_Delete", DateText.Long(date, Loc.Culture)), Loc.T("Confirm_DeleteTitle")))
        {
            return;
        }

        _autoSaveTimer.Stop();
        var outcome = await _session.DeleteAsync(allowPermanent: false);
        if (outcome.Status == DeleteStatus.RecycleFailed)
        {
            if (!Dialogs.Confirm(Loc.T("Delete_RecycleFailed")))
            {
                if (_session.IsDirty)
                {
                    Restart(_autoSaveTimer);
                }

                return;
            }

            outcome = await _session.DeleteAsync(allowPermanent: true);
        }

        if (outcome.Status == DeleteStatus.Failed)
        {
            Dialogs.Error(Loc.F("Delete_Failed", Describe(outcome.Error)));
            if (_session.IsDirty)
            {
                Restart(_autoSaveTimer);
            }

            return;
        }

        _search.Invalidate(_store.GetPath(date));
        UpdateEntryPresence(date, exists: false);
        if (date != _dayWatcher.Today)
        {
            await OpenEntryAsync(_dayWatcher.Today, force: true);
        }
        else
        {
            await OpenEntryAsync(date, force: true);
        }

        if (IsSearchActive)
        {
            await RunSearchAsync();
        }
    }

    // ------------------------------------------------------------------ Depolama

    private async Task ChangeFolderAsync()
    {
        var picked = Dialogs.PickFolder(Loc.T("Folder_Pick"), _store.RootFolder);
        if (picked is null)
        {
            return;
        }

        var newRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(picked));
        if (string.Equals(newRoot, _store.RootFolder, StringComparison.OrdinalIgnoreCase))
        {
            Dialogs.Info(Loc.T("Folder_Same"));
            return;
        }

        if (ArchiveService.IsSameOrNested(newRoot, _store.RootFolder))
        {
            Dialogs.Error(Loc.T("Folder_Nested"));
            return;
        }

        var choice = Dialogs.AskYesNoCancel(Loc.T("Folder_MoveQuestion"));
        if (choice == MessageBoxResult.Cancel)
        {
            return;
        }

        if (!await FlushAsync())
        {
            Dialogs.Error(Loc.T("Error_SwitchBlocked"));
            return;
        }

        var newStore = new JournalStore(newRoot);
        try
        {
            await Task.Run(newStore.EnsureWritable);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            Dialogs.Error(Loc.F("Folder_NotWritable", newRoot + "\n\n" + Describe(ex)));
            return;
        }

        string? report = null;
        if (choice == MessageBoxResult.Yes)
        {
            try
            {
                var oldStore = _store;
                var result = await Task.Run(() => ArchiveService.MoveAll(oldStore, newStore));
                report = FormatReport("Report_Move", result);
            }
            catch (Exception ex) when (IsFileError(ex) || ex is InvalidOperationException)
            {
                Dialogs.Error(Loc.F("Report_Failed", Describe(ex)));
                return;
            }
        }

        var current = CurrentDate;
        UseStore(newStore);
        _settings.JournalFolder = newRoot;
        SaveSettingsNow();
        await ReloadEntriesAsync();
        await OpenEntryAsync(current, force: true);
        IsSettingsOpen = true;
        Dialogs.Info(Loc.F("Folder_Changed", newRoot) + (report is null ? string.Empty : "\n\n" + report));
    }

    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(_store.RootFolder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_store.RootFolder}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (IsFileError(ex) || ex is Win32Exception)
        {
            Dialogs.Error(Loc.F("Folder_OpenFailed", Describe(ex)));
        }
    }

    private async Task ExportAllAsync()
    {
        if (!await FlushAsync())
        {
            Dialogs.Error(Loc.T("Error_SwitchBlocked"));
            return;
        }

        if (_entries.Count == 0)
        {
            Dialogs.Info(Loc.T("ExportAll_None"));
            return;
        }

        var name = $"{Loc.T("ExportAll_FileName")}-{DateTime.Now:yyyy-MM-dd}.txt";
        var path = Dialogs.SaveFile(name, Loc.T("Filter_Text"));
        if (path is null)
        {
            return;
        }

        var culture = Loc.Culture;
        try
        {
            var store = _store;
            var count = await Task.Run(() => ArchiveService.ExportAllToSingleFile(store, path, d => DateText.Long(d, culture)));
            Dialogs.Info(Loc.F("ExportAll_Done", count.ToString("N0", culture), path));
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            Dialogs.Error(Loc.F("Export_Failed", Describe(ex)));
        }
    }

    private async Task ImportAsync()
    {
        var folder = Dialogs.PickFolder(Loc.T("Import_Pick"));
        if (folder is null)
        {
            return;
        }

        if (!await FlushAsync())
        {
            Dialogs.Error(Loc.T("Error_SwitchBlocked"));
            return;
        }

        TransferReport result;
        try
        {
            var store = _store;
            result = await Task.Run(() => ArchiveService.Import(folder, store));
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            Dialogs.Error(Loc.F("Report_Failed", Describe(ex)));
            return;
        }

        if (result.Copied + result.AlreadyPresent + result.Conflicts.Count + result.Failures.Count == 0)
        {
            Dialogs.Info(Loc.T("Import_None"));
            return;
        }

        _search.Clear();
        await ReloadEntriesAsync();
        if (!_session.IsDirty)
        {
            await OpenEntryAsync(CurrentDate, force: true);
            IsSettingsOpen = true;
        }

        Dialogs.Info(FormatReport("Report_Import", result));
    }

    private async Task BackupAsync()
    {
        if (!await FlushAsync())
        {
            Dialogs.Error(Loc.T("Error_SwitchBlocked"));
            return;
        }

        if (_entries.Count == 0)
        {
            Dialogs.Info(Loc.T("ExportAll_None"));
            return;
        }

        var name = $"{Loc.T("Backup_FileName")}-{DateTime.Now:yyyy-MM-dd}.zip";
        var path = Dialogs.SaveFile(name, Loc.T("Filter_Zip"));
        if (path is null)
        {
            return;
        }

        try
        {
            var store = _store;
            var count = await Task.Run(() => ArchiveService.CreateZipBackup(store, path));
            Dialogs.Info(Loc.F("Backup_Done", count.ToString("N0", Loc.Culture), path));
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            Dialogs.Error(Loc.F("Export_Failed", Describe(ex)));
        }
    }

    private static string FormatReport(string key, TransferReport report)
    {
        var text = Loc.F(key, report.Copied, report.AlreadyPresent);
        if (report.Conflicts.Count > 0)
        {
            text += Loc.F("Report_Conflicts", report.Conflicts.Count, ListPaths(report.Conflicts));
        }

        if (report.Failures.Count > 0)
        {
            text += Loc.F("Report_Failures", report.Failures.Count, ListPaths(report.Failures));
        }

        return text;
    }

    private static string ListPaths(IReadOnlyList<string> paths)
    {
        var shown = paths.Take(10).Select(p => "• " + p);
        return string.Join("\n", shown) + (paths.Count > 10 ? $"\n… (+{paths.Count - 10})" : string.Empty);
    }

    // ------------------------------------------------------------------ Güncelleme denetimi

    /// <summary>
    /// GitHub'daki son sürümü denetler. Otomatik denetimde yalnızca yeni sürüm varsa (ve atlanmadıysa) bildirim çubuğu gösterilir,
    /// hatalar sessizce geçilir. Kullanıcı "Şimdi denetle" dediğinde her sonuç bir pencereyle bildirilir.
    /// </summary>
    private async Task CheckForUpdatesAsync(bool userInitiated)
    {
        if (_isCheckingUpdate || (!userInitiated && !_settings.CheckForUpdates))
        {
            return;
        }

        _isCheckingUpdate = true;
        CommandManager.InvalidateRequerySuggested();
        UpdateCheckResult result;
        try
        {
            using var service = new UpdateService();
            result = await service.CheckAsync(UpdateService.ParseCurrent(AppInfo.Version));
        }
        finally
        {
            _isCheckingUpdate = false;
            CommandManager.InvalidateRequerySuggested();
        }

        if (result.Status != UpdateCheckStatus.Failed)
        {
            _settings.LastUpdateCheckUtc = DateTime.UtcNow;
            ScheduleSettingsSave();
            Settings.RefreshUpdateInfo();
        }

        var current = AppInfo.Version;
        if (result.Status == UpdateCheckStatus.UpdateAvailable
            && _settings.AutoInstallUpdates
            && result.Update!.InstallerUrl is not null
            && (userInitiated || !string.Equals(_settings.SkippedUpdateVersion, UpdateService.Display(result.Update.Version), StringComparison.Ordinal)))
        {
            await InstallUpdateAsync(result.Update);
            return;
        }

        switch (result.Status)
        {
            case UpdateCheckStatus.UpdateAvailable when userInitiated:
                AvailableUpdate = null;
                if (Dialogs.AskYesNo(Loc.F("Update_AskOpen", UpdateService.Display(result.Update!.Version), current)))
                {
                    OpenExternal(result.Update.PageUrl);
                }

                break;
            case UpdateCheckStatus.UpdateAvailable:
                if (!string.Equals(_settings.SkippedUpdateVersion, UpdateService.Display(result.Update!.Version), StringComparison.Ordinal))
                {
                    AvailableUpdate = result.Update;
                }

                break;
            case UpdateCheckStatus.UpToDate when userInitiated:
                Dialogs.Info(Loc.F("Update_UpToDate", current));
                break;
            case UpdateCheckStatus.Failed when userInitiated:
                Dialogs.Error(Loc.F("Update_Failed", result.Error ?? string.Empty));
                break;
        }
    }

    /// <summary>
    /// Otomatik kurulum: kurulum dosyasını indirip SHA-256 özetini doğrular, günlüğü kaydeder, kurulumu sessiz başlatır
    /// (Windows yönetici onayı ister) ve uygulamayı kapatır; kurulum bitince uygulamayı yeniden açar. Bir adım olmazsa
    /// her zamanki bildirim kalır (indirme sayfası düğmesiyle), hiçbir şey kapanmaz.
    /// </summary>
    private async Task InstallUpdateAsync(UpdateInfo update)
    {
        if (_isInstallingUpdate)
        {
            return;
        }

        IsInstallingUpdate = true;
        AvailableUpdate = update;
        var started = false;
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
                AppEdition.Id,
                "Guncelleme");
            ClearOldInstallers(folder);
            string? path;
            using (var service = new UpdateService())
            {
                path = await service.DownloadInstallerAsync(update, folder);
            }

            if (path is null || !await FlushAsync())
            {
                return;
            }

            SaveSettingsNow();
            try
            {
                // runas: onay penceresi burada çıkar; reddedilirse uygulama açık kalır.
                Process.Start(new ProcessStartInfo(path, UpdateService.InstallerArguments) { UseShellExecute = true, Verb = "runas" });
                started = true;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                Debug.WriteLine("Kurulum başlatılamadı: " + ex.Message);
            }
        }
        finally
        {
            if (!started)
            {
                IsInstallingUpdate = false;
            }
        }

        if (started)
        {
            UpdateInstallStarted?.Invoke(this, EventArgs.Empty);
        }
    }

    private static void ClearOldInstallers(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                foreach (var file in Directory.EnumerateFiles(folder, "GunlukArsiv-Setup-*.exe"))
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception ex) when (IsFileError(ex))
        {
        }
    }

    private static void OpenExternal(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Dialogs.Error(Loc.F("Error_Unexpected", ex.Message));
        }
    }

    // ------------------------------------------------------------------ Yardımcılar

    private void UpdateStats()
    {
        _statsTimer.Stop();
        _wordCount = TextStats.CountWords(_text);
        _charCount = TextStats.CountCharacters(_text);
        OnPropertyChanged(nameof(WordCountText));
        OnPropertyChanged(nameof(CharCountText));
    }

    private static string? TryWriteRecoveryCopy(DateOnly date, string text)
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
                AppEdition.Id,
                "Kurtarma");
            var path = Path.Combine(folder, $"{date:yyyy-MM-dd}_kurtarma_{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            TextFile.WriteAllTextAtomic(path, text);
            return path;
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            return null;
        }
    }

    internal static bool IsFileError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentException or NotSupportedException;

    /// <summary>Hata için kullanıcıya anlaşılır bir açıklama üretir.</summary>
    internal static string Describe(Exception? ex)
    {
        const int DiskFull = unchecked((int)0x80070070);
        const int HandleDiskFull = unchecked((int)0x80070027);
        return ex switch
        {
            null => string.Empty,
            UnauthorizedAccessException => Loc.T("Error_AccessDenied") + "\n" + ex.Message,
            DirectoryNotFoundException or DriveNotFoundException => Loc.T("Error_PathMissing") + "\n" + ex.Message,
            IOException io when io.HResult is DiskFull or HandleDiskFull => Loc.T("Error_DiskFull"),
            _ => ex.Message,
        };
    }

    private DispatcherTimer CreateTimer(int milliseconds, Action tick, bool autoStop = true)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) =>
        {
            if (autoStop)
            {
                timer.Stop();
            }

            tick();
        };
        return timer;
    }

    private static void Restart(DispatcherTimer timer)
    {
        timer.Stop();
        timer.Start();
    }
}
