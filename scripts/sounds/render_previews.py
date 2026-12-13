"""Ses profillerinin WAV ön izlemeleri: uygulamayı çalıştırmadan karşılaştırmak için.

Kullanım: python scripts/sounds/render_previews.py <çıktı-klasörü>
Oynatıcının yaptığını taklit eder: art arda aynı olmayan varyant, ±%7 düzey ve ±%1,5 perde farkı, en çok 3 eş zamanlı
ses, basılı tutulan tuş tekrarlarında %80 düzey. Ses düzeyi ayarı %60 kabul edilir (gerçek varsayılan %20 daha kısıktır).
"""
import numpy as np, wave, os, sys, glob

SR = 44100
ROOT = os.path.join(os.path.dirname(__file__), '..', '..', 'src', 'GunlukArsiv', 'Sounds')
PROFILES = ['SoftTypewriter', 'Creamy', 'DeepThock', 'SoftAsmr', 'ClassicTypewriter']
GAIN = 0.45 * 0.6 ** 1.5


def load(p):
    w = wave.open(p); return np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float64) / 32768


def script(rng):
    """(saniye, tür, tekrar mı) olayları: normal yazma, hızlı yazma, silme, basılı Backspace, Enter."""
    ev = []; t = 0.4
    def typ(text, base, jit):
        nonlocal t
        for c in text:
            ev.append((t, 'space' if c == ' ' else 'key', False)); t += base + rng.uniform(-jit, jit)
    typ('Bugün kendime küçük bir zaman ayırdım.', 0.19, 0.06)
    t += 0.5; ev.append((t, 'return', False)); t += 0.7
    typ('Hızlı yazarken ritim böyle duyulur', 0.085, 0.025)
    t += 0.4
    for i in range(3): ev.append((t, 'delete', False)); t += 0.28
    t += 0.3; ev.append((t, 'delete', False)); t += 0.5
    for i in range(10): ev.append((t, 'delete', True)); t += 0.034  # basılı Backspace
    t += 0.6; typ('rum.', 0.2, 0.05); t += 0.4; ev.append((t, 'return', False))
    return ev, t + 0.8


def render(profile, rng):
    bank = {k: [load(f) for f in sorted(glob.glob(os.path.join(ROOT, profile, k + '*.wav')))] for k in ('key', 'space', 'delete', 'return')}
    ev, dur = script(rng); out = np.zeros(int(dur * SR) + SR); last = {}; voices = []
    for t, kind, rep in ev:
        vs = bank[kind]; c = rng.integers(len(vs))
        if len(vs) > 1 and c == last.get(kind): c = (c + 1 + rng.integers(len(vs) - 1)) % len(vs)
        last[kind] = c; x = vs[c]
        r = 1 + rng.uniform(-0.015, 0.015); x = np.interp(np.arange(int((len(x) - 1) / r) + 1) * r, np.arange(len(x)), x)
        lvl = GAIN * (0.8 if rep else 1) * rng.uniform(0.93, 1.07)
        s = int(t * SR)
        voices = [v for v in voices if v[1] > s]
        if len(voices) >= 3:  # havuz dolu: en eski ses kesilir
            old = min(voices, key=lambda v: v[0]); out[s:old[1]] = out[s:old[1]] - old[2][s - old[0]:old[1] - old[0]]; voices.remove(old)
        seg = x * lvl; out[s:s + len(seg)] += seg; voices.append((s, s + len(seg), seg))
    return out[:int(dur * SR)]


def save(p, x):
    w = wave.open(p, 'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((np.clip(x, -1, 1) * 32767).round().astype(np.int16).tobytes()); w.close()


if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); allp = []
    for i, p in enumerate(PROFILES):
        x = render(p, np.random.default_rng(3)); save(os.path.join(out, f'{i + 1}-{p}.wav'), x); allp += [x, np.zeros(SR)]
        print(f'{p:18s} {len(x) / SR:4.1f} sn, tepe {20 * np.log10(np.abs(x).max()):5.1f} dBFS')
    save(os.path.join(out, '0-hepsi-art-arda.wav'), np.concatenate(allp))
