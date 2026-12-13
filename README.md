<p align="center">
  <img src="src/GunlukArsiv/Assets/logo.png" width="96" alt="GunlukArsiv logosu" />
</p>

<h1 align="center">GunlukArsiv</h1>

<p align="center">
  Ücretsiz, açık kaynak, internetsiz çalışan, sade bir Windows günlük tutma uygulaması.<br/>
  Günlükleriniz her zaman sizin: Not Defteri ile açabileceğiniz düz <b>TXT</b> dosyaları.
</p>

<p align="center"><a href="README.en.md">English</a></p>

![Açık tema](docs/screenshots/02-yazilmis-gunluk-light.png)

## Neden GunlukArsiv?

- **Hesap yok, abonelik yok, reklam yok.** Telemetri veya analitik içermez. Varsayılan olarak internete hiç bağlanmaz.
- **İsteğe bağlı güncelleme bildirimi ve otomatik güncelleme.** Ayarlardan açarsanız yeni sürüm çıktığında haber verir;
  isterseniz yeni sürümü kendisi indirip kurar (ikisi de varsayılan kapalı).
- **Açar açmaz yazın.** Uygulama bugünün günlüğüyle açılır; hiçbir düğmeye basmanız gerekmez.
- **Veri kaybına karşı tasarlandı.** Yazmayı bıraktıktan 750 ms sonra otomatik, atomik kayıt.
- **Kilitlenme yok.** Günlükler standart, şifrelenmemiş UTF-8 TXT dosyalarıdır; uygulamayı kaldırsanız da dosyalarınız kalır.

## Özellikler

| | |
|---|---|
| ✍️ Yazma | Bugünün günlüğü otomatik açılır, kelime/karakter sayacı, Türkçe karakter ve emoji desteği, “Bugün nasıl geçti?” yer tutucusu |
| 💾 Kayıt | 750 ms sonra otomatik kayıt, Ctrl+S, kapanırken ve gün değiştirirken kayıt, atomik yazma, hata durumunda yazı kaybolmaz |
| 🗂️ Arşiv | Yıl/aya göre gruplu, yeniden eskiye sıralı liste; yalnızca yazılmış günler listelenir |
| 🔎 Arama | Tarihe (`13 aralık`, `2026-12`, `13.12.2026`), içeriğe ve kelimeye göre; tam kelime için `"tırnak"` |
| ✏️ Düzenleme | Geçmiş günlükleri düzenleme, onaylı silme (Geri Dönüşüm Kutusu'na), tek günlüğü dışa aktarma |
| 🎨 Görünüm | Açık / koyu / sistem teması, daktilo karakterli gömülü yazı tipleri (varsayılan Courier Prime), yazı boyutu, satır aralığı, açılır-kapanır kenar menüsü |
| 🔊 Yazma sesleri | Yazarken yumuşak, dokunsal tuş sesleri; beş ses profili (Yumuşak Daktilo, Kremsi, Derin ve Tok, Yumuşak ASMR, Klasik Daktilo), ses seviyesi, doğal varyasyon, Enter/Space/silme seslerini ayrı kapatma ve ayarlarda ses deneme alanı |
| 🎯 Odak modu | F11 ile tam ekran, dikkat dağıtmayan yazma |
| ⌨️ Daktilo modu | Yazarken görünüm akıcı bir şekilde satıra yaklaşır, menüler gizlenir; imleç ortada durur, kâğıt daktilo gibi kayar; yazmayı bırakınca normale döner (kapatılabilir) |
| 🎬 Açılış animasyonu | Açılışta GünlükArşiv logotype'ı daktiloyla yazılır gibi belirir; Esc ile atlanır, ayarlardan kapatılabilir |
| 📦 Depolama | Kayıt konumunu değiştirme (taşıma seçeneğiyle), klasörü açma, tümünü tek TXT olarak dışa aktarma, TXT içe aktarma, ZIP yedeği |
| 🌐 Dil | Türkçe (varsayılan) ve İngilizce |
| 🕛 Gece yarısı | Gün değişimi algılanır; metniniz yeni güne taşınmaz, bildirimle bugüne geçebilirsiniz |

### Ekran görüntüleri

| Koyu tema | Arama | Ayarlar |
|---|---|---|
| ![Koyu tema](docs/screenshots/04-gecmis-gunluk-dark.png) | ![Arama](docs/screenshots/03-arama-light.png) | ![Ayarlar](docs/screenshots/05-ayarlar-dark.png) |

### Klavye kısayolları

| Kısayol | İşlev | Kısayol | İşlev |
|---|---|---|---|
| Ctrl+S | Kaydet | Ctrl+E | Günlüğü dışa aktar |
| Ctrl+F | Günlüklerde ara | Ctrl+Z / Ctrl+Y | Geri al / İleri al |
| Ctrl+B | Kenar menüsünü aç/kapat | F11 | Odak modu |
| Ctrl+T | Bugünün günlüğü | Esc | Odak modundan / ayarlardan çık |

## Kurulum

1. [GitHub Releases](https://github.com/omurbektass/gunlukarsiv/releases) sayfasından `GunlukArsiv-Setup-v1.3.0.exe` dosyasını indirin.
2. Çalıştırın; kurulum sihirbazı sırasıyla lisansı, uygulama konumunu (varsayılan `C:\Program Files\GunlukArsiv`) ve **günlüklerin kayıt konumunu** sorar.
3. İsterseniz masaüstü kısayolu oluşturun. Başlat menüsü kısayolu otomatik eklenir.

- .NET kurmanız **gerekmez**; uygulama self-contained olarak yayımlanır.
- Gereksinim: Windows 10 veya Windows 11, 64 bit.
- Kurulum dosyası imzasız olduğu için Windows SmartScreen uyarı gösterebilir (“Ek bilgi → Yine de çalıştır”). Her sürümle birlikte `.sha256` özeti yayımlanır.
- **Kaldırma:** Ayarlar → Uygulamalar üzerinden standart şekilde kaldırılır. **Günlükleriniz ve ayarlarınız silinmez.**
- **Yükseltme:** Yeni sürümü aynı şekilde kurun; günlükler ve ayarlar korunur.
- Sessiz kurulum (BT yöneticileri için): `GunlukArsiv-Setup-v1.3.0.exe /VERYSILENT /JOURNALDIR="D:\Gunlukler"`

## Günlükler nerede saklanır?

Varsayılan konum, Windows'un bildirdiği gerçek Belgeler klasörünüzün altındadır:

```
Belgeler\GunlukArsiv\Gunlukler\
└── 2026\
    ├── 11\
    │   ├── 2026-11-28.txt
    │   └── 2026-11-30.txt
    └── 12\
        ├── 2026-12-08.txt
        └── 2026-12-13.txt
```

- Her tarih için **tek** dosya vardır: `YYYY-MM-DD.txt`.
- Dosyalar yalnızca sizin yazdığınız metni içerir (JSON, HTML veya meta veri yoktur), BOM'suz UTF-8 olarak kaydedilir.
- Boş bırakılan günler için dosya oluşturulmaz.
- Konumu kurulumda veya **Ayarlar → Depolama** bölümünden değiştirebilirsiniz.
- Ayarlar `%APPDATA%\GunlukArsiv\settings.json` dosyasında tutulur.

## Gizlilik

GunlukArsiv varsayılan olarak hiçbir ağ bağlantısı kurmaz. Reklam, telemetri, analitik, hesap veya bulut sunucusu yoktur.
Ayarlardaki GitHub bağlantısı yalnızca siz tıklarsanız tarayıcınızda açılır.

**Güncelleme denetimi (isteğe bağlı, varsayılan kapalı).** Ayarlar → Genel → Güncellemeler bölümünden açarsanız uygulama
her açılışta (uzun süre açık kalırsa günde bir kez de) `api.github.com` adresinden yalnızca son sürüm bilgisini ister.
Günlükleriniz, ayarlarınız veya herhangi bir kimlik bilgisi gönderilmez; ancak her internet isteğinde olduğu gibi GitHub IP
adresinizi görebilir. Yeni sürüm varsa üstte bir bildirim çıkar ve indirme sayfasını tarayıcıda açabilirsiniz.
"Yeni sürümü otomatik indir ve kur" seçeneğini de açarsanız kurulum dosyası yalnızca bu projenin GitHub Release'inden
indirilir, SHA-256 özeti doğrulanır, yazınız kaydedilir, Windows yönetici onayı ister, uygulama kapanıp güncellenir ve
yeniden açılır. Kurulum dosyası dijital olarak imzalı değildir: özet bozuk indirmeyi yakalar, ancak GitHub hesabının ele
geçirilmesine karşı koruma sağlamaz.
Yeni sürümü kurduğunuzda günlükleriniz ve ayarlarınız korunur. "Şimdi denetle" düğmesi ayar kapalıyken de tek seferlik denetim yapar.

> ⚠️ **Önemli:** Günlükler **şifrelenmemiş** TXT dosyalarıdır. Bilgisayarınızda bu klasöre erişim yetkisi olan diğer kullanıcılar ve programlar dosyalarınızı okuyabilir. Gerekirse Windows hesabınızı parola ile koruyun, BitLocker gibi disk şifrelemesi kullanın veya günlük klasörünü korumalı bir konuma taşıyın. Günlük klasörünü OneDrive gibi bir senkronizasyon klasörüne koyarsanız dosyalar o hizmete yüklenir.

## Kaynak koddan derleme

Gereksinimler: Windows 10/11, [.NET 10 SDK](https://dotnet.microsoft.com/download), (kurulum dosyası için) [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
git clone https://github.com/omurbektass/gunlukarsiv.git
cd gunlukarsiv
dotnet build GunlukArsiv.sln -c Release
dotnet test GunlukArsiv.sln -c Release
dotnet run --project src/GunlukArsiv
```

Kurulum dosyasını üretmek için:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1 -Version 1.3.0
```

Çıktı: `artifacts\installer\GunlukArsiv-Setup-v1.3.0.exe`. Ayrıntılar için [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) ve [docs/TESTING.md](docs/TESTING.md).

## Katkıda bulunma

Katkılarınızı bekliyoruz! Lütfen önce [CONTRIBUTING.md](CONTRIBUTING.md) dosyasını okuyun. Güvenlik açıkları için [SECURITY.md](SECURITY.md).

## Lisans

[MIT Lisansı](LICENSE) — ücretsiz olarak kullanabilir, değiştirebilir ve dağıtabilirsiniz.
