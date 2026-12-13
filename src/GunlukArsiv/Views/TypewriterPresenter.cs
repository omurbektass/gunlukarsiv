using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GunlukArsiv.Helpers;

namespace GunlukArsiv.Views;

/// <summary>
/// Daktilo modunun görsel tarafı. Yazı alanının metnine, imlecine ve seçimine dokunmaz; yalnızca
/// görüntü dönüşümü (yakınlaşma + kaydırma), iç kaydırma konumu, sis maskesi ve çevre soluklaşması uygular.
/// </summary>
internal sealed class TypewriterPresenter
{
    private const double DimmedOpacity = 0.35;

    /// <summary>İç ScrollViewer'ın dikey konumunu animasyonla sürmek için kullanılan ekli özellik.</summary>
    private static readonly DependencyProperty AnimatedVerticalOffsetProperty = DependencyProperty.RegisterAttached(
        "AnimatedVerticalOffset", typeof(double), typeof(TypewriterPresenter),
        new PropertyMetadata(0.0, OnAnimatedVerticalOffsetChanged));

    private static bool s_releasingScroll;

    private readonly TextBox _editor;
    private readonly FrameworkElement _viewport;
    private readonly IReadOnlyList<UIElement> _dimmed;
    private readonly ScaleTransform _scale = new();
    private readonly TranslateTransform _translate = new();
    private LinearGradientBrush? _fog;
    private ScrollViewer? _scrollViewer;
    private double _targetX = double.NaN;
    private double _targetY = double.NaN;
    private double _targetScroll = double.NaN;
    private bool _entering;
    private int _generation;

    private readonly bool? _animationsEnabled;

    /// <param name="animationsEnabled">Testler için; verilmezse Windows'un animasyon ayarı kullanılır.</param>
    public TypewriterPresenter(TextBox editor, FrameworkElement viewport, IReadOnlyList<UIElement> dimmed, bool? animationsEnabled = null)
    {
        _animationsEnabled = animationsEnabled;
        _editor = editor;
        _viewport = viewport;
        _dimmed = dimmed;
    }

    public bool IsActive { get; private set; }

    private bool AnimationsEnabled => _animationsEnabled ?? SystemParameters.ClientAreaAnimation;

    public void Enter()
    {
        if (IsActive)
        {
            return;
        }

        IsActive = true;
        _generation++;
        _scrollViewer ??= _editor.Template?.FindName("PART_ContentHost", _editor) as ScrollViewer;

        var duration = TypewriterCamera.Scaled(TypewriterCamera.EnterDuration, AnimationsEnabled);
        var group = new TransformGroup();
        group.Children.Add(_scale);
        group.Children.Add(_translate);
        _scale.ScaleX = _scale.ScaleY = 1;
        _translate.X = _translate.Y = 0;
        _scale.CenterX = 0;
        _scale.CenterY = _editor.ActualHeight * TypewriterCamera.AnchorRatio;
        _editor.RenderTransform = group;
        _targetX = _targetY = _targetScroll = double.NaN;

        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(TypewriterCamera.Zoom, duration) { EasingFunction = ease });
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(TypewriterCamera.Zoom, duration) { EasingFunction = ease });

        _fog = CreateFog();
        _viewport.OpacityMask = _fog;
        AnimateFog(toTarget: true, duration);

        foreach (var element in _dimmed)
        {
            element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(DimmedOpacity, duration) { EasingFunction = ease });
        }

        _entering = true;
        Follow();
        _entering = false;
    }

    /// <summary>Kamerayı imlecin yeni konumuna kaydırır (yalnızca etkinken).</summary>
    public void Follow()
    {
        if (!IsActive || _editor.ActualHeight <= 0 || _editor.ActualWidth <= 0)
        {
            return;
        }

        var caret = _editor.GetRectFromCharacterIndex(_editor.CaretIndex);
        if (caret.IsEmpty || double.IsNaN(caret.Top) || double.IsInfinity(caret.Top))
        {
            return;
        }

        var height = _editor.ActualHeight;
        var width = _editor.ActualWidth;
        var currentScroll = _scrollViewer?.VerticalOffset ?? 0;
        var caretDocTop = caret.Top + currentScroll;
        var maxScroll = _scrollViewer?.ScrollableHeight ?? 0;

        var scroll = _scrollViewer is null ? 0 : TypewriterCamera.VerticalScrollOffset(caretDocTop, height, maxScroll);
        var x = -TypewriterCamera.HorizontalOffset(caret.Left, width, width, TypewriterCamera.Zoom);
        var y = TypewriterCamera.VerticalCompensation(caretDocTop, height, scroll, TypewriterCamera.Zoom);

        _scale.CenterY = height * TypewriterCamera.AnchorRatio;
        UpdateFogStops(caret.Height);

        var duration = TypewriterCamera.Scaled(
            _entering ? TypewriterCamera.EnterDuration : TypewriterCamera.FollowDuration, AnimationsEnabled);
        IEasingFunction ease = _entering
            ? new CubicEase { EasingMode = EasingMode.EaseInOut }
            : new QuadraticEase { EasingMode = EasingMode.EaseOut };

        if (!Near(x, _targetX))
        {
            _targetX = x;
            _translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, duration) { EasingFunction = ease });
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
        _targetX = _targetY = _targetScroll = double.NaN;
        if (immediate)
        {
            // Fareyle çıkışta metin imlecin altında kaymasın (çift tıklama/sürükleme yanlış yeri seçmesin).
            Restore();
            return;
        }

        var duration = TypewriterCamera.Scaled(TypewriterCamera.ExitDuration, AnimationsEnabled);
        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        var scaleBack = new DoubleAnimation(1, duration) { EasingFunction = ease };
        scaleBack.Completed += (_, _) =>
        {
            if (generation != _generation)
            {
                return; // Bu arada yeniden başladı.
            }

            Restore();
        };

        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleBack);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, duration) { EasingFunction = ease });
        _translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
        _translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
        AnimateFog(toTarget: false, duration);

        foreach (var element in _dimmed)
        {
            element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, duration) { EasingFunction = ease });
        }
    }

    /// <summary>Bütün görsel etkileri kaldırır; görünüm moddan önceki hâline döner.</summary>
    private void Restore()
    {
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        _translate.BeginAnimation(TranslateTransform.XProperty, null);
        _translate.BeginAnimation(TranslateTransform.YProperty, null);
        _editor.RenderTransform = Transform.Identity;
        _viewport.OpacityMask = null;
        _fog = null;
        foreach (var element in _dimmed)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
        }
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

    private static LinearGradientBrush CreateFog()
    {
        // Kesin koordinat: oransal eşleme, büyütülüp ötelenmiş içeriğin sınırlarına göre hesaplanır ve sisi kaydırır.
        var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        foreach (var (offset, _) in TypewriterCamera.FogStops(0, 1))
        {
            brush.GradientStops.Add(new GradientStop(Colors.Black, offset));
        }

        return brush;
    }

    private void UpdateFogStops(double lineHeight)
    {
        if (_fog is null)
        {
            return;
        }

        _fog.EndPoint = new Point(0, Math.Max(1, _viewport.ActualHeight));
        var stops = TypewriterCamera.FogStops(lineHeight * TypewriterCamera.Zoom, _viewport.ActualHeight);
        for (var i = 0; i < stops.Count && i < _fog.GradientStops.Count; i++)
        {
            _fog.GradientStops[i].Offset = stops[i].Offset;
        }
    }

    private void AnimateFog(bool toTarget, Duration duration)
    {
        if (_fog is null)
        {
            return;
        }

        var stops = TypewriterCamera.FogStops(0, 1);
        for (var i = 0; i < stops.Count && i < _fog.GradientStops.Count; i++)
        {
            var alpha = toTarget ? stops[i].Alpha : 1.0;
            var color = Color.FromArgb((byte)Math.Round(alpha * 255), 0, 0, 0);
            _fog.GradientStops[i].BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(color, duration));
        }
    }

    private static bool Near(double value, double target) => !double.IsNaN(target) && Math.Abs(value - target) < 0.5;
}
