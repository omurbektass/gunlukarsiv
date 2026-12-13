using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Path = System.Windows.Shapes.Path;
using System.Windows.Threading;
using GunlukArsiv.Helpers;
using GunlukArsiv.Views;

namespace GunlukArsiv.Tests;

/// <summary>Açılış animasyonu: logotype geometrisinin korunması ve gerçek WPF penceresinde zamanlama.</summary>
public class StartupOverlayTests
{
    private static string RepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(System.IO.Path.Combine(dir.FullName, "GunlukArsiv.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return System.IO.Path.Combine(dir!.FullName, relative);
    }

    [Fact]
    public void Geometry_IsIdenticalToBrandSvg()
    {
        var svg = File.ReadAllText(RepoFile("docs/brand/GunlukArsiv-Logotype-Final.svg"));
        var xaml = File.ReadAllText(RepoFile("src/GunlukArsiv/Views/StartupOverlay.xaml"));
        Assert.Contains("fill-rule=\"evenodd\"", svg);
        Assert.Contains("viewBox=\"200 170 1650 415\"", svg);
        Assert.Contains("<TranslateTransform X=\"-200\" Y=\"-170\" />", xaml);
        Assert.Contains("<Canvas Width=\"1650\" Height=\"415\">", xaml);

        var svgPaths = Regex.Matches(svg, "<path id=\"([^\"]+)\"(?: fill=\"[^\"]+\")? d=\"([^\"]+)\"/>")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        var xamlPaths = Regex.Matches(xaml, "<Path x:Name=\"([^\"]+)\"[^>]*?Data=\"F0 ([^\"]+)\"")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

        Assert.Equal(13, svgPaths.Count);
        Assert.Equal(13, xamlPaths.Count);
        for (var i = 1; i <= 11; i++)
        {
            Assert.Equal(svgPaths[$"letter-{i:00}"], xamlPaths[$"Letter{i:00}"]);
        }

        Assert.Equal(svgPaths["book"], xamlPaths["Book"]);
        Assert.Equal(svgPaths["bookmark"], xamlPaths["Bookmark"]);
    }

    private static void RunSta(Action<Grid, StartupOverlay> test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var root = new Grid();
            root.Children.Add(new TextBox());
            var overlay = new StartupOverlay();
            root.Children.Add(overlay);
            var window = new Window
            {
                Width = 900, Height = 600, Left = -10000, Top = -10000,
                ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None,
                Content = root,
            };
            try
            {
                window.Show();
                window.UpdateLayout();
                test(root, overlay);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                window.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    private static long PumpElapsed(System.Diagnostics.Stopwatch clock) => clock.ElapsedMilliseconds;

    /// <summary>Kare kare bekler (zamanlayıcıdan güvenilir); dönen değer gerçekte geçen süredir.</summary>
    private static long PumpUntil(System.Diagnostics.Stopwatch clock, int milliseconds)
    {
        var frame = new DispatcherFrame();
        void OnFrame(object? sender, EventArgs e)
        {
            if (clock.ElapsedMilliseconds >= milliseconds)
            {
                CompositionTarget.Rendering -= OnFrame;
                frame.Continue = false;
            }
        }

        CompositionTarget.Rendering += OnFrame;
        Dispatcher.PushFrame(frame);
        return clock.ElapsedMilliseconds;
    }

    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    [Fact]
    public void Play_TypesLettersInOrder_BuildsLogo_ThenRemovesItself()
    {
        RunSta((root, overlay) =>
        {
            var finished = 0;
            overlay.Finished += (_, _) => finished++;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            overlay.Play(reducedMotion: false, sound: false);

            // Zamanlayıcılar yük altında gecikebilir; kontroller gerçekte geçen süreye göre yapılır.
            var t = PumpUntil(clock, 700);
            var letters = overlay.Letters;
            Assert.Equal(11, letters.Count);
            for (var i = 0; i < letters.Count; i++)
            {
                var at = StartupTimeline.LetterTimes[i].TotalMilliseconds;
                if (at < t - 140)
                {
                    Assert.True(letters[i].Opacity > 0.99, $"{i + 1}. harf {t} ms'de görünmeliydi");
                }
                else if (at > PumpElapsed(clock) + 60)
                {
                    Assert.True(letters[i].Opacity < 0.01, $"{i + 1}. harf {t} ms'de henüz görünmemeliydi");
                }
            }

            Assert.True(t > 1150 || overlay.TypingCursor.Opacity > 0.99, "yazarken imleç görünür");
            Assert.True(PumpElapsed(clock) > 1650 || overlay.Bookmark.Opacity < 0.01, "ayraç kitaptan önce gelmez");

            var t2 = PumpUntil(clock, 2000); // logotype tamam
            if (t2 < 2250) // aşırı gecikmede katman çoktan kapanmış olabilir
            {
                Assert.All(letters, l => Assert.True(l.Opacity > 0.99));
                Assert.True(overlay.TypingCursor.Opacity < 0.01, "imleç kayboldu");
                Assert.True(overlay.Bookmark.Opacity > 0.99);
                Assert.Equal(0, ((TranslateTransform)overlay.Bookmark.RenderTransform).Y, 3);
                var clip = (RectangleGeometry)overlay.Book.Clip;
                Assert.True(clip.Rect.Right >= overlay.Book.Data.Bounds.Right, "kitap tamamen çizildi");
                Assert.All(letters, l => Assert.True(l.RenderTransform is null || l.RenderTransform.Value.IsIdentity, "harfler hareket etmez"));
            }

            var waited = 0;
            while (finished == 0 && waited < 3000)
            {
                Pump(20);
                waited += 20;
            }

            Assert.Equal(1, finished);
            Assert.DoesNotContain(overlay, root.Children.Cast<UIElement>());
        });
    }

    [Fact]
    public void Skip_ShowsWholeLogo_AndEndsQuickly()
    {
        RunSta((root, overlay) =>
        {
            var finished = 0;
            overlay.Finished += (_, _) => finished++;
            overlay.Play(reducedMotion: false, sound: false);
            Pump(300);
            overlay.Skip();
            Assert.All(overlay.Letters, l => Assert.True(l.Opacity > 0.99));
            Assert.True(overlay.Bookmark.Opacity > 0.99);
            Pump(450);
            Assert.Equal(1, finished);
            Assert.DoesNotContain(overlay, root.Children.Cast<UIElement>());
            overlay.Skip(); // ikinci kez çağırmak sorun çıkarmaz
            Assert.Equal(1, finished);
        });
    }

    [Fact]
    public void ReducedMotion_ShowsCompleteLogoWithoutTyping()
    {
        RunSta((root, overlay) =>
        {
            var finished = 0;
            overlay.Finished += (_, _) => finished++;
            overlay.Play(reducedMotion: true, sound: false);
            Pump(350);
            Assert.All(overlay.Letters, l => Assert.True(l.Opacity > 0.99));
            Assert.True(overlay.TypingCursor.Opacity < 0.01, "hareket azaltmada imleç yok");
            Assert.True(overlay.Book.Clip is null);
            Pump(1000);
            Assert.Equal(1, finished);
        });
    }

    /// <summary>
    /// Windows'ta "Animasyon efektleri" kapalıyken (hareket azaltma) ses de kesiliyordu: ayarda açık olsa bile açılış sesi
    /// hiç çalmıyordu. Hareket azaltma yalnızca görüntüyü sadeleştirir; ses tercihi korunur.
    /// </summary>
    [Fact]
    public void ReducedMotion_StillPlaysStartupSound_WhenSoundIsOn()
    {
        RunSta((root, overlay) =>
        {
            var cues = new List<StartupSoundCue>();
            overlay.PlayCue = cues.Add;
            overlay.Play(reducedMotion: true, sound: true);
            Pump(1300);
            Assert.Equal([StartupSoundCue.Key, StartupSoundCue.Sweep, StartupSoundCue.Settle], cues);
        });
    }

    [Fact]
    public void SoundOff_PlaysNothing_InEitherMotionMode()
    {
        foreach (var reduced in new[] { true, false })
        {
            RunSta((root, overlay) =>
            {
                var cues = new List<StartupSoundCue>();
                overlay.PlayCue = cues.Add;
                overlay.Play(reducedMotion: reduced, sound: false);
                Pump(reduced ? 1300 : 2600);
                Assert.Empty(cues);
            });
        }
    }

    [Fact]
    public void SoundCues_FitInsideTheirAnimation()
    {
        var full = StartupTimeline.SoundCues(reducedMotion: false);
        Assert.Equal(11, full.Count(c => c.Cue == StartupSoundCue.Key)); // her harf için bir vuruş (değişmedi)
        Assert.All(full, c => Assert.True(c.At < StartupTimeline.Total));
        var reduced = StartupTimeline.SoundCues(reducedMotion: true);

        // Windows aynı anda tek açılış sesi çalar: yeni ses, hâlâ çalan kâğıt hışırtısını (420 ms) kesmemeli.
        foreach (var cues in new[] { full, reduced })
        {
            var sweep = cues.Single(c => c.Cue == StartupSoundCue.Sweep).At;
            Assert.All(cues.Where(c => c.At > sweep), c => Assert.True(c.At >= sweep + StartupTimeline.CueDuration(StartupSoundCue.Sweep), $"{c.Cue} hışırtıyı kesiyor"));
        }

        Assert.All(reduced, c => Assert.True(c.At + StartupTimeline.CueDuration(c.Cue) <= StartupTimeline.ReducedTotal, "solma bitmeden ses biter"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SoundCues_NeverOverlap(bool reducedMotion)
    {
        // Windows aynı anda tek açılış sesi çalar: bir ses bitmeden sonraki başlarsa öncekini keser.
        var cues = StartupTimeline.SoundCues(reducedMotion).OrderBy(c => c.At).ToList();
        for (var i = 1; i < cues.Count; i++)
        {
            Assert.True(cues[i - 1].At + StartupTimeline.CueDuration(cues[i - 1].Cue) <= cues[i].At,
                $"{cues[i - 1].Cue} @{cues[i - 1].At.TotalMilliseconds} ms, {cues[i].Cue} @{cues[i].At.TotalMilliseconds} ms ile kesiliyor");
        }
    }

    /// <summary>Kare kare (CompositionTarget.Rendering) örnek alır.</summary>
    private static void SampleFrames(System.Diagnostics.Stopwatch clock, int milliseconds, Action<long> onFrame)
    {
        var frame = new DispatcherFrame();
        void OnFrame(object? sender, EventArgs e)
        {
            onFrame(clock.ElapsedMilliseconds);
            if (clock.ElapsedMilliseconds >= milliseconds)
            {
                CompositionTarget.Rendering -= OnFrame;
                frame.Continue = false;
            }
        }

        CompositionTarget.Rendering += OnFrame;
        Dispatcher.PushFrame(frame);
    }

    /// <summary>
    /// Hareket azaltmada logo yarım bir solmayla belirmez: açılışta uygulama yüklenirken bu solma takılıyor, logo birkaç kare
    /// yarı saydam kalıp birden beliriyordu. Pencere göründüğü ilk karede logo tamdır.
    /// </summary>
    [Fact]
    public void ReducedMotion_LogoIsWholeFromTheFirstFrame()
    {
        RunSta((root, overlay) =>
        {
            overlay.Play(reducedMotion: true, sound: false);
            Assert.True(overlay.LogoBox.Opacity > 0.99, $"logo ilk karede tam görünmeli (opaklık {overlay.LogoBox.Opacity:0.00})");
            Pump(30);
            Assert.True(overlay.LogoBox.Opacity > 0.99, $"logo solarak belirmemeli (opaklık {overlay.LogoBox.Opacity:0.00})");
        });
    }

    /// <summary>
    /// Kapanışta logo arayüzün üstünde hayalet gibi kalmaz: arka plan arayüzü göstermeye başladığında logo çoktan
    /// solmuş olur (eskiden ikisi birlikte soluyordu; arka plan arayüzle aynı renkte olduğundan arayüz hemen görünürken
    /// logo birkaç kare yazıların üstünde kalıyordu).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FadeOut_LogoIsGoneBeforeTheInterfaceShows(bool reducedMotion)
    {
        RunSta((root, overlay) =>
        {
            var worst = 0.0;
            var finished = false;
            overlay.Finished += (_, _) => finished = true;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            overlay.Play(reducedMotion, sound: false);
            var total = (int)(reducedMotion ? StartupTimeline.ReducedTotal : StartupTimeline.Total).TotalMilliseconds;
            SampleFrames(clock, total + 300, _ =>
            {
                if (!finished && overlay.Opacity < 0.75)
                {
                    worst = Math.Max(worst, overlay.Opacity * overlay.LogoBox.Opacity); // ekranda görünen logo
                }
            });
            Assert.True(finished, "animasyon bitmeli");
            Assert.True(worst < 0.1, $"arayüz görünürken logo hâlâ görünüyordu (en fazla {worst:0.00})");
        });
    }

    /// <summary>
    /// Windows'ta "Animasyon efektleri" kapalı olan bilgisayarlarda (birçoğunda performans için kapalı gelir) daktilo
    /// animasyonu hiç oynamıyor, yalnızca hazır logo görünüyordu. Animasyonu uygulamanın kendi ayarı belirler; ortam değişkeni
    /// yalnızca testler içindir.
    /// </summary>
    [Fact]
    public void FullAnimationPlays_EvenWhenWindowsAnimationEffectsAreOff()
    {
        var saved = Environment.GetEnvironmentVariable("GUNLUKARSIV_STARTUP_MOTION");
        try
        {
            Environment.SetEnvironmentVariable("GUNLUKARSIV_STARTUP_MOTION", null);
            Assert.False(StartupOverlay.PrefersReducedMotion(), $"Windows animasyon efektleri: {SystemParameters.ClientAreaAnimation}");
            Environment.SetEnvironmentVariable("GUNLUKARSIV_STARTUP_MOTION", "reduced");
            Assert.True(StartupOverlay.PrefersReducedMotion());
        }
        finally
        {
            Environment.SetEnvironmentVariable("GUNLUKARSIV_STARTUP_MOTION", saved);
        }
    }
}
