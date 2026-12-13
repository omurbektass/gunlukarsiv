using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GunlukArsiv.Helpers;
using GunlukArsiv.Models;
using GunlukArsiv.Services;
using GunlukArsiv.ViewModels;

namespace GunlukArsiv.Views;

/// <summary>
/// Yalnızca görünüme özgü davranışlar: animasyonlar, odak yönetimi, tam ekran odak modu ve pencere konumu.
/// İş mantığı <see cref="MainViewModel"/> içindedir.
/// </summary>
public partial class MainWindow : Window
{
    private const double SidebarWidth = 284;
    private const double EditorWidth = 780;
    private const double FocusEditorWidth = 980;
    private const double WideEditorWidth = 900;

    private readonly MainViewModel _viewModel;
    private readonly AppSettings _settings;
    private WindowState _stateBeforeFocus;
    private bool _closingConfirmed;
    private readonly TypewriterModeTracker _typewriter = new();
    private readonly DispatcherTimer _typewriterTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private TypewriterPresenter? _typewriterPresenter;
    private bool _typewriterFollowPending;
    private bool _typewriterExitImmediately;

    public MainWindow(MainViewModel viewModel, AppSettings settings)
    {
        InitializeComponent();
        Title = AppEdition.WindowTitle;
        if (AppEdition.IsTest)
        {
            TestEditionBadge.Visibility = Visibility.Visible;
        }
        _viewModel = viewModel;
        _settings = settings;
        DataContext = viewModel;

        RestoreWindowBounds(settings);
        SidebarHost.Width = viewModel.IsSidebarVisible ? SidebarWidth : 0;
        UpdateEditorWidth();

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.EntryLoaded += (_, _) => OnEntryLoaded();
        viewModel.SearchFocusRequested += (_, _) => FocusSearchBox();
        viewModel.UpdateInstallStarted += (_, _) => Close(); // kayıt kapanışta yapılır; kurulum dosyaları değiştirebilsin
        viewModel.LicenseRequested += (_, _) => ShowLicense();

        SourceInitialized += (_, _) => ThemeService.ApplyTitleBar(this);
        HideUntilFirstFrame();
        Closing += OnClosing;
        Closed += (_, _) => _viewModel.Shutdown();
        KeyDown += OnWindowKeyDown;
        SetupTypewriter(viewModel);
        SetupStartupAnimation(settings);
        SetupTypingSounds(viewModel.Settings, settings);
    }

    /// <summary>
    /// Günlük yazarken yazma sesleri. Yalnızca yazı alanına (ve ayarlardaki deneme alanına) gelen gerçek klavye girişi ses
    /// çıkarır (yapıştırma, kısayollar, program değişiklikleri sessiz). Profil, varyasyon ve düzey her tuşta ayarlardan
    /// okunur: değişiklikler anında duyulur. Basılı tutulan tuşun tekrarları biraz daha kısık çalar.
    /// </summary>
    private void SetupTypingSounds(SettingsViewModel settingsView, AppSettings settings)
    {
        var player = TypingSoundPlayer.Shared;
        var trace = Environment.GetEnvironmentVariable("GUNLUKARSIV_SOUND_TRACE"); // yalnızca gerçek klavye testleri için
        settingsView.PlaySound = kind => player.Play(kind, settings.TypewriterSoundVolume, settings.TypewriterSoundProfile, settings.TypewriterSoundVariation);

        void Play(TypingSoundKind kind, bool repeat)
        {
            kind = TypingSoundRules.Allowed(kind, settings);
            if (kind != TypingSoundKind.None)
            {
                player.Play(kind, settings.TypewriterSoundVolume, settings.TypewriterSoundProfile, settings.TypewriterSoundVariation, repeat);
                if (trace is not null)
                {
                    System.IO.File.AppendAllText(trace, $"{kind}{(repeat ? "+" : "")}\t{settings.TypewriterSoundProfile}{Environment.NewLine}");
                }
            }
        }

        void Attach(System.Windows.Controls.TextBox box)
        {
            var repeat = false;
            box.PreviewKeyDown += (_, e) =>
            {
                repeat = e.IsRepeat; // ardından gelen yazı girişi de aynı tuşa aittir
                if (!e.Handled)
                {
                    var key = e.Key == Key.System ? e.SystemKey : e.Key;
                    Play(TypingSoundRules.ForKey(key, Keyboard.Modifiers, box.IsReadOnly, box.CaretIndex, box.SelectionLength, box.Text.Length), repeat);
                }
            };
            box.PreviewTextInput += (_, e) =>
            {
                if (!e.Handled)
                {
                    Play(TypingSoundRules.ForText(e.Text, box.IsReadOnly), repeat);
                }
            };
        }

        Attach(Editor);
        Attach(SettingsPanel.SoundTestBox);

        // Açıkken ilk tuşta gecikme olmasın: aygıt arka planda hazırlanır; kapatılınca bırakılır.
        void Prepare()
        {
            if (settings.TypewriterSound)
            {
                _ = player.OpenAsync();
            }
            else
            {
                player.Close();
            }
        }

        settingsView.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SettingsViewModel.TypewriterSound))
            {
                Prepare();
            }
        };
        Loaded += (_, _) => Prepare();
        Closed += (_, _) => player.Close();
    }

    /// <summary>
    /// Açılış animasyonu ana pencerenin içinde oynar: tema pencereden önce yüklendiği için ilk kare doğru temadadır,
    /// bugünün günlüğü bu sırada arka planda açılır. Esc atlar; başka bir tuş animasyonu bitirip yazı alanına gider.
    /// </summary>
    private void SetupStartupAnimation(AppSettings settings)
    {
        if (!settings.StartupAnimation)
        {
            ((System.Windows.Controls.Panel)Intro.Parent).Children.Remove(Intro);
            return;
        }

        Intro.Visibility = Visibility.Visible;
        ContentRendered += OnFirstRender;
        PreviewKeyDown += OnIntroKeyDown;
        PreviewMouseDown += OnIntroMouseDown;
        PreviewTextInput += OnIntroTextInput; // IME ve doğrudan karakter girişi tuş olayı üretmeyebilir
        Intro.Finished += (_, _) =>
        {
            PreviewKeyDown -= OnIntroKeyDown;
            PreviewMouseDown -= OnIntroMouseDown;
            PreviewTextInput -= OnIntroTextInput;
            if (IsActive && Keyboard.FocusedElement is null)
            {
                FocusEditor();
            }
        };

        void OnFirstRender(object? sender, EventArgs e)
        {
            ContentRendered -= OnFirstRender;
            if (Environment.GetEnvironmentVariable("GUNLUKARSIV_SOUND_TRACE") is { } trace) // yalnızca testler
            {
                var play = Intro.PlayCue;
                Intro.PlayCue = cue =>
                {
                    play(cue);
                    System.IO.File.AppendAllText(trace, $"Startup{cue}\t-{Environment.NewLine}");
                };
            }

            Intro.Play(StartupOverlay.PrefersReducedMotion(), settings.StartupAnimationSound);
        }
    }

    /// <summary>
    /// WPF ilk karesini çizmeden önce pencere içi bir an beyaz görünür (koyu temada belirgin bir parlama). Pencere ilk kare
    /// çizilene kadar gizli tutulur, sonra tek seferde, doğru temada belirir. Bir sorun olursa en geç 3 sn sonra gösterilir.
    /// </summary>
    private void HideUntilFirstFrame()
    {
        var handle = IntPtr.Zero;
        DispatcherTimer? fallback = null;
        void Reveal()
        {
            fallback?.Stop();
            ContentRendered -= OnRendered;
            NativeMethods.SetCloak(handle, false);
        }

        void OnRendered(object? sender, EventArgs e) => Reveal();

        SourceInitialized += (_, _) =>
        {
            handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            NativeMethods.SetCloak(handle, true);
            fallback = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            fallback.Tick += (_, _) => Reveal();
            fallback.Start();
        };
        ContentRendered += OnRendered;
    }

    private void OnIntroKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Intro.Skip();
            e.Handled = true;
        }
        else if (e.Key is not (Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.System))
        {
            Intro.Skip(); // tuş yazı alanına geçer: kullanıcı beklemeden yazmaya başlayabilir
        }
    }

    private void OnIntroTextInput(object sender, TextCompositionEventArgs e) => Intro.Skip();

    private void OnIntroMouseDown(object sender, MouseButtonEventArgs e)
    {
        Intro.Skip();
        e.Handled = true; // görünmeyen arayüze yanlışlıkla tıklanmasın
    }

    private void SetupTypewriter(MainViewModel viewModel)
    {
        // Odak modunda olunmasa bile yazarken menüler gizlenir; büyütülmüş yazı pencerenin tamamını kullanır.
        _typewriterPresenter = new TypewriterPresenter(
            Editor, (FrameworkElement)Content, [SidebarHost, TopBar, BannerArea, EditorHeader, StatusBar])
        {
            Hint = TypewriterHint,
        };
        ThemeService.Changed += (_, _) => viewModel.Settings.RefreshThemeState();
        TypewriterQuickToggle.Click += (_, _) => Editor.Focus(); // tıkladıktan sonra yazmaya devam edilebilsin
        ThemeQuickToggle.Click += (_, _) => Editor.Focus();
        ApplyTypewriterSettings();
        viewModel.Settings.TypewriterSettingsChanged += (_, _) => ApplyTypewriterSettings();

        _typewriter.Entered += (_, _) =>
        {
            _typewriterPresenter.Enter();
            _typewriterTimer.Start();
        };
        _typewriter.Exited += (_, _) =>
        {
            _typewriterTimer.Stop();
            _typewriterPresenter.Exit(_typewriterExitImmediately);
            _typewriterExitImmediately = false;
        };
        _typewriterTimer.Tick += (_, _) => _typewriter.Tick(DateTime.Now);

        // Yalnızca kullanıcının yazması başlatır; gün değişimi gibi programatik metin değişimleri başlatmaz.
        Editor.PreviewTextInput += (_, e) =>
        {
            if (!string.IsNullOrEmpty(e.Text))
            {
                NotifyTyping();
            }
        };
        Editor.PreviewKeyDown += (_, e) =>
        {
            if (TypewriterModeTracker.IsTypingKey(e.Key, Keyboard.Modifiers, Editor.Text.Length))
            {
                NotifyTyping();
            }
            else if (TypewriterModeTracker.IsNavigationKey(e.Key))
            {
                _typewriter.NotifyNavigation(DateTime.Now); // gezinirken mod kapanmasın
            }
        };
        DataObject.AddPastingHandler(Editor, (_, _) => NotifyTyping());
        Editor.TextChanged += (_, _) =>
        {
            _typewriter.NotifyTextLength(Editor.Text.Length); // bütün yazı silinince normale dön
            ScheduleTypewriterFollow();
        };
        Editor.SelectionChanged += (_, _) => ScheduleTypewriterFollow();
        EditorViewport.SizeChanged += (_, _) => ScheduleTypewriterFollow();

        // Esc, tıklama ve tekerlek görünümü hemen normale döndürür.
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _typewriter.IsActive)
            {
                _typewriter.Cancel();
                e.Handled = true;
            }
        };
        PreviewMouseDown += (_, _) => CancelTypewriterImmediately();
        PreviewMouseWheel += (_, _) => CancelTypewriterImmediately();
        viewModel.SearchFocusRequested += (_, _) => _typewriter.Cancel();
    }

    /// <summary>Fare etkileşiminde animasyonsuz çıkış: tıklama/sürükleme hareket eden metne denk gelmesin.</summary>
    private void CancelTypewriterImmediately()
    {
        if (_typewriter.IsActive)
        {
            _typewriterExitImmediately = true;
            _typewriter.Cancel();
        }
    }

    private void ApplyTypewriterSettings()
    {
        _typewriter.IdleTimeout = TimeSpan.FromSeconds(_settings.TypewriterIdleSeconds);
        _typewriter.Enabled = _settings.TypewriterMode;
    }

    private void NotifyTyping()
    {
        if (!Editor.IsReadOnly)
        {
            _typewriter.NotifyTyping(DateTime.Now);
        }
    }

    /// <summary>Yerleşim güncellendikten sonra imlecin yeni konumunu ölçmek için kamerayı bir kez izletir.</summary>
    private void ScheduleTypewriterFollow()
    {
        if (!_typewriter.IsActive || _typewriterFollowPending)
        {
            return;
        }

        _typewriterFollowPending = true;
        Dispatcher.BeginInvoke(() =>
        {
            _typewriterFollowPending = false;
            _typewriterPresenter?.Follow();
        }, DispatcherPriority.Loaded);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.IsSidebarVisible):
                AnimateSidebar(_viewModel.IsSidebarVisible);
                UpdateEditorWidth();
                break;
            case nameof(MainViewModel.IsFocusMode):
                ApplyFocusMode(_viewModel.IsFocusMode);
                ScheduleTypewriterFollow();
                break;
            case nameof(MainViewModel.IsSettingsOpen):
                if (_viewModel.IsSettingsOpen)
                {
                    _typewriter.Cancel();
                    FadeIn(SettingsPanel, 0.0);
                }
                else
                {
                    Dispatcher.BeginInvoke(FocusEditor, System.Windows.Threading.DispatcherPriority.Input);
                }

                break;
            case nameof(MainViewModel.IsNewDayBannerVisible):
                if (_viewModel.IsNewDayBannerVisible)
                {
                    FadeIn(NewDayBanner, 0.0);
                }

                break;
        }
    }

    private void AnimateSidebar(bool open)
    {
        var animation = new DoubleAnimation(open ? SidebarWidth : 0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        SidebarHost.BeginAnimation(WidthProperty, animation);
    }

    private void ApplyFocusMode(bool focus)
    {
        UpdateEditorWidth();
        if (focus)
        {
            _stateBeforeFocus = WindowState;
            WindowStyle = WindowStyle.None;
            if (WindowState == WindowState.Maximized)
            {
                // Görev çubuğunu da kaplaması için yeniden büyütülür.
                WindowState = WindowState.Normal;
            }

            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            WindowState = _stateBeforeFocus == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;
            ThemeService.ApplyTitleBar(this);
        }

        FocusEditor();
    }

    /// <summary>Kenar menüsü kapanınca veya odak modunda yazı sütunu genişler (okunabilirlik için sınırlı kalır).</summary>
    private void UpdateEditorWidth() =>
        EditorColumn.MaxWidth = _viewModel.IsFocusMode ? FocusEditorWidth : _viewModel.IsSidebarVisible ? EditorWidth : WideEditorWidth;

    private void OnEntryLoaded()
    {
        _typewriter.Cancel();
        // Başka bir günlüğe geçildiğinde geri alma geçmişi önceki günlüğün metnini içermemeli.
        Editor.IsUndoEnabled = false;
        Editor.IsUndoEnabled = true;
        Editor.CaretIndex = Editor.Text.Length;
        Editor.ScrollToEnd();
        FadeIn(EditorColumn, 0.4);
        if (!SearchBox.IsKeyboardFocusWithin)
        {
            Dispatcher.BeginInvoke(FocusEditor, System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    private void FocusEditor()
    {
        if (!_viewModel.IsSettingsOpen)
        {
            Editor.Focus();
            Keyboard.Focus(Editor);
        }
    }

    private void FocusSearchBox()
    {
        Dispatcher.BeginInvoke(() =>
        {
            SearchBox.Focus();
            Keyboard.Focus(SearchBox);
            SearchBox.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                _viewModel.SearchQuery = string.Empty;
            }
            else
            {
                FocusEditor();
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            // Klavyeyle listeye inilebilsin.
            var element = Keyboard.FocusedElement as UIElement;
            element?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _viewModel.IsSearchActive && _viewModel.SearchResults.Count > 0)
        {
            _viewModel.OpenEntryCommand.Execute(_viewModel.SearchResults[0].Date);
            e.Handled = true;
        }
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        // Odak yazı alanında değilken Ctrl+Z / Ctrl+Y yazı alanına uygulanır.
        if (e.Handled || Keyboard.Modifiers != ModifierKeys.Control || Editor.IsKeyboardFocusWithin || SearchBox.IsKeyboardFocusWithin)
        {
            return;
        }

        if (e.Key == Key.Z && Editor.CanUndo)
        {
            Editor.Undo();
            e.Handled = true;
        }
        else if (e.Key == Key.Y && Editor.CanRedo)
        {
            Editor.Redo();
            e.Handled = true;
        }
    }

    private static void FadeIn(UIElement element, double from)
    {
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(from, 1, TimeSpan.FromMilliseconds(160)));
    }

    private void ShowLicense()
    {
        var window = new TextViewerWindow(Loc.T("License_Title"), AppInfo.ReadLicenseText()) { Owner = this };
        window.ShowDialog();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_closingConfirmed)
        {
            return;
        }

        StoreBounds();
        if (!_viewModel.ConfirmClose())
        {
            e.Cancel = true;
            return;
        }

        _closingConfirmed = true;
    }

    private void RestoreWindowBounds(AppSettings settings)
    {
        Width = settings.WindowWidth;
        Height = settings.WindowHeight;
        if (settings.WindowLeft is double left && settings.WindowTop is double top
            && left + 100 < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth
            && top + 50 < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight
            && left + Width > SystemParameters.VirtualScreenLeft + 100
            && top >= SystemParameters.VirtualScreenTop - 10)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        if (settings.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private void StoreBounds()
    {
        var focus = _viewModel.IsFocusMode;
        var bounds = WindowState == WindowState.Normal && !focus ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        if (!bounds.IsEmpty && double.IsFinite(bounds.Width))
        {
            _settings.WindowLeft = bounds.Left;
            _settings.WindowTop = bounds.Top;
            _settings.WindowWidth = bounds.Width;
            _settings.WindowHeight = bounds.Height;
        }

        _settings.WindowMaximized = focus ? _stateBeforeFocus == WindowState.Maximized : WindowState == WindowState.Maximized;
    }
}
