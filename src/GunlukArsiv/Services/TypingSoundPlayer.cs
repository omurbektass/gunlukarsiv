using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GunlukArsiv.Services;

/// <summary>
/// Daktilo seslerini düşük gecikmeyle çalar. Windows'un yerleşik waveOut arayüzüyle bir kez açılan küçük bir ses havuzu
/// (en fazla <see cref="MaxVoices"/> ses) kullanılır; ek kütüphane yoktur. Sesler açılışta bir kez üretilir, tuşa
/// basınca yalnızca hazır örnekler ses düzeyiyle çarpılıp aygıta yazılır (diske erişim, yeni oynatıcı yok). Havuz
/// doluysa en eski ses kesilir: hızlı yazmada sesler sınırsız üst üste binmez. Aygıt çağrıları (özellikle kesme)
/// birkaç milisaniye sürebildiği için ayrı bir arka plan iş parçacığında yapılır; tuş olayı yalnızca küçük bir kuyruğa
/// istek bırakır, yazı hiç beklemez. Boştayken işlemci kullanılmaz. Aygıt açılamazsa uygulama sessiz sürer.
/// </summary>
public sealed class TypingSoundPlayer : IDisposable
{
    public const int MaxVoices = 3;

    /// <summary>%100'de bile tek sesin tepesi tam ölçeğin altında kalır (yaklaşık -7 dBFS): bozulma olmaz.</summary>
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
    private Dictionary<TypingSoundKind, float[][]>? _bank;
    private readonly ConcurrentQueue<(TypingSoundKind Kind, double Gain, int Generation)> _requests = new();
    private int _generation;
    private readonly SemaphoreSlim _signal = new(0);
    private Thread? _worker;
    private volatile bool _disposed;
    private short[] _scratch = [];
    private long _failedAt;
    private bool _failed;

    public static TypingSoundPlayer Shared { get; } = new();

    public bool IsOpen
    {
        get
        {
            lock (_gate)
            {
                return _voices[0].Handle != IntPtr.Zero;
            }
        }
    }

    public int ActiveVoices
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
                _bank ??= Enum.GetValues<TypingSoundKind>()
                    .Where(k => TypewriterSoundBank.Variants(k) > 0)
                    .ToDictionary(k => k, k => Enumerable.Range(0, TypewriterSoundBank.Variants(k)).Select(v => TypewriterSoundBank.Create(k, v)).ToArray());
                var longest = _bank.Values.SelectMany(v => v).Max(v => v.Length);
                _scratch = new short[longest];
                var format = new WaveFormat
                {
                    wFormatTag = 1, nChannels = 1, nSamplesPerSec = TypewriterSoundBank.SampleRate,
                    nAvgBytesPerSec = TypewriterSoundBank.SampleRate * 2, nBlockAlign = 2, wBitsPerSample = 16,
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
            catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
            {
                Debug.WriteLine(ex);
                CloseVoices();
                _failed = true;
                _failedAt = Stopwatch.GetTimestamp();
            }
        }
    }

    /// <summary>Sesi kuyruğa bırakır ve hemen döner (yazıyı bekletmez).</summary>
    public void Play(TypingSoundKind kind, int volumePercent)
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
        _requests.Enqueue((kind, gain, Volatile.Read(ref _generation)));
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
                    Render(request.Kind, request.Gain, request.Generation);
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

    private void Render(TypingSoundKind kind, double gain, int generation)
    {
        lock (_gate)
        {
            if (generation != _generation)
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

            var samples = Pick(kind);
            var level = gain * (0.92 + (_random.NextDouble() * 0.16)); // çok hafif doğal düzey farkı
            for (var i = 0; i < samples.Length; i++)
            {
                _scratch[i] = (short)Math.Clamp(samples[i] * level * short.MaxValue, short.MinValue, short.MaxValue);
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

            Marshal.Copy(_scratch, 0, voice.Data, samples.Length);
            Marshal.StructureToPtr(new WaveHdr { lpData = voice.Data, dwBufferLength = (uint)(samples.Length * sizeof(short)) }, voice.Header, false);
            voice.Written = waveOutPrepareHeader(voice.Handle, voice.Header, (uint)HeaderSize) == 0
                && waveOutWrite(voice.Handle, voice.Header, (uint)HeaderSize) == 0;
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

    private float[] Pick(TypingSoundKind kind)
    {
        var variants = _bank![kind];
        var choice = _random.Next(variants.Length);
        if (variants.Length > 1 && choice == _lastVariant[(int)kind])
        {
            choice = (choice + 1 + _random.Next(variants.Length - 1)) % variants.Length; // aynı ses art arda gelmez
        }

        _lastVariant[(int)kind] = choice;
        return variants[choice];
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
