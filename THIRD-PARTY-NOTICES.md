# Üçüncü taraf bileşenler / Third-party notices

GünlükArşiv'in kendi kodu MIT lisanslıdır (bkz. `LICENSE`). Uygulamayla birlikte dağıtılan aşağıdaki bileşenler kendi
lisanslarına tabidir. Hepsi değiştirilmeden, uygulamaya gömülü olarak dağıtılır; lisans metinleri kurulum klasöründe
`licenses\fonts\` altındadır (kaynakta `src/GunlukArsiv/Fonts/licenses/`).

## Yazı tipleri (günlük yazı alanı)

Kaynak: Google Fonts deposu, <https://github.com/google/fonts> (yalnızca Regular kesimler).

| Yazı tipi | Lisans | Telif | Türkçe |
|---|---|---|---|
| Courier Prime (varsayılan) | SIL Open Font License 1.1 | © 2015 The Courier Prime Project Authors | Tam |
| Special Elite | Apache License 2.0 | Astigmatic (AOETI) | Tam |
| Cutive Mono | SIL Open Font License 1.1 | © 2012 The Cutive Project Authors | Tam |
| IBM Plex Mono | SIL Open Font License 1.1 | © 2017 IBM Corp. (Ayrılmış ad: "Plex") | Tam |
| Space Mono | SIL Open Font License 1.1 | © 2016 The Space Mono Project Authors | Tam |
| Cutive | SIL Open Font License 1.1 | © 2012 The Cutive Project Authors (Ayrılmış ad: "Cutive") | Tam |

"Tam": Ç ç Ğ ğ İ ı Ö ö Ş ş Ü ü Â â Î î Û û karakterlerinin hepsi fontta var (`JournalFontsTests` her derlemede denetler).
Emoji ve fontta olmayan karakterler için Segoe UI / Segoe UI Emoji kullanılır.

## Sesler

### Yazma sesleri (`src/GunlukArsiv/Sounds/`)

Beş ses profilinin WAV dosyaları aşağıdaki kayıtlardan `scripts/sounds/build_sounds.py` ile işlenerek üretildi: tek tuş
vuruşlarını ayırma, gürültü azaltma, eşitleme (EQ), atak yumuşatma, hafif sıkıştırma, kuyruk kırpma, giriş/çıkış yumuşatma,
düzey eşitleme ve tepe sınırlama. Kaynakların hepsi Freesound'da **CC0 1.0** (kamu malı) lisanslıdır: atıf zorunlu değildir,
yeniden dağıtılabilir; yine de teşekkür olarak listelenir. Lisanslar 13 Aralık 2026'da her kaydın kendi sayfasında denetlendi
(liste: `scripts/sounds/sources.tsv`). İşlenmiş dosyalar da CC0 olarak kabul edilebilir.

| Kayıt | Yazar | Kullanıldığı profil |
|---|---|---|
| [Foley_Object_Typewriter_Keys_&_Return_Mono_NTG4.wav](https://freesound.org/people/Nox_Sound/sounds/550340/) | Nox_Sound | Yumuşak Daktilo, Klasik Daktilo |
| [Thock](https://freesound.org/people/dr19/sounds/703351/) | dr19 | Yumuşak Daktilo (gövde katmanı), Derin ve Tok |
| [Typing on a rainy 75](https://freesound.org/people/Techrul/sounds/815614/) | Techrul | Kremsi, Derin ve Tok |
| [Typing On Keyboard (cherry mx browns)](https://freesound.org/people/Seth_Makes_Sounds/sounds/618064/) | Seth_Makes_Sounds | Yumuşak ASMR |
| [Mechanical keyboard typing sounds](https://freesound.org/people/Reina0613/sounds/709460/) | Reina0613 | Yumuşak ASMR |

### Açılış animasyonu sesi

Kayıt değildir; `StartupSound.cs` içindeki kodla özgün olarak üretilir (projenin MIT lisansı).

Çalma için Windows'un yerleşik `winmm` (waveOut/PlaySound) API'si kullanılır; üçüncü taraf ses kütüphanesi yoktur, internet gerekmez.
