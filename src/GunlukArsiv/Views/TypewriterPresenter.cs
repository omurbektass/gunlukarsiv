using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using GunlukArsiv.Helpers;

namespace GunlukArsiv.Views;

/// <summary>
/// Daktilo modunun görsel tarafı. Yazı alanının metnine, imlecine ve seçimine dokunmaz; yalnızca görüntü dönüşümü
/// (yakınlaşma + öteleme), iç kaydırma konumu ve menülerin gizlenmesini uygular. Yazılar silikleşmez.
/// </summary>
internal sealed class TypewriterPresenter
{
    /// <summary>İç ScrollViewer'ın dikey konumunu animasyonla sürmek için kullanılan ekli özellik.</summary>
    private static readonly DependencyProperty AnimatedVerticalOffsetProperty = DependencyProperty.RegisterAttached(
        "AnimatedVerticalOffset", typeof(double), typeof(TypewriterPresenter),
        new PropertyMetadata(0.0, OnAnimatedVerticalOffsetChanged));

    private static bool s_releasingScroll;

    private readonly TextBox _editor;
    private readonly FrameworkElement _area;
    private readonly IReadOnlyList<UIElement> _hidden;
    private readonly ScaleTransform _scale = new();
    private readonly TranslateTransform _translate = new();
    private ScrollViewer? _scrollViewer;
    private double _targetX = double.NaN;
    private double _targetY = double.NaN;
    private double _targetScroll = double.NaN;
    private bool _entering;
    private int _generation;
    private LinearGradientBrush? _lineFade;
    private Canvas? _caretLayer;
    private Rectangle? _caret;
    private object? _savedCaretBrush;
    private int _lastCaretIndex = -1;
    private bool _caretActivity;
    private static readonly AnimationTimeline s_blink = CreateBlink();

    /// <param name="editor">Yazı alanı.</param>
    /// <param name="area">Büyütülmüş görüntünün sığması gereken alan (pencerenin içeriği).</param>
    /// <param name="hidden">Yazarken gizlenecek menüler.</param>
    public TypewriterPresenter(TextBox editor, FrameworkElement area, IReadOnlyList<UIElement> hidden)
    {
        _editor = editor;
        _area = area;
        _hidden = hidden;
        HasKeyboardFocus = () => _editor.IsKeyboardFocused;
    }

    public bool IsActive { get; private set; }

    /// <summary>Daktilo modundaki kalın imleç (testler için).</summary>
    internal Rectangle? CaretVisual => _caret;

    /// <summary>İmleç yalnızca yazı alanı klavye odağındayken görünür (testler değiştirebilir).</summary>
    internal Func<bool> HasKeyboardFocus { get; set; }

    /// <summary>Mod açıkken altta beliren "Esc ile çık" ipucu (isteğe bağlı).</summary>
    internal UIElement? Hint { get; set; }

    private UIElement? EditorParent => VisualTreeHelper.GetParent(_editor) as UIElement;

    private static IEasingFunction SmoothInOut => new SineEase { EasingMode = EasingMode.EaseInOut };

    private static IEasingFunction SmoothOut => new CubicEase { EasingMode = EasingMode.EaseOut };

    public void Enter()
    {
        if (IsActive)
        {
            return;
        }

        IsActive = true;
        _generation++;
        _scrollViewer ??= _editor.Template?.FindName("PART_ContentHost", _editor) as ScrollViewer;

        if (_editor.RenderTransform is not TransformGroup)
        {
            // Çıkış animasyonu yarıda kesildiyse mevcut dönüşümden devam edilir (sıçrama olmaz).
            var group = new TransformGroup();
            group.Children.Add(_scale);
            group.Children.Add(_translate);
            _scale.ScaleX = _scale.ScaleY = 1;
            _translate.X = _translate.Y = 0;
            _editor.RenderTransform = group;
        }

        ApplyFades();
        ShowThickCaret();

        _scale.CenterX = _editor.ActualWidth / 2;
        _scale.CenterY = _editor.ActualHeight * TypewriterCamera.AnchorRatio;
        _targetX = _targetY = _targetScroll = double.NaN;

        var duration = TypewriterCamera.EnterDuration;
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(TypewriterCamera.Zoom, duration) { EasingFunction = SmoothInOut });
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(TypewriterCamera.Zoom, duration) { EasingFunction = SmoothInOut });

        foreach (var element in _hidden)
        {
            element.IsHitTestVisible = false;
            element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, duration * 0.7) { EasingFunction = SmoothInOut });
        }

        Hint?.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.75, TimeSpan.FromMilliseconds(800))
        {
            BeginTime = TimeSpan.FromMilliseconds(900),
            EasingFunction = SmoothInOut,
        });

        _entering = true;
        Follow();
        _entering = false;
    }

    /// <summary>Kamerayı imlecin yeni konumuna götürür (yalnızca etkinken).</summary>
    public void Follow()
    {
        if (!IsActive || _editor.ActualHeight <= 0 || _editor.ActualWidth <= 0)
        {
            return;
        }

        var caret = _editor.GetRectFromCharacterIndex(_editor.CaretIndex);
        if (caret.IsEmpty || !double.IsFinite(caret.Top) || !double.IsFinite(caret.Left))
        {
            return;
        }

        var height = _editor.ActualHeight;
        var width = _editor.ActualWidth;
        var currentScroll = _scrollViewer?.VerticalOffset ?? 0;
        var caretDocTop = caret.Top + currentScroll;
        var maxScroll = _scrollViewer?.ScrollableHeight ?? 0;

        // Yazı alanının yeri kendi dönüşümü olmadan ölçülür; yoksa her takipte önceki hareketi yeniden ölçüp kayar.
        var anchorX = _area.ActualWidth / 2 - UntransformedLeft();

        var scroll = _scrollViewer is null ? 0 : TypewriterCamera.VerticalScrollOffset(caretDocTop, height, maxScroll);
        var x = TypewriterCamera.CarriageShift(caret.Left, width, TypewriterCamera.Zoom, anchorX);
        var y = TypewriterCamera.VerticalCompensation(caretDocTop, height, scroll, TypewriterCamera.Zoom);

        _scale.CenterX = width / 2;
        _scale.CenterY = height * TypewriterCamera.AnchorRatio;
        UpdateFadeStops(caret.Height * TypewriterCamera.Zoom);

        var duration = _entering ? TypewriterCamera.EnterDuration : TypewriterCamera.FollowDuration;
        var ease = _entering ? SmoothInOut : SmoothOut;

        if (!Near(x, _targetX))
        {
            // Daktilo: harf harf kısa bir kayış; satır başına dönüşte daha uzun ve yumuşak bir dönüş.
            var carriageReturn = !double.IsNaN(_targetX) && TypewriterCamera.IsCarriageReturn(x - _targetX);
            var xDuration = _entering ? duration
                : carriageReturn ? TypewriterCamera.CarriageReturnDuration : TypewriterCamera.CarriageDuration;
            var xEase = _entering || carriageReturn ? SmoothInOut : SmoothOut;
            _targetX = x;
            _translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, xDuration) { EasingFunction = xEase });
        }

        if (!Near(y, _targetY))
        {
            _targetY = y;
            _translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, duration) { EasingFunction = ease });
        }

        if (_scrollViewer is not null && !Near(scroll, _targetScroll))
        {
            _targetScroll = scroll;

            // Her zaman gerçek konumdan başla: TextBox arada kendisi kaydırmış olabilir; eski (tutulan) hedeften
            // başlamak görünümü önce geri çeker (titreme), ilk seferde de en üste sıçratır.
            _scrollViewer.BeginAnimation(
                AnimatedVerticalOffsetProperty,
                new DoubleAnimation(currentScroll, scroll, duration) { EasingFunction = ease });
        }
    }

    public void Exit(bool immediate = false)
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        var generation = ++_generation;
        ReleaseScroll();
        HideThickCaret();
        _targetX = _targetY = _targetScroll = double.NaN;
        if (immediate)
        {
            // Fareyle çıkışta metin imlecin altında kaymasın (çift tıklama/sürükleme yanlış yeri seçmesin).
            Restore();
            return;
        }

        var duration = TypewriterCamera.ExitDuration;
        var scaleBack = new DoubleAnimation(1, duration) { EasingFunction = SmoothInOut };
        scaleBack.Completed += (_, _) =>
        {
            if (generation == _generation)
            {
                Restore();
            }
        };

        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleBack);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, duration) { EasingFunction = SmoothInOut });
        _translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, duration) { EasingFunction = SmoothInOut });
        _translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, duration) { EasingFunction = SmoothInOut });

        foreach (var element in _hidden)
        {
            element.IsHitTestVisible = true;
            element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, duration) { EasingFunction = SmoothInOut });
        }

        Hint?.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, duration * 0.5) { EasingFunction = SmoothInOut });
    }

    /// <summary>Bütün görsel etkileri kaldırır; görünüm moddan önceki hâline döner.</summary>
    private void Restore()
    {
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        _translate.BeginAnimation(TranslateTransform.XProperty, null);
        _translate.BeginAnimation(TranslateTransform.YProperty, null);
        _editor.RenderTransform = Transform.Identity;
        if (EditorParent is { } parent)
        {
            parent.OpacityMask = null;
        }

        if (_area != EditorParent)
        {
            _area.OpacityMask = null;
        }

        _lineFade = null;
        if (Hint is not null)
        {
            Hint.BeginAnimation(UIElement.OpacityProperty, null);
            Hint.Opacity = 0;
        }

        foreach (var element in _hidden)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            element.IsHitTestVisible = true;
        }
    }

    /// <summary>
    /// Silikleşmeler: etkin satırın 5 satır ötesi yavaşça kaybolur (yazı alanının kapsayıcısında); yazı pencerenin
    /// tam kenarında değil, kenardan biraz içeride yumuşakça kaybolur (pencere içeriğinde).
    /// </summary>
    private void ApplyFades()
    {
        if (EditorParent is { } parent)
        {
            _lineFade = CreateMask(vertical: true, TypewriterCamera.LineFadeStops(0, 1));
            parent.OpacityMask = _lineFade;
        }

        if (_area != EditorParent && _area.ActualWidth > 0)
        {
            _area.OpacityMask = CreateMask(vertical: false, TypewriterCamera.EdgeFadeStops(_area.ActualWidth));
        }
    }

    private void UpdateFadeStops(double lineHeight)
    {
        if (_lineFade is null)
        {
            return;
        }

        Place(_lineFade, vertical: true, TypewriterCamera.LineFadeStops(_editor.ActualHeight * TypewriterCamera.AnchorRatio, lineHeight));
        if (_area != EditorParent && _area.OpacityMask is LinearGradientBrush edge)
        {
            Place(edge, vertical: false, TypewriterCamera.EdgeFadeStops(_area.ActualWidth));
        }
    }

    /// <summary>
    /// Piksel konumlarını fırçaya yerleştirir: başlangıç/bitiş noktaları ilk ve son durağa konur, duraklar bu aralıkta
    /// 0..1'e çevrilir (WPF aralık dışındaki durakları kırpar). Aralığın dışı ilk/son durağın değerini sürdürür.
    /// </summary>
    private static void Place(LinearGradientBrush brush, bool vertical, IReadOnlyList<(double Position, double Alpha)> stops)
    {
        var first = stops[0].Position;
        var last = stops[^1].Position;
        var span = Math.Max(1e-6, last - first);
        brush.StartPoint = vertical ? new Point(0, first) : new Point(first, 0);
        brush.EndPoint = vertical ? new Point(0, first + span) : new Point(first + span, 0);
        for (var i = 0; i < stops.Count && i < brush.GradientStops.Count; i++)
        {
            brush.GradientStops[i].Offset = Math.Clamp((stops[i].Position - first) / span, 0, 1);
        }
    }

    /// <summary>Kesin (piksel) koordinatlı saydamlık geçişi; durakların konumu doğrudan piksel olarak kullanılır.</summary>
    private static LinearGradientBrush CreateMask(bool vertical, IReadOnlyList<(double Position, double Alpha)> stops)
    {
        var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, SpreadMethod = GradientSpreadMethod.Pad };
        foreach (var (_, alpha) in stops)
        {
            brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(alpha * 255), 0, 0, 0), 0));
        }

        Place(brush, vertical, stops);
        return brush;
    }

    /// <summary>Daktilo hissi için kalın, yanıp sönen imleç; sistem imleci bu sırada gizlenir.</summary>
    private void ShowThickCaret()
    {
        if (_caretLayer is null && EditorParent is Panel panel)
        {
            _caret = new Rectangle { Width = TypewriterCamera.CaretWidth, Visibility = Visibility.Collapsed };
            _caretLayer = new Canvas { IsHitTestVisible = false, ClipToBounds = false };
            _caretLayer.Children.Add(_caret);
            Grid.SetRow(_caretLayer, Grid.GetRow(_editor));
            Grid.SetColumn(_caretLayer, Grid.GetColumn(_editor));
            panel.Children.Add(_caretLayer);
        }

        if (_caret is null || _caretLayer is null)
        {
            return;
        }

        _savedCaretBrush = _editor.ReadLocalValue(TextBoxBase.CaretBrushProperty);
        _editor.CaretBrush = Brushes.Transparent;
        _caret.Fill = _editor.Foreground;
        _caretLayer.RenderTransform = _editor.RenderTransform;
        _caret.Visibility = Visibility.Visible;
        _lastCaretIndex = -1;
        _editor.TextChanged += OnCaretActivity;
        _editor.SelectionChanged += OnCaretActivity;
        CompositionTarget.Rendering += OnRendering;
        UpdateThickCaret();
    }

    private void HideThickCaret()
    {
        CompositionTarget.Rendering -= OnRendering;
        _editor.TextChanged -= OnCaretActivity;
        _editor.SelectionChanged -= OnCaretActivity;
        if (_caret is null)
        {
            return;
        }

        _caret.BeginAnimation(UIElement.OpacityProperty, null);
        _caret.Visibility = Visibility.Collapsed;
        if (_savedCaretBrush is null || _savedCaretBrush == DependencyProperty.UnsetValue)
        {
            _editor.ClearValue(TextBoxBase.CaretBrushProperty);
        }
        else
        {
            _editor.SetValue(TextBoxBase.CaretBrushProperty, _savedCaretBrush);
        }
    }

    private void OnRendering(object? sender, EventArgs e) => UpdateThickCaret();

    /// <summary>Kalın imleci her karede imlecin yerine taşır (kaydırma animasyonu sırasında da doğru kalır).</summary>
    private void UpdateThickCaret()
    {
        if (_caret is null)
        {
            return;
        }

        var rect = _editor.SelectionLength > 0 || !HasKeyboardFocus()
            ? Rect.Empty
            : _editor.GetRectFromCharacterIndex(_editor.CaretIndex);
        if (rect.IsEmpty || !double.IsFinite(rect.Top) || !double.IsFinite(rect.Left))
        {
            _caret.Visibility = Visibility.Hidden;
            _lastCaretIndex = -1; // yeniden göründüğünde yanıp sönme görünür durumdan başlasın
            return;
        }

        _caret.Visibility = Visibility.Visible;
        _caret.Height = rect.Height;
        Canvas.SetLeft(_caret, rect.Left);
        Canvas.SetTop(_caret, rect.Top);

        if (_caretActivity || _editor.CaretIndex != _lastCaretIndex)
        {
            // Yazarken imleç sabit görünür; durunca yanıp söner.
            _caretActivity = false;
            _lastCaretIndex = _editor.CaretIndex;
            RestartBlink();
        }
    }

    private void OnCaretActivity(object sender, RoutedEventArgs e) => _caretActivity = true;

    /// <summary>
    /// Eski yanıp sönme saati önce bırakılmalı: WPF'in varsayılan devri (SnapshotAndReplace) imlecin o anki değerini
    /// yakalar ve yeni animasyonun bekleme süresi boyunca onu gösterir. İmleç söndüğü anda yazmaya başlanınca bu değer
    /// 0'dı ve her tuşta yeniden yakalandığı için yazma boyunca imleç görünmez kalıyordu.
    /// </summary>
    private void RestartBlink()
    {
        _caret!.BeginAnimation(UIElement.OpacityProperty, null);
        _caret.Opacity = 1;
        _caret.BeginAnimation(UIElement.OpacityProperty, s_blink);
    }

    private static AnimationTimeline CreateBlink()
    {
        var blink = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(600), RepeatBehavior = RepeatBehavior.Forever };
        blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(530))));
        blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1060))));
        blink.Freeze();
        return blink;
    }

    private void ReleaseScroll()
    {
        if (_scrollViewer is null)
        {
            return;
        }

        // Animasyonu bırakırken konum sıfıra sıçramasın: geri çağrı bu sırada yok sayılır.
        s_releasingScroll = true;
        try
        {
            _scrollViewer.BeginAnimation(AnimatedVerticalOffsetProperty, null);
            _scrollViewer.SetValue(AnimatedVerticalOffsetProperty, _scrollViewer.VerticalOffset);
        }
        finally
        {
            s_releasingScroll = false;
        }
    }

    private static void OnAnimatedVerticalOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (!s_releasingScroll && d is ScrollViewer viewer && e.NewValue is double offset && double.IsFinite(offset))
        {
            viewer.ScrollToVerticalOffset(offset);
        }
    }

    /// <summary>Yazı alanının, dönüşüm uygulanmamış hâlde alanın soluna uzaklığı.</summary>
    private double UntransformedLeft()
    {
        if (VisualTreeHelper.GetParent(_editor) is not UIElement parent)
        {
            return 0;
        }

        var parentLeft = parent == _area ? 0 : parent.TranslatePoint(new Point(0, 0), _area).X;
        return parentLeft + VisualTreeHelper.GetOffset(_editor).X;
    }

    private static bool Near(double value, double target) => !double.IsNaN(target) && Math.Abs(value - target) < 0.5;
}
