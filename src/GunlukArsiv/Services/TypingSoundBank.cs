using System.Collections.Concurrent;
using System.IO;

namespace GunlukArsiv.Services;

/// <summary>Yazma sesi profilleri. Her profil ayrı kayıtlardan ve ayrı işlemeyle üretilmiştir (scripts/sounds).</summary>
public static class TypingSoundProfiles
{
    public const string Default = "SoftTypewriter";

    /// <summary>Ayarlardaki sırayla: varsayılan ilk.</summary>
    public static IReadOnlyList<string> All { get; } = ["SoftTypewriter", "Creamy", "DeepThock", "SoftAsmr", "ClassicTypewriter"];

    /// <summary>Kayıtlı ad tanınmıyorsa varsayılan (büyük/küçük harf duyarsız).</summary>
    public static string Normalize(string? name)
    {
        var trimmed = name.AsSpan().Trim();
        foreach (var profile in All)
        {
            if (trimmed.Equals(profile, StringComparison.OrdinalIgnoreCase))
            {
                return profile; // her tuşta çağrılır: bellek ayırmaz
            }
        }

        return Default;
    }
}

/// <summary>
/// Uygulamaya gömülü yazma sesleri (CC0 kayıtlardan işlenmiş 16 bit, 44,1 kHz, mono WAV; kaynaklar
/// THIRD-PARTY-NOTICES.md). Her profil ilk istendiğinde bir kez belleğe okunur; tuşa basınca diske gidilmez.
/// </summary>
public static class TypingSoundBank
{
    public const int SampleRate = 44100;

    // Lazy: iki iş parçacığı aynı profili aynı anda isterse de dosyalar yalnızca bir kez okunur.
    private static readonly ConcurrentDictionary<string, Lazy<IReadOnlyDictionary<TypingSoundKind, float[][]>>> s_cache = new();

    private static readonly (TypingSoundKind Kind, string Prefix)[] s_kinds =
    [
        (TypingSoundKind.Key, "key"), (TypingSoundKind.Space, "space"), (TypingSoundKind.Delete, "delete"), (TypingSoundKind.Return, "return"),
    ];

    public static IReadOnlyDictionary<TypingSoundKind, float[][]> Load(string profile) =>
        GetOrRead(s_cache, TypingSoundProfiles.Normalize(profile), ReadProfile);

    /// <summary>Her anahtarı bir kez okur. Okuma başarısız olursa kayıt silinir: sonraki istek yeniden dener.</summary>
    internal static T GetOrRead<T>(ConcurrentDictionary<string, Lazy<T>> cache, string key, Func<string, T> read)
    {
        var entry = cache.GetOrAdd(key, k => new Lazy<T>(() => read(k)));
        try
        {
            return entry.Value;
        }
        catch
        {
            cache.TryRemove(new KeyValuePair<string, Lazy<T>>(key, entry)); // yalnızca bu başarısız kaydı sil
            throw;
        }
    }

    /// <summary>En yüksek 50 ms penceresinin RMS düzeyi (dBFS): profiller arası düzey eşitliğini denetlemek için.</summary>
    public static double Loudness(float[] samples)
    {
        var window = SampleRate / 20;
        double sum = 0, best = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            sum += samples[i] * (double)samples[i];
            if (i >= window)
            {
                sum -= samples[i - window] * (double)samples[i - window];
            }

            best = Math.Max(best, sum / window);
        }

        return 10 * Math.Log10(best + 1e-18);
    }

    /// <summary>RMS frekansı (Hz): sesin ne kadar parlak/tiz olduğunun kaba ölçüsü.</summary>
    public static double Brightness(float[] samples)
    {
        double e = 0, d = 0;
        for (var i = 1; i < samples.Length; i++)
        {
            e += samples[i] * (double)samples[i];
            var diff = samples[i] - (double)samples[i - 1];
            d += diff * diff;
        }

        return SampleRate / (2 * Math.PI) * Math.Sqrt(d / Math.Max(e, 1e-18));
    }

    private static IReadOnlyDictionary<TypingSoundKind, float[][]> ReadProfile(string profile)
    {
        var assembly = typeof(TypingSoundBank).Assembly;
        var prefix = $"GunlukArsiv.Sounds.{profile}.";
        var names = assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray();
        var bank = new Dictionary<TypingSoundKind, float[][]>();
        foreach (var (kind, kindPrefix) in s_kinds)
        {
            bank[kind] = names
                .Where(n => n.AsSpan(prefix.Length).StartsWith(kindPrefix, StringComparison.Ordinal)
                            && char.IsDigit(n[prefix.Length + kindPrefix.Length]))
                .Select(n =>
                {
                    using var stream = assembly.GetManifestResourceStream(n)!;
                    return ReadWav(stream);
                })
                .ToArray();
        }

        return bank;
    }

    /// <summary>16 bit PCM mono WAV okur (yalnızca kendi ürettiğimiz dosyalar için; başka biçim reddedilir).</summary>
    internal static float[] ReadWav(Stream stream)
    {
        using var reader = new BinaryReader(stream);
        if (new string(reader.ReadChars(4)) != "RIFF")
        {
            throw new InvalidDataException("WAV değil");
        }

        reader.ReadInt32();
        if (new string(reader.ReadChars(4)) != "WAVE")
        {
            throw new InvalidDataException("WAV değil");
        }

        while (true)
        {
            var id = new string(reader.ReadChars(4));
            var size = reader.ReadInt32();
            if (id == "fmt ")
            {
                var format = reader.ReadInt16();
                var channels = reader.ReadInt16();
                var rate = reader.ReadInt32();
                reader.ReadBytes(6);
                var bits = reader.ReadInt16();
                reader.ReadBytes(size - 16);
                if (format != 1 || channels != 1 || rate != SampleRate || bits != 16)
                {
                    throw new InvalidDataException("Beklenmeyen WAV biçimi");
                }
            }
            else if (id == "data")
            {
                var samples = new float[size / 2];
                for (var i = 0; i < samples.Length; i++)
                {
                    samples[i] = reader.ReadInt16() / 32768f;
                }

                return samples;
            }
            else
            {
                reader.ReadBytes(size + (size & 1));
            }
        }
    }
}
