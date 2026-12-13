namespace GunlukArsiv.Services;

/// <summary>
/// Mekanik daktilo sesleri. Kayıt kullanılmaz: kısa, yumuşak sesler buradaki kodla özgün olarak üretilir (projenin MIT
/// lisansı; telif belirsizliği yok, internet gerekmez). Her ses bir tuşun gövdesine çarpan "tok" bir vuruş, kısa ve
/// alçak geçiren süzgeçten geçmiş bir tık ve harf kolunun silindire değdiği hafif ikinci vuruştan oluşur. Sert, metalik
/// çınlama ve zil yoktur. Aynı (tür, varyant) her seferinde aynı örnekleri verir.
/// </summary>
public static class TypewriterSoundBank
{
    public const int SampleRate = 44100;

    public static int Variants(TypingSoundKind kind) => kind switch
    {
        TypingSoundKind.Key => 6,
        TypingSoundKind.Space => 3,
        TypingSoundKind.Delete => 3,
        TypingSoundKind.Return => 2,
        _ => 0,
    };

    public static float[] Create(TypingSoundKind kind, int variant)
    {
        var rng = new Random(((int)kind * 97) + variant + 11);
        return kind switch
        {
            TypingSoundKind.Key => Key(rng, variant),
            TypingSoundKind.Space => Space(rng),
            TypingSoundKind.Delete => Delete(rng),
            TypingSoundKind.Return => Return(rng),
            _ => [],
        };
    }

    private static float[] Key(Random rng, int variant)
    {
        var s = new float[Samples(0.080 + (variant * 0.003))];
        var tune = 1 + ((rng.NextDouble() - 0.5) * 0.12);
        Click(s, rng, 0, 0.005, 2800 * tune, 3.0);
        Tone(s, 0, 205 * tune, 0.010, 0.22);
        Tone(s, 0, 510 * tune, 0.009, 0.18);
        var platen = 0.009 + (rng.NextDouble() * 0.005); // harf kolu silindire değer
        Click(s, rng, platen, 0.0025, 2200, 1.2);
        Tone(s, platen, 1250 * tune, 0.004, 0.06);
        return Finish(s, 0.90);
    }

    private static float[] Space(Random rng)
    {
        var s = new float[Samples(0.095)];
        var tune = 1 + ((rng.NextDouble() - 0.5) * 0.08);
        Click(s, rng, 0, 0.005, 1800, 2.2);
        Tone(s, 0, 140 * tune, 0.020, 0.45);
        Tone(s, 0, 330 * tune, 0.010, 0.15);
        return Finish(s, 0.68);
    }

    private static float[] Delete(Random rng)
    {
        var s = new float[Samples(0.070)];
        var tune = 1 + ((rng.NextDouble() - 0.5) * 0.08);
        Click(s, rng, 0, 0.002, 2400, 1.6);
        Tone(s, 0, 300 * tune, 0.010, 0.30);
        Click(s, rng, 0.028, 0.002, 2000, 1.1); // geri adım mandalı
        Tone(s, 0.028, 260 * tune, 0.009, 0.20);
        return Finish(s, 0.72);
    }

    private static float[] Return(Random rng)
    {
        var s = new float[Samples(0.380)];
        double[] ratchet = [0, 0.032, 0.062, 0.090];
        for (var i = 0; i < ratchet.Length; i++)
        {
            var at = ratchet[i] + (rng.NextDouble() * 0.003);
            Click(s, rng, at, 0.002, 2400, 1.1 - (i * 0.1));
            Tone(s, at, 900, 0.003, 0.08);
        }

        Slide(s, rng, 0.02, 0.26, 800, 0.16); // satır başına kayan şaryo
        Tone(s, 0.255, 120, 0.030, 0.50);     // yumuşak duruş
        Click(s, rng, 0.255, 0.003, 1500, 0.6);
        return Finish(s, 0.85);
    }

    private static int Samples(double seconds) => (int)(seconds * SampleRate);

    /// <summary>İki kademeli alçak geçiren süzgeçten geçmiş, hızla sönen gürültü: tiz ve sert olmayan tık.</summary>
    private static void Click(float[] s, Random rng, double at, double tau, double cutoff, double amp)
    {
        var start = Samples(at);
        var a = 1 - Math.Exp(-2 * Math.PI * cutoff / SampleRate);
        double y1 = 0, y = 0;
        for (var i = start; i < s.Length; i++)
        {
            var t = (i - start) / (double)SampleRate;
            var env = Math.Exp(-t / tau);
            if (env < 1e-4)
            {
                break;
            }

            y1 += a * ((rng.NextDouble() * 2) - 1 - y1);
            y += a * (y1 - y);
            s[i] += (float)(y * env * amp * 2.2);
        }
    }

    /// <summary>Sönümlü sinüs: tuşun ve gövdenin tok rezonansı.</summary>
    private static void Tone(float[] s, double at, double freq, double tau, double amp)
    {
        var start = Samples(at);
        for (var i = start; i < s.Length; i++)
        {
            var t = (i - start) / (double)SampleRate;
            var env = Math.Exp(-t / tau);
            if (env < 1e-4)
            {
                break;
            }

            s[i] += (float)(Math.Sin(2 * Math.PI * freq * t) * env * amp);
        }
    }

    /// <summary>Yavaşça yükselip sönen, boğuk sürtünme gürültüsü.</summary>
    private static void Slide(float[] s, Random rng, double from, double to, double cutoff, double amp)
    {
        var start = Samples(from);
        var end = Math.Min(Samples(to), s.Length);
        var a = 1 - Math.Exp(-2 * Math.PI * cutoff / SampleRate);
        var y = 0.0;
        for (var i = start; i < end; i++)
        {
            var p = (i - start) / (double)(end - start);
            y += a * ((rng.NextDouble() * 2) - 1 - y);
            s[i] += (float)(y * Math.Sin(Math.PI * p) * amp * 2.5);
        }
    }

    /// <summary>Doğru akımı ayıklar, başı ve sonu yumuşatır (tık sesi olmasın), tepeyi verilen düzeye getirir.</summary>
    private static float[] Finish(float[] s, double peak)
    {
        double prevX = 0, prevY = 0;
        for (var i = 0; i < s.Length; i++)
        {
            var y = s[i] - prevX + (0.995 * prevY);
            prevX = s[i];
            prevY = y;
            s[i] = (float)y;
        }

        var fadeIn = Samples(0.001);
        var fadeOut = Samples(0.010);
        for (var i = 0; i < fadeIn; i++)
        {
            s[i] *= i / (float)fadeIn;
        }

        for (var i = 0; i < fadeOut; i++)
        {
            s[s.Length - 1 - i] *= i / (float)fadeOut;
        }

        var max = s.Max(Math.Abs);
        if (max > 0)
        {
            var k = (float)(peak / max);
            for (var i = 0; i < s.Length; i++)
            {
                s[i] *= k;
            }
        }

        return s;
    }
}
