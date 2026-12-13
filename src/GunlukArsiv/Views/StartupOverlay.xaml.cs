using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Path = System.Windows.Shapes.Path;
using System.Windows.Threading;
using GunlukArsiv.Helpers;
using GunlukArsiv.Services;

namespace GunlukArsiv.Views;

/// <summary>
/// Açılış animasyonu: orijinal logotype harf harf daktiloyla yazılır, kitap çizgisi soldan sağa çizilir, ayraç yerine
/// oturur ve katman solarak ana arayüzü gösterir. Ana pencerenin içinde durur (ayrı pencere yok). Bütün hareket tek bir
/// Storyboard'dadır; geometriler hiçbir karede yeniden hesaplanmaz. Bitince kendini görsel ağaçtan kaldırır.
/// </summary>
public partial class StartupOverlay : UserControl
{
    private Storyboard? _story;
    private DispatcherTimer? _soundTimer;
    private bool _finished;

    public StartupOverlay()
    {
        InitializeComponent();
    }

    /// <summary>Animasyon bitti veya atlandı; katman kaldırıldı.</summary>
    public event EventHandler? Finished;

    public bool IsPlaying { get; private set; }

    /// <summary>Ses çalma (testler değiştirir).</summary>
    internal Action<StartupSoundCue> PlayCue { get; set; } = cue =>
    {
        switch (cue)
        {
            case StartupSoundCue.Key: StartupSound.PlayKey(); break;
            case StartupSoundCue.Sweep: StartupSound.PlaySweep(); break;
            default: StartupSound.PlaySettle(); break;
        }
    };

    internal IReadOnlyList<Path> Letters =>
        [Letter01, Letter02, Letter03, Letter04, Letter05, Letter06, Letter07, Letter08, Letter09, Letter10, Letter11];

    /// <summary>
    /// Açılış animasyonu her zaman tam oynar; istemeyen ayarlardan kapatır. Windows'un "Animasyon efektleri" ayarına
    /// bakılmaz: birçok bilgisayarda performans için kapalı gelir ve daktilo animasyonu hiç görünmüyordu.
    /// Testler için GUNLUKARSIV_STARTUP_MOTION=reduced kısa solmayı seçer.
    /// </summary>
    public static bool PrefersReducedMotion() =>
        Environment.GetEnvironmentVariable("GUNLUKARSIV_STARTUP_MOTION") == "reduced";

    public void Play(bool reducedMotion, bool sound)
    {
        if (IsPlaying || _finished)
        {
            return;
        }

        IsPlaying = true;
        try
        {
            if (sound)
            {
                StartupSound.Prepare(); // sesler ilk vuruşta üretilip gecikmesin
            }

            _story = reducedMotion ? BuildReduced() : BuildFull();
            _story.Completed += (_, _) => Finish();
            _story.Begin(this, isControllable: true);
            if (sound) // hareket azaltma yalnızca görüntüyü sadeleştirir; ses tercihi ayrıdır
            {
                StartSounds(reducedMotion);
            }
        }
        catch (Exception ex)
        {
            // Animasyon çalışamazsa uygulama normal açılır.
            Debug.WriteLine(ex);
            Finish();
        }
    }

    /// <summary>Esc veya bir tuşla atlama: logotype tamamlanır ve katman hızlıca solar.</summary>
    public void Skip()
    {
        if (!IsPlaying || _finished)
        {
            return;
        }

        var opacity = Opacity;
        StopSounds();
        _story?.Remove(this);
        _story = null;
        ShowCompleteLogo();
        LogoBox.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(90))); // logo arayüzün üstünde kalmasın
        var fade = new DoubleAnimation(opacity, 0, StartupTimeline.SkipFade) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        fade.Completed += (_, _) => Finish();
        BeginAnimation(OpacityProperty, fade);
    }

    private Storyboard BuildFull()
    {
        var story = new Storyboard();
        var letters = Letters;
        var times = StartupTimeline.LetterTimes;
        var bounds = letters.Select(l => l.Data.Bounds).ToList();
        var width = TypingCursor.Width;

        // İmleç her harfin hemen önünde, harfler arasındaki boşluğun ortasında durur.
        double CursorX(int next) => next == 0
            ? bounds[0].Left - width - 8
            : next >= bounds.Count
                ? bounds[^1].Right + 8
                : ((bounds[next - 1].Right + bounds[next].Left) / 2) - (width / 2);

        var cursorShift = new TranslateTransform(CursorX(0), 0);
        TypingCursor.RenderTransform = cursorShift;
        var move = new DoubleAnimationUsingKeyFrames();
        move.KeyFrames.Add(new DiscreteDoubleKeyFrame(CursorX(0), KeyTime.FromTimeSpan(TimeSpan.Zero)));
        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        for (var i = 0; i < letters.Count; i++)
        {
            move.KeyFrames.Add(new DiscreteDoubleKeyFrame(CursorX(i), KeyTime.FromTimeSpan(times[i])));
            move.KeyFrames.Add(new EasingDoubleKeyFrame(CursorX(i + 1), KeyTime.FromTimeSpan(times[i] + StartupTimeline.CursorStep), easeOut));

            // Harf daktilo vuruşu gibi bir anda belirir (çok kısa yumuşatma, titreme olmasın diye).
            var strike = new DoubleAnimationUsingKeyFrames();
            strike.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(times[i])));
            strike.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(times[i] + TimeSpan.FromMilliseconds(35))));
            Add(story, strike, letters[i], "Opacity");
        }

        Add(story, move, TypingCursor, "(UIElement.RenderTransform).(TranslateTransform.X)");

        var typedEnd = times[^1] + StartupTimeline.CursorStep;
        var cursorOpacity = new DoubleAnimationUsingKeyFrames();
        cursorOpacity.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        cursorOpacity.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(StartupTimeline.CursorAppear)));
        cursorOpacity.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(typedEnd)));
        cursorOpacity.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(typedEnd + StartupTimeline.CursorFade), new SineEase { EasingMode = EasingMode.EaseInOut }));
        Add(story, cursorOpacity, TypingCursor, "Opacity");

        // Kitap çizgisi: geometrisine dokunmadan, soldan sağa açılan bir dikdörtgen klip ile çizilir.
        var book = Book.Data.Bounds;
        var from = new Rect(book.Left - 2, book.Top - 4, 0, book.Height + 8);
        var to = new Rect(book.Left - 2, book.Top - 4, book.Width + 4, book.Height + 8);
        Book.Clip = new RectangleGeometry(from);
        Book.Opacity = 1;
        Add(story, new RectAnimation(from, to, StartupTimeline.BookDuration)
        {
            BeginTime = StartupTimeline.BookStart,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        }, Book, "(UIElement.Clip).(RectangleGeometry.Rect)");

        // Ayraç: yukarıdan kısa bir kaymayla yerine oturur (sekme yok).
        Bookmark.RenderTransform = new TranslateTransform(0, -34);
        var settle = new CubicEase { EasingMode = EasingMode.EaseOut };
        Add(story, new DoubleAnimation(0, 1, StartupTimeline.BookmarkDuration) { BeginTime = StartupTimeline.BookmarkStart, EasingFunction = settle }, Bookmark, "Opacity");
        Add(story, new DoubleAnimation(-34, 0, StartupTimeline.BookmarkDuration) { BeginTime = StartupTimeline.BookmarkStart, EasingFunction = settle }, Bookmark, "(UIElement.RenderTransform).(TranslateTransform.Y)");

        AddFadeOut(story, StartupTimeline.FadeStart);
        return story;
    }

    /// <summary>Hareket azaltma: tamamlanmış logotype ilk karede tam görünür, kısa süre durur ve sakince kaybolur.</summary>
    private Storyboard BuildReduced()
    {
        ShowCompleteLogo();
        var story = new Storyboard();
        AddFadeOut(story, StartupTimeline.ReducedHoldEnd);
        return story;
    }

    /// <summary>Önce logo, ardından arka plan solar: arayüz görünmeye başladığında logo çoktan gitmiştir.</summary>
    private void AddFadeOut(Storyboard story, TimeSpan begin)
    {
        Add(story, new DoubleAnimation(1, 0, StartupTimeline.LogoFadeOut)
        {
            BeginTime = begin,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        }, LogoBox, "Opacity");
        Add(story, new DoubleAnimation(1, 0, StartupTimeline.FadeDuration)
        {
            BeginTime = begin + StartupTimeline.BackgroundFadeDelay,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
        }, this, "Opacity");
    }

    private static void Add(Storyboard story, Timeline animation, DependencyObject target, string path)
    {
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, new PropertyPath(path));
        story.Children.Add(animation);
    }

    private void ShowCompleteLogo()
    {
        foreach (var letter in Letters)
        {
            letter.BeginAnimation(OpacityProperty, null);
            letter.Opacity = 1;
        }

        TypingCursor.BeginAnimation(OpacityProperty, null);
        Bookmark.BeginAnimation(OpacityProperty, null);
        LogoBox.BeginAnimation(OpacityProperty, null);
        LogoBox.Opacity = 1;
        Book.Clip = null;
        Book.Opacity = 1;
        Bookmark.RenderTransform = new TranslateTransform();
        Bookmark.Opacity = 1;
        TypingCursor.Opacity = 0;
    }

    private void StartSounds(bool reducedMotion)
    {
        var events = StartupTimeline.SoundCues(reducedMotion);
        var clock = Stopwatch.StartNew();
        var next = 0;
        _soundTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(8) };
        _soundTimer.Tick += (_, _) =>
        {
            while (next < events.Count && clock.Elapsed >= events[next].Item1)
            {
                PlayCue(events[next++].Cue);
            }

            if (next >= events.Count)
            {
                StopSounds();
            }
        };
        _soundTimer.Start();
    }

    private void StopSounds()
    {
        _soundTimer?.Stop();
        _soundTimer = null;
    }

    private void Finish()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        IsPlaying = false;
        StopSounds();
        _story?.Remove(this);
        _story = null;
        BeginAnimation(OpacityProperty, null);
        Visibility = Visibility.Collapsed;
        (Parent as Panel)?.Children.Remove(this);
        Finished?.Invoke(this, EventArgs.Empty);
    }
}
