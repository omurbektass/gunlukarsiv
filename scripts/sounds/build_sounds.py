"""GünlükArşiv yazma sesleri: CC0 kayıtlardan ses profillerini üretir.

Kullanım:  python scripts/sounds/build_sounds.py <kaynak-wav-klasörü> [--demo <klasör>]
Kaynaklar: scripts/sounds/sources.tsv (Freesound, CC0 1.0). Her kayıt <id>.wav olarak (44.1 kHz mono) verilmelidir:
  ffmpeg -i <id>-hq.mp3 -ac 1 -ar 44100 <id>.wav   (Freesound ön izleme dosyası, aynı CC0 lisansı)
Çıktı: src/GunlukArsiv/Sounds/<Profil>/{key,space,return,delete}NN.wav (16 bit, 44.1 kHz, mono).
İşleme: tek tuş vuruşlarını bulma, gürültü azaltma (spektral çıkarma), EQ, atak yumuşatma, hafif sıkıştırma, kuyruk
kırpma, tık önleyen giriş/çıkış, algılanan düzey eşitleme ve tepe sınırlama. Yalnızca numpy gerekir.
"""
import numpy as np, wave, os, sys, json

SR = 44100
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'src', 'GunlukArsiv', 'Sounds')
rng = np.random.default_rng(7)


def load(p):
    w = wave.open(p)
    return np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float64) / 32768


def save(p, x):
    os.makedirs(os.path.dirname(p), exist_ok=True)
    w = wave.open(p, 'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((np.clip(x, -1, 1) * 32767).round().astype(np.int16).tobytes()); w.close()


def eq(x, hp=None, lp=None, bands=()):
    """Sıfır fazlı FFT eşitleyici. bands: (merkez Hz, kazanç dB, genişlik oktav) veya ('shelf', Hz, dB)."""
    n = len(x); m = 1 << int(np.ceil(np.log2(n + 4096)))
    X = np.fft.rfft(np.pad(x, (0, m - n))); f = np.fft.rfftfreq(m, 1 / SR); g = np.ones_like(f)
    if hp: g *= 1 / np.sqrt(1 + (hp / np.maximum(f, 1e-3)) ** 4)
    if lp: g *= 1 / np.sqrt(1 + (f / lp) ** 4)
    lf = np.log2(np.maximum(f, 1) )
    for b in bands:
        if b[0] == 'shelf':  # yüksek raf
            _, fc, db = b; g *= 10 ** (db / 20 / (1 + (fc / np.maximum(f, 1)) ** 2))
        elif b[0] == 'low':
            _, fc, db = b; g *= 10 ** (db / 20 / (1 + (np.maximum(f, 1) / fc) ** 2))
        else:
            fc, db, bw = b; g *= 10 ** (db / 20 * np.exp(-0.5 * ((lf - np.log2(fc)) / (bw / 2)) ** 2))
    return np.fft.irfft(X * g, m)[:n]


def env_db(x, ms=3):
    fr = max(1, int(ms / 1000 * SR)); n = len(x) // fr
    return 20 * np.log10(np.sqrt(np.mean(x[:n * fr].reshape(n, fr) ** 2, axis=1)) + 1e-9), fr


def noise_profile(x):
    """Kaydın en sessiz bölümlerinden frekansa göre gürültü büyüklüğü."""
    n = 1024; hop = 512; frames = [x[s:s + n] * np.hanning(n) for s in range(0, len(x) - n, hop)]
    e = np.array([np.sum(f ** 2) for f in frames]); quiet = np.argsort(e)[:max(8, len(e) // 6)]
    return np.median([np.abs(np.fft.rfft(frames[i])) for i in quiet], axis=0)


def denoise(seg, prof, k=1.6):
    n = 1024; hop = 256; w = np.sqrt(np.hanning(n + 1)[:-1])
    pad = np.pad(seg, (n, n)); out = np.zeros_like(pad); norm = np.zeros_like(pad)
    for s in range(0, len(pad) - n, hop):
        F = np.fft.rfft(pad[s:s + n] * w); mag = np.abs(F)
        new = np.maximum(mag - k * prof, 0.06 * mag)
        out[s:s + n] += np.fft.irfft(F * new / (mag + 1e-12), n) * w; norm[s:s + n] += w ** 2
    return (out / np.maximum(norm, 1e-6))[n:n + len(seg)]


def onsets(x):
    h = eq(x, hp=250); db, fr = env_db(h); floor = np.percentile(db, 20); res = []; last = -99
    for i in range(10, len(db)):
        if db[i] - db[i - 10:i].min() > 14 and db[i] > floor + 22 and i - last > 25:
            res.append(i * fr); last = i
    return res


def hits(src_id, folder, maxlen=0.26):
    """Yalıtık vuruşlar: (başlangıç, kesit, ölçüler)."""
    x = eq(load(os.path.join(folder, f'{src_id}.wav')), hp=60); prof = noise_profile(x); on = onsets(x); out = []
    for i, o in enumerate(on):
        prv = on[i - 1] if i else -SR; nxt = on[i + 1] if i + 1 < len(on) else len(x)
        if o - prv < 0.10 * SR or o < 0.06 * SR: continue
        pre = int(0.004 * SR); end = min(o + int(maxlen * SR), nxt - int(0.006 * SR), len(x))
        noise = 20 * np.log10(np.sqrt(np.mean(x[o - int(0.05 * SR):o - pre] ** 2)) + 1e-9)
        seg = denoise(x[o - pre:end], prof)
        db, fr = env_db(seg); pk = db.max(); ip = int(db.argmax())
        thr = max(pk - 36, noise + 3)
        quiet = db < thr; run = int(0.025 * SR / fr); cut = None  # 25 ms sessizlik: bırakma (keyup) sesi korunur
        for j in range(ip, len(db) - run):
            if quiet[j:j + run].all(): cut = j; break
        if cut is None: continue
        seg = seg[:cut * fr + int(0.004 * SR)]
        if len(seg) < 0.03 * SR or pk - noise < 24: continue
        X = np.abs(np.fft.rfft(seg * np.hanning(len(seg)))) ** 2; f = np.fft.rfftfreq(len(seg), 1 / SR)
        out.append(dict(src=src_id, at=o, seg=seg, snr=pk - noise, ms=len(seg) / SR * 1000,
                        cent=float((X * f).sum() / X.sum())))
    return out


def shape(x, attack_ms=0.0, comp=0.0, max_ms=150, fade_ms=12):
    """Atak yumuşatma, hafif sıkıştırma, kuyruk sınırı ve tık önleyen giriş/çıkış."""
    x = x[:int(max_ms / 1000 * SR)].copy()
    if attack_ms:
        a = int(attack_ms / 1000 * SR); p = int(np.argmax(np.abs(x)))
        ramp = np.ones(len(x)); s = max(0, p - a // 3)
        ramp[s:s + a] = 0.55 + 0.45 * (np.arange(min(a, len(x) - s)) / a) ** 0.7
        x *= ramp
    if comp:
        db, fr = env_db(x, 2); e = np.repeat(db, fr); e = np.pad(e, (0, len(x) - len(e)), 'edge')
        over = np.maximum(e - (db.max() - 10), 0); x *= 10 ** (-over * comp / 20)
    fi = int(0.0015 * SR); fo = min(int(fade_ms / 1000 * SR), len(x) // 3)
    x[:fi] *= np.sin(np.linspace(0, np.pi / 2, fi)) ** 2
    x[-fo:] *= np.cos(np.linspace(0, np.pi / 2, fo)) ** 2
    return x


def loud(x):
    """Algılanan düzey: en yüksek 50 ms penceresinin ağırlıklı RMS'i (çok düşük ve çok yüksek frekansların etkisi azaltılmış)."""
    y = eq(x, hp=150, lp=6000) ** 2; w = int(0.05 * SR)
    if len(y) <= w: return 10 * np.log10(np.mean(y) + 1e-18)
    c = np.convolve(y, np.ones(w) / w, 'valid')
    return 10 * np.log10(c.max() + 1e-18)


def finish(x, target_db):
    """Düzey eşitleme + yumuşak tepe sınırlama; sınırlamadan sonra düzey yeniden hedefe çekilir."""
    x = x * 10 ** ((target_db - loud(x)) / 20)
    pk = np.abs(x).max()
    if pk > 0.7:
        x = np.tanh(x / pk * 1.5) / np.tanh(1.5) * pk
        x = x * 10 ** ((target_db - loud(x)) / 20)
    pk = np.abs(x).max()
    if pk > 0.89: x *= 0.89 / pk  # en çok -1 dBFS
    return x


def ring_db(seg):
    """Vuruştan sonra 1-8 kHz arasında öne çıkan tonal çınlama (metalik ping) düzeyi."""
    t = seg[int(0.03 * SR):]
    if len(t) < 1024: return 0.0
    X = np.abs(np.fft.rfft(t * np.hanning(len(t)))); f = np.fft.rfftfreq(len(t), 1 / SR); m = (f > 1000) & (f < 8000)
    d = 20 * np.log10(X[m] + 1e-9); return float((d - np.convolve(d, np.ones(31) / 31, 'same')).max())


def pick(cands, n, center=None, used=()):
    c = [h for h in cands if id(h) not in used and ring_db(h['seg']) < 14]
    if center is None: center = np.median([h['cent'] for h in c])
    c = sorted(c, key=lambda h: abs(np.log2(h['cent'] / center)))[:max(n + 6, int(n * 1.6))]
    return sorted(c, key=lambda h: -h['snr'])[:n]


def layer(a, b, gain_db, offset_ms=0):
    o = int(offset_ms / 1000 * SR); n = max(len(a), len(b) + o); y = np.zeros(n)
    y[:len(a)] += a; y[o:o + len(b)] += b * 10 ** (gain_db / 20); return y


def resample(x, ratio):
    """Çok hafif perde değişimi (ratio > 1 tizleştirir)."""
    n = int(len(x) / ratio); return np.interp(np.arange(n) * ratio, np.arange(len(x)), x)


def nox_parts(folder):
    """550340 (Nox_Sound, stüdyo daktilo foley): 6 vuruş, 6 bırakma sesi ve satır başı."""
    x = eq(load(os.path.join(folder, '550340.wav')), hp=60)
    prof = noise_profile(x[:int(6.7 * SR)])
    db, fr = env_db(x, 5); strikes, releases = [], []
    peaks = [i for i in range(1, len(db) - 1) if db[i] > -22 and db[i] >= db[i - 1] and db[i] >= db[i + 1] and i * fr < 6.6 * SR]
    keep = []
    for i in peaks:
        if not keep or i * fr - keep[-1] > 0.5 * SR: keep.append(i * fr)
    for pk in keep:
        p = pk + int(np.argmax(np.abs(x[pk - fr:pk + fr]))) - fr
        strikes.append(denoise(x[p - int(0.012 * SR):p + int(0.095 * SR)], prof))
        w = x[p + int(0.09 * SR):p + int(0.26 * SR)]; q = p + int(0.09 * SR) + int(np.argmax(np.abs(w)))
        releases.append(denoise(x[q - int(0.008 * SR):q + int(0.06 * SR)], prof))
    ret = denoise(x[int(6.74 * SR):int(7.30 * SR)], prof)
    return strikes, releases, ret


PROFILES = {}


def build(folder):
    tw = hits('360603', folder); rainy = hits('815614', folder); thock = hits('703351', folder)
    brown = hits('618064', folder) + hits('709460', folder)
    nox = nox_parts(folder)
    report = {}
    for name in ['SoftTypewriter', 'ClassicTypewriter', 'Creamy', 'DeepThock', 'SoftAsmr']:
        if name in ('ClassicTypewriter', 'SoftTypewriter'):
            sounds = typewriter(name, *nox, thock)
            target = -21.0
        else:
            sounds = keyboard(name, rainy, thock, brown)
            target = -21.0 if name != 'SoftAsmr' else -22.5
        out = os.path.join(OUT, name)
        for k, v in sounds.items(): save(os.path.join(out, k + '.wav'), v)
        report[name] = {k: dict(ms=round(len(v) / SR * 1000), peak_db=round(20 * np.log10(np.abs(v).max()), 1),
                                loud_db=round(loud(v), 1)) for k, v in sounds.items()}
    json.dump(report, open(os.path.join(os.path.dirname(__file__), 'report.json'), 'w'), indent=1)
    return report


def typewriter(name, strikes, releases, ret, thock):
    soft = name == 'SoftTypewriter'; target = -21.0; out = {}
    if soft:
        tone = lambda s: shape(eq(s, hp=90, lp=4200, bands=[(240, 3.5, 1.4), (1800, -2, 1.2), ('shelf', 2500, -5)]),
                               attack_ms=2.5, comp=0.45, max_ms=105, fade_ms=22)
        body = [eq(h['seg'], hp=80, lp=1400) for h in sorted(thock, key=lambda h: -h['snr'])[:4]]
    else:
        tone = lambda s: shape(eq(s, hp=110, lp=9000, bands=[(3500, -2.5, 1.2), ('shelf', 6500, -4), (400, 1.5, 1.5)]),
                               attack_ms=0.8, comp=0.3, max_ms=105, fade_ms=16)
        body = None
    def b(s, i, g=-10):
        return s if body is None else layer(s, body[i % len(body)], g, 4)
    ratios = [1.0, 0.975, 1.02, 0.99, 1.012, 0.985]
    k = 0
    for j, r in enumerate((1.0, 0.97)):
        for i, s in enumerate(strikes):
            if k >= 10: break
            out[f'key{k + 1:02d}'] = finish(tone(b(resample(s, r * ratios[(i + j) % 6]), i + j)), target); k += 1
    for i in range(3):  # boşluk: daha derin, daha dolgun
        s = eq(resample(strikes[(i * 2 + 1) % len(strikes)], 0.90 - 0.02 * i), bands=[('low', 320, 4), ('shelf', 3500, -4)])
        out[f'space{i + 1:02d}'] = finish(tone(b(s, i + 1, -7)), target + 0.5)
    for i in range(4):  # silme: tuşun yumuşak geri dönüşü (bırakma sesi) + hafif vuruş
        rel = releases[i % len(releases)]; st = eq(strikes[(i + 3) % len(strikes)], lp=2500) * 0.28
        s = layer(rel, st, 0, 0)
        out[f'delete{i + 1:02d}'] = finish(shape(tone(s), max_ms=80, fade_ms=14), target - 2.5)
    r = ret.copy()
    if soft: r = eq(r, lp=3500, bands=[('low', 300, 3)])
    for i, g in enumerate((1.0, 0.97)):
        s = resample(r, g)
        out[f'return{i + 1:02d}'] = finish(shape(eq(s, hp=90, lp=7000 if not soft else 3500, bands=[('shelf', 5000, -4)]),
                                                attack_ms=2.0, comp=0.4, max_ms=360, fade_ms=90), target + 0.5)
    return out


def keyboard(name, rainy, thock, brown):
    out = {}
    if name == 'Creamy':
        src = [h for h in rainy if 450 < h['cent'] < 2200]
        proc = lambda s, m=135: shape(eq(s, hp=170, lp=6500, bands=[(750, 3, 1.4), (2800, -2, 1.2), ('shelf', 5000, -4), (120, -4, 1)]),
                                      attack_ms=1.2, comp=0.4, max_ms=m, fade_ms=18)
        target = -21.0
    elif name == 'DeepThock':
        src = sorted(rainy, key=lambda h: h['cent'])[:18] + thock
        proc = lambda s, m=120: shape(eq(s, hp=135, lp=5500, bands=[(260, 1.5, 1.2), (1000, 3.5, 1.3), ('shelf', 3000, -5)]),
                                      comp=0.35, max_ms=m, fade_ms=16)
        target = -21.0
    else:
        src = brown
        proc = lambda s, m=100: shape(eq(s, hp=120, lp=4200, bands=[('shelf', 2000, -6), (600, 1.5, 1.5)]),
                                      attack_ms=3.0, comp=0.5, max_ms=m, fade_ms=20)
        target = -22.5
    keys = pick(src, 10, center=None if name != 'DeepThock' else 520)
    used = {id(h) for h in keys}; rest = [h for h in src if id(h) not in used]
    mc = np.median([h['cent'] for h in keys])
    spaces = pick(rest, 3, center=mc * 0.75)
    used |= {id(h) for h in spaces}; rest = [h for h in src if id(h) not in used]
    dels = sorted([h for h in rest if h['ms'] < np.median([r['ms'] for r in rest]) + 5], key=lambda h: -h['snr'])[:3]
    used |= {id(h) for h in dels}; rest = [h for h in src if id(h) not in used]
    for i, h in enumerate(keys):
        out[f'key{i + 1:02d}'] = finish(proc(h['seg']), target)
    for i, h in enumerate(spaces):
        out[f'space{i + 1:02d}'] = finish(proc(eq(h['seg'], hp=140, bands=[(380, 2.5, 1.2), ('shelf', 4000, -3)])), target + 0.5)
    for i, h in enumerate(dels):
        out[f'delete{i + 1:02d}'] = finish(shape(proc(eq(h['seg'], bands=[('low', 250, -3)])), max_ms=85, fade_ms=14), target - 2.5)
    land = pick(rest, 2, center=mc * 0.7)
    for i, h in enumerate(land):  # satır geçişi: hafif ön tık + dolgun iniş, zil yok
        pre = eq(keys[(i + 4) % len(keys)]['seg'], lp=3000) * 0.35
        s = layer(pre, eq(h['seg'], bands=[('low', 280, 3)]), 0, 55)
        out[f'return{i + 1:02d}'] = finish(shape(proc(s, 300), max_ms=300, fade_ms=40), target + 0.5)
    return out


if __name__ == '__main__':
    r = build(sys.argv[1])
    for name, v in r.items():
        ks = [x for k, x in v.items() if not k.startswith('_')]
        print(f"{name:18s} {len(ks)} ses, tepe en yüksek {max(x['peak_db'] for x in ks)} dBFS, "
              f"düzey {min(x['loud_db'] for x in ks)}..{max(x['loud_db'] for x in ks)} dB, süre {min(x['ms'] for x in ks)}-{max(x['ms'] for x in ks)} ms")
