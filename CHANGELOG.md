# Değişiklik Günlüğü

Biçim [Keep a Changelog](https://keepachangelog.com/tr-TR/1.1.0/) esas alınır; sürümleme [SemVer](https://semver.org/lang/tr/) kurallarına uyar.

## [Yayımlanmamış]

### Eklendi
- Daktilo modu: yazmaya başlayınca görünüm akıcı bir şekilde satıra yaklaşır, yazdıkça soldan sağa imleci izler,
  yukarıdaki satırlar sise gömülür gibi silikleşir; yazma bırakılınca (varsayılan 10 sn, 5–30 sn ayarlanabilir) ekran
  normale döner. Esc, tıklama, kaydırma veya başka güne geçiş hemen normale döndürür. Ayarlar → Görünüm'den kapatılabilir.
  Windows'ta animasyonlar kapalıysa geçişler anında olur. Metne, kayda ve imlece dokunmaz.

## [1.1.0] - 2026-12-13

### Eklendi
- İsteğe bağlı güncelleme bildirimi (Ayarlar → Genel → Güncellemeler). Varsayılan olarak kapalıdır. Açıkken günde en fazla
  bir kez GitHub'daki son sürüm numarasına bakar; yeni sürüm varsa indirme sayfasını açmayı veya sürümü atlamayı önerir.
  "Şimdi denetle" düğmesi tek seferlik denetim yapar. Uygulama kendini güncellemez.

## [1.0.0] - 2026-12-13

### Eklendi
- Açılışta bugünün günlüğü; aynı günün günlüğüne kaldığı yerden devam.
- 750 ms gecikmeli otomatik kayıt, Ctrl+S, kapanırken / gün değiştirirken kayıt, atomik yazma.
- Kayıt hatasında metnin düzenleyicide korunması, kapanışta kurtarma kopyası.
- Yıl/aya göre gruplu günlük arşivi, açılır-kapanır kenar menüsü.
- Tarih, içerik ve kelimeye göre yerel arama.
- Geçmiş günlükleri düzenleme, Geri Dönüşüm Kutusu'na silme, tek günlüğü dışa aktarma.
- Açık/koyu/sistem teması, yazı tipi, yazı boyutu, satır aralığı ayarları.
- Kayıt konumunu değiştirme (çakışmalarda üzerine yazmadan taşıma), toplu TXT dışa aktarma, TXT içe aktarma, ZIP yedeği.
- Türkçe ve İngilizce arayüz.
- Odak modu (F11) ve klavye kısayolları.
- Gece yarısı gün değişimi bildirimi.
- Inno Setup kurulum sihirbazı (günlük konumu seçimi, kısayollar, verileri koruyan kaldırma).
- GitHub Actions ile derleme/test ve etiketle sürüm yayımlama.
