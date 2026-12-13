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

Daktilo sesleri ve açılış animasyonu sesleri kayıt değildir; `TypewriterSoundBank.cs` ve `StartupSound.cs` içindeki kodla
özgün olarak üretilir (sönümlü sinüsler ve süzülmüş gürültü). Projenin kendi MIT lisansı geçerlidir; üçüncü taraf ses
dosyası veya kütüphanesi yoktur, internet gerekmez. Çalma için Windows'un yerleşik `winmm` (waveOut/PlaySound) API'si kullanılır.
