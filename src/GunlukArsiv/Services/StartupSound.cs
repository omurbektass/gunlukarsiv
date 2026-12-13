using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using GunlukArsiv.Helpers;

namespace GunlukArsiv.Services;

/// <summary>
/// Açılış animasyonunun çok hafif sesleri. Ses dosyası kullanılmaz; kısa dalga biçimleri ilk kullanımda bellekte üretilir
/// (lisans sorunu yok). Windows'un PlaySound işleviyle, sistemin genel ses düzeyine uyarak çalınır.
/// </summary>
internal static class StartupSound
{
    private const int SampleRate = 22050;
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndMemory = 0x0004;

    // PlaySound(SND_MEMORY | SND_ASYNC) çalarken belleği okur: tamponlar uygulama boyunca sabitlenir (yalnızca ~30 KB).
    private static readonly Lazy<GCHandle> Key = new(() => Pin(Render(Seconds(StartupSoundCue.Key), KeyClick)));
    private static readonly Lazy<GCHandle> Sweep = new(() => Pin(Render(Seconds(StartupSoundCue.Sweep), PaperSweep)));
    private static readonly Lazy<GCHandle> Settle = new(() => Pin(Render(Seconds(StartupSoundCue.Settle), SoftSettle)));

    private static double Seconds(StartupSoundCue cue) => StartupTimeline.CueDuration(cue).TotalSeconds;

    private static readonly double SweepSeconds = Seconds(StartupSoundCue.Sweep);

    /// <summary>Ses dalgalarını önceden üretir; böylece ilk tık animasyonla aynı anda çalar.</summary>
    public static void Prepare()
    {
        _ = Key.Value;
        _ = Sweep.Value;
        _ = Settle.Value;
    }

    public static void PlayKey() => Play(Key);

    public static void PlaySweep() => Play(Sweep);

    public static void PlaySettle() => Play(Settle);

    private static void Play(Lazy<GCHandle> sound)
    {
        try
        {
            PlaySound(sound.Value.AddrOfPinnedObject(), IntPtr.Zero, SndMemory | SndAsync | SndNoDefault);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex); // ses çalınamazsa animasyon sessiz sürer
        }
    }

    private static GCHandle Pin(byte[] wav) => GCHandle.Alloc(wav, GCHandleType.Pinned);

    /// <summary>Daktilo tuşu: kısa, kuru bir tık ve altında hafif bir tok ses.</summary>
    private static double KeyClick(double t, Random noise) =>
        ((noise.NextDouble() * 2 - 1) * 0.20 * Math.Exp(-t / 0.0035)) + (Math.Sin(2 * Math.PI * 150 * t) * 0.16 * Math.Exp(-t / 0.010));

    /// <summary>Kitap çizgisi: çok kısık, yumuşak bir kâğıt hışırtısı.</summary>
    private static double PaperSweep(double t, Random noise)
    {
        var envelope = Math.Pow(Math.Sin(Math.PI * t / SweepSeconds), 2);
        return (noise.NextDouble() * 2 - 1) * 0.045 * envelope;
    }

    /// <summary>Ayraç: yerine oturan hafif, yumuşak bir tık.</summary>
    private static double SoftSettle(double t, Random noise) =>
        (Math.Sin(2 * Math.PI * 480 * t) * 0.10 * Math.Exp(-t / 0.018)) + ((noise.NextDouble() * 2 - 1) * 0.05 * Math.Exp(-t / 0.002));

    /// <summary>16 bit, tek kanallı PCM WAV üretir; hışırtı için gürültü tek kutuplu alçak geçiren süzgeçten geçer.</summary>
    private static byte[] Render(double seconds, Func<double, Random, double> sample)
    {
        var count = (int)(seconds * SampleRate);
        var noise = new Random(7);
        using var stream = new MemoryStream(44 + (count * 2));
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + (count * 2));
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(count * 2);
        var smooth = 0.0;
        for (var i = 0; i < count; i++)
        {
            smooth += (sample((double)i / SampleRate, noise) - smooth) * 0.35;
            writer.Write((short)Math.Clamp(smooth * short.MaxValue, short.MinValue, short.MaxValue));
        }

        writer.Flush();
        return stream.ToArray();
    }

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW")]
    private static extern bool PlaySound(IntPtr sound, IntPtr module, uint flags);
}
