namespace GunlukArsiv.Helpers;

/// <summary>
/// Açılış animasyonunun zaman çizelgesi (ms). Harfler G ü n l ü k A r ş i v sırasıyla, eşit olmayan, doğal bir daktilo
/// ritmiyle yazılır; "A" öncesindeki kısa duraksama büyük harf için Shift'e uzanmayı andırır.
/// </summary>
public static class StartupTimeline
{
    private static readonly double[] LetterGaps = [95, 90, 115, 95, 100, 135, 95, 105, 95, 105];

    /// <summary>Açılış katmanı ve imleç görünür olur.</summary>
    public static readonly TimeSpan CursorAppear = TimeSpan.FromMilliseconds(150);

    /// <summary>Her harfin göründüğü an.</summary>
    public static readonly IReadOnlyList<TimeSpan> LetterTimes = BuildLetterTimes();

    /// <summary>İmlecin hareket süresi (bir sonraki harfin yerine).</summary>
    public static readonly TimeSpan CursorStep = TimeSpan.FromMilliseconds(55);

    public static readonly TimeSpan CursorFade = TimeSpan.FromMilliseconds(150);

    public static readonly TimeSpan BookStart = TimeSpan.FromMilliseconds(1250);
    public static readonly TimeSpan BookDuration = TimeSpan.FromMilliseconds(450);
    public static readonly TimeSpan BookmarkStart = TimeSpan.FromMilliseconds(1700);
    public static readonly TimeSpan BookmarkDuration = TimeSpan.FromMilliseconds(220);

    /// <summary>Tamamlanan logotype kısa süre ekranda kaldıktan sonra katman solmaya başlar.</summary>
    public static readonly TimeSpan FadeStart = TimeSpan.FromMilliseconds(2070);
    public static readonly TimeSpan FadeDuration = TimeSpan.FromMilliseconds(280);
    public static readonly TimeSpan Total = FadeStart + FadeDuration;

    /// <summary>Esc veya bir tuşla atlanınca katmanın solma süresi.</summary>
    public static readonly TimeSpan SkipFade = TimeSpan.FromMilliseconds(180);

    /// <summary>Hareket azaltma: tamamlanmış logo belirir, kısa süre durur, solar.</summary>
    public static readonly TimeSpan ReducedFadeIn = TimeSpan.FromMilliseconds(200);
    public static readonly TimeSpan ReducedHoldEnd = TimeSpan.FromMilliseconds(650);
    public static readonly TimeSpan ReducedTotal = ReducedHoldEnd + FadeDuration;

    private static List<TimeSpan> BuildLetterTimes()
    {
        var times = new List<TimeSpan> { CursorAppear + TimeSpan.FromMilliseconds(60) };
        foreach (var gap in LetterGaps)
        {
            times.Add(times[^1] + TimeSpan.FromMilliseconds(gap));
        }

        return times;
    }

    /// <summary>
    /// Açılış seslerinin zamanları. Tam animasyonda her harfe bir tuş vuruşu, kitap çizgisinde hışırtı, ayraçta oturma sesi.
    /// Hareket azaltmada (logo bir anda solarak belirir) aynı sesler kısa solmaya sığdırılır: bir vuruş, hışırtı, oturma.
    /// </summary>
    public static IReadOnlyList<(TimeSpan At, StartupSoundCue Cue)> SoundCues(bool reducedMotion)
    {
        if (reducedMotion)
        {
            return
            [
                (TimeSpan.Zero, StartupSoundCue.Key),
                (TimeSpan.FromMilliseconds(90), StartupSoundCue.Sweep),
                (TimeSpan.FromMilliseconds(430), StartupSoundCue.Settle),
            ];
        }

        var cues = LetterTimes.Select(t => (t, StartupSoundCue.Key)).ToList();
        cues.Add((BookStart, StartupSoundCue.Sweep));
        cues.Add((BookmarkStart + TimeSpan.FromMilliseconds(120), StartupSoundCue.Settle));
        return cues;
    }
}

public enum StartupSoundCue
{
    Key,
    Sweep,
    Settle,
}
