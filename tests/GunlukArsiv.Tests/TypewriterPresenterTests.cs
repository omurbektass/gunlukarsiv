using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GunlukArsiv.Views;

namespace GunlukArsiv.Tests;

/// <summary>Gerçek WPF penceresi (ekran dışında) üzerinde daktilo görünümünün davranışı.</summary>
public class TypewriterPresenterTests
{
    private const double LineHeight = 20;

    private static void RunSta(Action<Window, TextBox, Border, TypewriterPresenter> test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var editor = new TextBox
            {
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontSize = 14,
                Text = string.Join("\r\n", Enumerable.Range(1, 120).Select(i => $"Satır {i}")),
            };
            TextBlock.SetLineHeight(editor, LineHeight);
            TextBlock.SetLineStackingStrategy(editor, LineStackingStrategy.BlockLineHeight);
            var viewport = new Grid();
            viewport.Children.Add(editor);
            var dimmed = new Border();
            var window = new Window
            {
                Width = 600, Height = 500, Left = -10000, Top = -10000,
                ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None,
                Content = viewport,
            };
            try
            {
                window.Show();
                window.UpdateLayout();
                // Test penceresi etkinleştirilmez; imleç odak kuralını testler kendisi belirler.
                test(window, editor, dimmed, new TypewriterPresenter(editor, viewport, [dimmed]) { HasKeyboardFocus = () => true });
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

    private static void PumpFrames(int count)
    {
        var frame = new DispatcherFrame();
        var seen = 0;
        void OnFrame(object? sender, EventArgs e)
        {
            if (++seen >= count)
            {
                System.Windows.Media.CompositionTarget.Rendering -= OnFrame;
                frame.Continue = false;
            }
        }

        System.Windows.Media.CompositionTarget.Rendering += OnFrame;
        Dispatcher.PushFrame(frame);
    }

    private static ScrollViewer Scroller(TextBox editor) =>
        (ScrollViewer)editor.Template.FindName("PART_ContentHost", editor);

    [Fact]
    public void Follow_StartsScrollFromActualOffset_NotFromHeldTarget()
    {
        RunSta((_, editor, _, presenter) =>
        {
            editor.CaretIndex = editor.GetCharacterIndexFromLineIndex(50);
            presenter.Enter();
            Pump(900);
            var scroller = Scroller(editor);
            var held = scroller.VerticalOffset;
            Assert.True(held > 0, "ilk takip kaydırmadı");

            // TextBox kendisi kaydırdı (ör. imleci görünür kılmak için); yeni hedef tam bu konum.
            scroller.ScrollToVerticalOffset(held + 10 * LineHeight);
            editor.UpdateLayout();
            editor.CaretIndex = editor.GetCharacterIndexFromLineIndex(60);
            editor.UpdateLayout();
            var start = scroller.VerticalOffset;
            presenter.Follow();
            Pump(40);
            var during = scroller.VerticalOffset;
            Pump(400);
            var final = scroller.VerticalOffset;

            // Geçiş başlangıç ile hedef arasında kalmalı; eski tutulan konuma doğru geri çekilmemeli (titreme).
            Assert.InRange(during, Math.Min(start, final) - 1, Math.Max(start, final) + 1);
        });
    }

    [Fact]
    public void Exit_Immediate_RestoresViewAtOnce()
    {
        RunSta((_, editor, dimmed, presenter) =>
        {
            editor.CaretIndex = editor.GetCharacterIndexFromLineIndex(3);
            presenter.Enter();
            Pump(900);
            Assert.NotEqual(Transform.Identity, editor.RenderTransform);

            presenter.Exit(immediate: true);
            Pump(30);

            var matrix = editor.RenderTransform.Value;
            Assert.True(matrix.IsIdentity, $"dönüşüm hemen sıfırlanmadı: {matrix}");
            Assert.Equal(1.0, dimmed.Opacity, 3);
            Assert.False(presenter.IsActive);
        });
    }

    [Fact]
    public void Enter_HidesMenusCompletely_AndExitBringsThemBack()
    {
        RunSta((_, editor, menu, presenter) =>
        {
            editor.CaretIndex = editor.GetCharacterIndexFromLineIndex(3);
            presenter.Enter();
            Pump(1300);
            Assert.Equal(0.0, menu.Opacity, 3);
            Assert.False(menu.IsHitTestVisible, "gizli menü tıklanabilir kalmamalı");

            presenter.Exit(immediate: true);
            Pump(30);
            Assert.Equal(1.0, menu.Opacity, 3);
            Assert.True(menu.IsHitTestVisible);
        });
    }

    [Fact]
    public void Enter_FadesFarLines_AndExitRemovesFade()
    {
        RunSta((_, editor, _, presenter) =>
        {
            editor.CaretIndex = editor.GetCharacterIndexFromLineIndex(60);
            presenter.Enter();
            Pump(1300);
            var mask = Assert.IsType<LinearGradientBrush>(((UIElement)editor.Parent).OpacityMask);

            // WPF geçiş noktalarını 0..1 aralığında bekler; dışındakiler kırpılır ve yazı tamamen kaybolur.
            Assert.All(mask.GradientStops, stop => Assert.InRange(stop.Offset, 0, 1));
            Assert.Contains(mask.GradientStops, stop => stop.Color.A == 255);
            var span = mask.EndPoint.Y - mask.StartPoint.Y;
            var caretTop = editor.ActualHeight * GunlukArsiv.Helpers.TypewriterCamera.AnchorRatio;
            var sharp = mask.GradientStops.Where(s => s.Color.A == 255).Select(s => mask.StartPoint.Y + s.Offset * span).ToList();
            Assert.InRange(caretTop, sharp.Min(), sharp.Max()); // etkin satır net bölgenin içinde

            presenter.Exit(immediate: true);
            Assert.Null(((UIElement)editor.Parent).OpacityMask);
        });
    }

    [Fact]
    public void Enter_ShowsThickCaret_AndExitRestoresNativeCaret()
    {
        RunSta((_, editor, _, presenter) =>
        {
            var nativeBrush = editor.CaretBrush;
            editor.CaretIndex = editor.GetCharacterIndexFromLineIndex(10);
            presenter.Enter();
            Pump(1300);

            Assert.Equal(Brushes.Transparent, editor.CaretBrush);
            var caret = presenter.CaretVisual;
            Assert.NotNull(caret);
            Assert.Equal(Visibility.Visible, caret!.Visibility);
            Assert.True(caret.Width >= 2.5, "imleç kalın olmalı");

            presenter.Exit(immediate: true);
            Assert.Equal(nativeBrush, editor.CaretBrush);
            Assert.Equal(Visibility.Collapsed, caret.Visibility);
        });
    }

    [Fact]
    public void Enter_ShowsEscHint_AndExitHidesIt()
    {
        RunSta((window, editor, _, presenter) =>
        {
            var hint = new TextBlock { Text = "Esc", Opacity = 0 };
            ((Grid)window.Content).Children.Add(hint);
            presenter.Hint = hint;
            editor.CaretIndex = editor.GetCharacterIndexFromLineIndex(3);

            presenter.Enter();
            Pump(2500);
            Assert.True(hint.Opacity > 0.4, $"ipucu görünmeli, saydamlık {hint.Opacity}");

            presenter.Exit(immediate: true);
            Assert.Equal(0, hint.Opacity);
        });
    }

    /// <summary>
    /// Hata: imleç yanıp sönerken tam söndüğü anda yazmaya başlanırsa, yazma süresince imleç görünmez kalıyordu.
    /// </summary>
    [Fact]
    public void Typing_WhileCaretBlinkedOff_ShowsCaretAtOnce_AndKeepsItVisible()
    {
        RunSta((_, editor, _, presenter) =>
        {
            presenter.HasKeyboardFocus = () => true;
            editor.CaretIndex = editor.GetCharacterIndexFromLineIndex(3);
            presenter.Enter();
            var caret = presenter.CaretVisual!;

            var waited = 0;
            while (caret.Opacity > 0.01 && waited < 3000)
            {
                Pump(20);
                waited += 20;
            }

            Assert.True(caret.Opacity < 0.01, "imleç yanıp sönmeli (sönük an yakalanamadı)");

            for (var i = 0; i < 12; i++)
            {
                var at = editor.CaretIndex;
                editor.Select(at, 0);
                editor.SelectedText = "a";
                editor.CaretIndex = at + 1;
                PumpFrames(4); // ~65 ms; zamanlayıcı yerine kare sayılır, testi yük altında kararlı tutar
                Assert.True(caret.Opacity > 0.99, $"{i + 1}. tuştan sonra imleç görünmeli (saydamlık {caret.Opacity:0.00})");
            }

            PumpFrames(15); // ~250 ms
            Assert.True(caret.Opacity > 0.99, "yazma bırakılır bırakılmaz yanıp sönme başlamamalı");
            waited = 0;
            while (caret.Opacity > 0.01 && waited < 2000)
            {
                Pump(20);
                waited += 20;
            }

            Assert.True(caret.Opacity < 0.01, "yazma bırakılınca yanıp sönme yeniden başlamalı");
        });
    }

    [Fact]
    public void Delete_WhileCaretBlinkedOff_ShowsCaret_EvenThoughCaretIndexStays()
    {
        RunSta((_, editor, _, presenter) =>
        {
            editor.CaretIndex = editor.GetCharacterIndexFromLineIndex(3);
            presenter.Enter();
            var caret = presenter.CaretVisual!;
            var waited = 0;
            while (caret.Opacity > 0.01 && waited < 3000)
            {
                Pump(20);
                waited += 20;
            }

            var at = editor.CaretIndex;
            editor.Select(at, 1);
            editor.SelectedText = string.Empty; // Delete: imleç yerinde kalır, metin değişir
            editor.CaretIndex = at;
            PumpFrames(4);
            Assert.Equal(at, editor.CaretIndex);
            Assert.True(caret.Opacity > 0.99, $"silmeden sonra imleç görünmeli (saydamlık {caret.Opacity:0.00})");
        });
    }

    [Fact]
    public void Caret_HidesWhenEditorLosesFocus()
    {
        RunSta((_, editor, _, presenter) =>
        {
            var focused = true;
            presenter.HasKeyboardFocus = () => focused;
            editor.CaretIndex = editor.GetCharacterIndexFromLineIndex(3);
            presenter.Enter();
            Pump(100);
            Assert.Equal(Visibility.Visible, presenter.CaretVisual!.Visibility);
            focused = false;
            Pump(100);
            Assert.NotEqual(Visibility.Visible, presenter.CaretVisual.Visibility);
            focused = true;
            Pump(100);
            Assert.Equal(Visibility.Visible, presenter.CaretVisual.Visibility);
        });
    }

    private static double CaretScreenX(TextBox editor, FrameworkElement area)
    {
        var caret = editor.GetRectFromCharacterIndex(editor.CaretIndex);
        return editor.TransformToAncestor(area).Transform(new Point(caret.Left, caret.Top)).X;
    }

    [Fact]
    public void Typing_KeepsCaretAtCenter_AndDoesNotDriftOnRepeatedFollow()
    {
        RunSta((window, editor, _, presenter) =>
        {
            var area = (FrameworkElement)editor.Parent;
            editor.Text = "kısa";
            editor.CaretIndex = editor.Text.Length;
            editor.UpdateLayout();
            presenter.Enter();
            Pump(1300);
            Assert.Equal(area.ActualWidth / 2, CaretScreenX(editor, area), 2.0);

            // Aynı imleçle tekrar takip: görüntü kendi önceki hareketini ölçüp kaymamalı.
            var before = editor.RenderTransform.Value;
            presenter.Follow();
            Pump(500);
            presenter.Follow();
            Pump(500);
            Assert.Equal(before.OffsetX, editor.RenderTransform.Value.OffsetX, 1.0);

            // Daha uzun yazınca kâğıt sola kayar, imleç yine ortada kalır.
            editor.Text = "kısa ama artık daha uzun bir satır";
            editor.CaretIndex = editor.Text.Length;
            editor.UpdateLayout();
            presenter.Follow();
            Pump(700);
            Assert.Equal(area.ActualWidth / 2, CaretScreenX(editor, area), 2.0);
        });
    }
}
