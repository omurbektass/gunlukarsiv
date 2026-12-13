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
            overlay.Play(reducedMotion: false, sound: false);

            Pump(700);
            var letters = overlay.Letters;
            Assert.Equal(11, letters.Count);
            for (var i = 0; i < letters.Count; i++)
            {
                var at = StartupTimeline.LetterTimes[i].TotalMilliseconds;
                if (at < 560)
                {
                    Assert.True(letters[i].Opacity > 0.99, $"{i + 1}. harf görünmeliydi");
                }
                else if (at > 860)
                {
                    Assert.True(letters[i].Opacity < 0.01, $"{i + 1}. harf henüz görünmemeliydi");
                }
            }

            Assert.True(overlay.TypingCursor.Opacity > 0.99, "yazarken imleç görünür");
            Assert.True(overlay.Bookmark.Opacity < 0.01, "ayraç kitaptan önce gelmez");

            Pump(1300); // ~2000 ms: logotype tamam, solma başlamadı
            Assert.All(letters, l => Assert.True(l.Opacity > 0.99));
            Assert.True(overlay.TypingCursor.Opacity < 0.01, "imleç kayboldu");
            Assert.True(overlay.Bookmark.Opacity > 0.99);
            Assert.Equal(0, ((TranslateTransform)overlay.Bookmark.RenderTransform).Y, 3);
            var clip = (RectangleGeometry)overlay.Book.Clip;
            Assert.True(clip.Rect.Right >= overlay.Book.Data.Bounds.Right, "kitap tamamen çizildi");
            Assert.All(letters, l => Assert.True(l.RenderTransform is null || l.RenderTransform.Value.IsIdentity, "harfler hareket etmez"));

            Pump(800);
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
}
