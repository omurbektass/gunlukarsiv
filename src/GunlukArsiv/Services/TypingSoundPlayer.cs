using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace GunlukArsiv.Services;

/// <summary>
/// Yazma seslerini düşük gecikmeyle çalar. Windows'un yerleşik waveOut arayüzüyle bir kez açılan küçük bir ses havuzu
/// (en fazla <see cref="MaxVoices"/> ses) kullanılır; ek kütüphane yoktur. Bütün profillerin sesleri açılışta bir kez
/// belleğe okunur, tuşa basınca yalnızca hazır örnekler ses düzeyiyle çarpılıp aygıta yazılır (diske erişim, yeni
/// oynatıcı yok). Doğal varyasyon açıkken her tuşta başka bir kayıt, çok hafif düzey (±%7) ve perde (±%1,5) farkı
/// kullanılır; kapalıyken her tür hep aynı sesi aynı düzeyde çalar. Basılı tutulan tuşun tekrarları biraz daha kısıktır. Havuz
/// doluysa en eski ses kesilir: hızlı yazmada sesler sınırsız üst üste binmez. Aygıt çağrıları (özellikle kesme)
/// birkaç milisaniye sürebildiği için ayrı bir arka plan iş parçacığında yapılır; tuş olayı yalnızca küçük bir kuyruğa
/// istek bırakır, yazı hiç beklemez. Boştayken işlemci kullanılmaz. Aygıt açılamazsa uygulama sessiz sürer.
/// </summary>
public sealed class TypingSoundPlayer : IDisposable
{
    public const int MaxVoices = 3;

    /// <summary>%100'de bile tek sesin tepesi tam ölçeğin altında kalır (kayıtlar en çok -1 dBFS; yaklaşık -8 dBFS): bozulma olmaz.</summary>
    private const double MaxGain = 0.45;
    private const uint WaveMapper = unchecked((uint)-1);
    private const uint WhdrDone = 0x1;
    private static readonly int FlagsOffset = (int)Marshal.OffsetOf<WaveHdr>(nameof(WaveHdr.dwFlags));
    private static readonly int HeaderSize = Marshal.SizeOf<WaveHdr>();

    private readonly object _gate = new();
    private readonly Random _random = new();
    private readonly Voice[] _voices = new Voice[MaxVoices];
    private readonly int[] _lastVariant = [-1, -1, -1, -1, -1];
    private readonly long[] _lastPlayed = new long[5];
    private const double RepeatLevel = 0.8;
    private const double MaxPitch = 0.015;
    private Dictionary<string, IReadOnlyDictionary<TypingSoundKind, float[][]>>? _banks;
    private readonly ConcurrentQueue<Request> _requests = new();
    private int _generation;
    private readonly SemaphoreSlim _signal = new(0);
    private Thread? _worker;
    private volatile bool _disposed;
    private short[] _scratch = [];
    private long _failedAt;
    private bool _failed;

    public static TypingSoundPlayer Shared { get; } = new();

    // IsOpen ve ActiveVoices yalnızca testler içindir: Open sesleri yüklerken kilidi tuttuğu için arayüzden
    // okunmamalı (arayüz iş parçacığı beklerdi).
    internal bool IsOpen
    {
        get
        {
            lock (_gate)
            {
                return _voices[0].Handle != IntPtr.Zero;
            }
        }
    }

    internal int ActiveVoices
    {
        get
        {
            lock (_gate)
            {
                return _voices.Count(v => v.Handle != IntPtr.Zero && v.Written && !IsDone(v));
            }
        }
    }

    /// <summary>Ses düzeyi yüzdesinden kazanç: kulağa doğal gelen artış için üstel, %0'da tam sessiz.</summary>
    public static double Gain(int volumePercent) =>
        volumePercent <= 0 ? 0 : MaxGain * Math.Pow(Math.Min(volumePercent, 100) / 100.0, 1.5);

    /// <summary>Sesleri üretir ve aygıtı açar; ilk tuşta gecikme olmasın diye arka planda çağrılabilir.</summary>
    public void Open()
    {
        lock (_gate)
        {
            if (_voices[0].Handle != IntPtr.Zero || (_failed && Stopwatch.GetElapsedTime(_failedAt).TotalSeconds < 5))
            {
                return;
            }

            try
            {
                _banks ??= TypingSoundProfiles.All.ToDictionary(p => p, TypingSoundBank.Load);
                var longest = (int)(_banks.Values.SelectMany(b => b.Values).SelectMany(v => v).Max(v => v.Length) / (1 - MaxPitch)) + 2;
                _scratch = new short[longest];
                var format = new WaveFormat
                {
                    wFormatTag = 1, nChannels = 1, nSamplesPerSec = TypingSoundBank.SampleRate,
                    nAvgBytesPerSec = TypingSoundBank.SampleRate * 2, nBlockAlign = 2, wBitsPerSample = 16,
                };
                for (var i = 0; i < MaxVoices; i++)
                {
                    if (waveOutOpen(out var handle, WaveMapper, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
                    {
                        throw new InvalidOperationException("Ses aygıtı açılamadı.");
                    }

                    _voices[i] = new Voice
                    {
                        Handle = handle,
                        Header = Marshal.AllocHGlobal(HeaderSize),
                        Data = Marshal.AllocHGlobal(longest * sizeof(short)),
                    };
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException or IOException)
            {
                Debug.WriteLine(ex);
                CloseVoices();
                _failed = true;
                _failedAt = Stopwatch.GetTimestamp();
            }
        }
    }

    /// <summary>
    /// Aygıtı arka planda açar (ilk tuşta gecikme olmasın). Bu arada <see cref="Close"/> çağrılırsa açmaz: ses hızla
    /// açılıp kapatılınca aygıt açık kalmaz.
    /// </summary>
    public Task OpenAsync()
    {
        var generation = Volatile.Read(ref _generation);
        return Task.Run(() =>
        {
            lock (_gate)
            {
                if (generation == _generation)
                {
                    Open();
                }
            }
        });
    }

    /// <summary>Sesi kuyruğa bırakır ve hemen döner (yazıyı bekletmez). Profil her tuşta okunur: değişiklik anında duyulur.</summary>
    public void Play(TypingSoundKind kind, int volumePercent, string profile = TypingSoundProfiles.Default, bool variation = true, bool repeat = false)
    {
        var gain = Gain(volumePercent);
        if (gain <= 0 || kind == TypingSoundKind.None || _disposed)
        {
            return;
        }

        // Tuş basılı tutulunca (otomatik tekrar) sesler birbirine girmesin.
        var now = Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastPlayed[(int)kind]), now).TotalMilliseconds < 28)
        {
            return;
        }

        Interlocked.Exchange(ref _lastPlayed[(int)kind], now);
        _requests.Enqueue(new Request(kind, gain, TypingSoundProfiles.Normalize(profile), variation, repeat, Volatile.Read(ref _generation)));
        while (_requests.Count > 4 && _requests.TryDequeue(out _))
        {
            // Çok hızlı girişte eski istekler düşer; birikip gecikmeli çalmaz.
        }

        EnsureWorker();
        _signal.Release();
    }

    private void EnsureWorker()
    {
        if (_worker is not null)
        {
            return;
        }

        lock (_gate)
        {
            _worker ??= StartWorker();
        }
    }

    private Thread StartWorker()
    {
        var thread = new Thread(() =>
        {
            while (!_disposed)
            {
                _signal.Wait();
                while (!_disposed && _requests.TryDequeue(out var request))
                {
                    Render(request);
                }
            }
        })
        {
            IsBackground = true,
            Name = "GunlukArsiv daktilo sesi",
            Priority = ThreadPriority.AboveNormal,
        };
        thread.Start();
        return thread;
    }

    private void Render(Request request)
    {
        lock (_gate)
        {
            if (request.Generation != _generation)
            {
                return; // ses bu arada kapatıldı
            }

            var now = Stopwatch.GetTimestamp();
            if (_voices[0].Handle == IntPtr.Zero)
            {
                Open();
                if (_voices[0].Handle == IntPtr.Zero)
                {
                    return;
                }
            }

            var variants = _banks![request.Profile][request.Kind];
            if (variants.Length == 0)
            {
                return;
            }

            var source = variants[ChooseVariant(request.Kind, variants.Length, request.Variation)];
            var level = Level(request.Gain, request.Variation, request.Repeat);
            var ratio = request.Variation ? 1 + ((_random.NextDouble() * 2) - 1) * MaxPitch : 1;
            var count = Math.Min(ResampledLength(source.Length, ratio), _scratch.Length);
            for (var i = 0; i < count; i++)
            {
                _scratch[i] = (short)Math.Clamp(Sample(source, i * ratio) * level * short.MaxValue, short.MinValue, short.MaxValue);
            }

            var index = FreeVoice();
            ref var voice = ref _voices[index];
            if (voice.Written)
            {
                if (!IsDone(voice))
                {
                    waveOutReset(voice.Handle); // havuz dolu: en eski ses kesilir
                }

                waveOutUnprepareHeader(voice.Handle, voice.Header, (uint)HeaderSize);
            }

            Marshal.Copy(_scratch, 0, voice.Data, count);
            Marshal.StructureToPtr(new WaveHdr { lpData = voice.Data, dwBufferLength = (uint)(count * sizeof(short)) }, voice.Header, false);
            voice.Written = false;
            if (waveOutPrepareHeader(voice.Handle, voice.Header, (uint)HeaderSize) == 0)
            {
                voice.Written = waveOutWrite(voice.Handle, voice.Header, (uint)HeaderSize) == 0;
                if (!voice.Written)
                {
                    waveOutUnprepareHeader(voice.Handle, voice.Header, (uint)HeaderSize); // yazılamayan başlık hazır kalmasın
                }
            }
            voice.Started = now;
        }
    }

    /// <summary>Aygıtı kapatır (ses kapatılınca ve uygulama kapanırken).</summary>
    public void Close()
    {
        lock (_gate)
        {
            _generation++;
            _requests.Clear();
            CloseVoices();
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _signal.Release();
        Close();
    }

    /// <summary>Varyasyon açıkken rastgele ama art arda aynı olmayan kayıt; kapalıyken hep ilk kayıt.</summary>
    internal int ChooseVariant(TypingSoundKind kind, int count, bool variation)
    {
        if (!variation || count <= 1)
        {
            return 0;
        }

        var choice = _random.Next(count);
        if (choice == _lastVariant[(int)kind])
        {
            choice = (choice + 1 + _random.Next(count - 1)) % count; // aynı ses art arda gelmez
        }

        _lastVariant[(int)kind] = choice;
        return choice;
    }

    internal double Level(double gain, bool variation, bool repeat) =>
        gain * (repeat ? RepeatLevel : 1) * (variation ? 0.93 + (_random.NextDouble() * 0.14) : 1);

    /// <summary>Doğrusal aradeğerlemeyle çok hafif perde değişimi (ratio &gt; 1 tizleştirir ve kısaltır).</summary>
    internal static float[] Resample(float[] source, double ratio)
    {
        var result = new float[ResampledLength(source.Length, ratio)];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = Sample(source, i * ratio);
        }

        return result;
    }

    private static int ResampledLength(int length, double ratio) => (int)((length - 1) / ratio) + 1;

    private static float Sample(float[] source, double position)
    {
        var index = (int)position;
        if (index >= source.Length - 1)
        {
            return source[^1];
        }

        var t = (float)(position - index);
        return source[index] + ((source[index + 1] - source[index]) * t);
    }

    private int FreeVoice()
    {
        var oldest = 0;
        for (var i = 0; i < _voices.Length; i++)
        {
            if (!_voices[i].Written || IsDone(_voices[i]))
            {
                return i;
            }

            if (_voices[i].Started < _voices[oldest].Started)
            {
                oldest = i;
            }
        }

        return oldest;
    }

    private static bool IsDone(Voice voice) => (Marshal.ReadInt32(voice.Header, FlagsOffset) & WhdrDone) != 0;

    private void CloseVoices()
    {
        for (var i = 0; i < _voices.Length; i++)
        {
            ref var voice = ref _voices[i];
            if (voice.Handle != IntPtr.Zero)
            {
                waveOutReset(voice.Handle);
                if (voice.Written)
                {
                    waveOutUnprepareHeader(voice.Handle, voice.Header, (uint)HeaderSize);
                }

                waveOutClose(voice.Handle);
            }

            if (voice.Header != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(voice.Header);
            }

            if (voice.Data != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(voice.Data);
            }

            voice = default;
        }
    }

    private readonly record struct Request(TypingSoundKind Kind, double Gain, string Profile, bool Variation, bool Repeat, int Generation);

    private struct Voice
    {
        public IntPtr Handle;
        public IntPtr Header;
        public IntPtr Data;
        public bool Written;
        public long Started;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHdr
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public IntPtr lpNext;
        public IntPtr reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public int nSamplesPerSec;
        public int nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [DllImport("winmm.dll")]
    private static extern int waveOutOpen(out IntPtr phwo, uint uDeviceID, ref WaveFormat pwfx, IntPtr dwCallback, IntPtr dwInstance, uint fdwOpen);

    [DllImport("winmm.dll")]
    private static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

    [DllImport("winmm.dll")]
    private static extern int waveOutUnprepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

    [DllImport("winmm.dll")]
    private static extern int waveOutWrite(IntPtr hwo, IntPtr pwh, uint cbwh);

    [DllImport("winmm.dll")]
    private static extern int waveOutReset(IntPtr hwo);

    [DllImport("winmm.dll")]
    private static extern int waveOutClose(IntPtr hwo);
}
