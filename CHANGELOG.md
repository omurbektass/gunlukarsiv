# Değişiklik Günlüğü

Biçim [Keep a Changelog](https://keepachangelog.com/tr-TR/1.1.0/) esas alınır; sürümleme [SemVer](https://semver.org/lang/tr/) kurallarına uyar.

## [Yayımlanmamış]

## [1.4.0] - 2026-12-13

### Eklendi
- İsteğe bağlı otomatik güncelleme (varsayılan kapalı): Ayarlar → Güncellemeler → "Yeni sürümü otomatik indir ve kur".
  Yeni sürüm bulununca kurulum dosyası yalnızca bu projenin GitHub Release'inden indirilir, SHA-256 özeti doğrulanır
  (tutmazsa kurulmaz), yazı kaydedilir, Windows yönetici onayı istenir, uygulama kapanıp sessizce güncellenir ve kendiliğinden
  yeniden açılır. Onay reddedilir veya indirme olmazsa her zamanki bildirim kalır. Kurulum dosyası dijital olarak imzalı değildir.

### Düzeltildi
- Güncelleme denetimi açıkken yeni sürüm bildirimi gecikebiliyordu: başarılı bir denetimden sonra 24 saat yeniden
  bakılmıyordu (yayından hemen önceki denetim bir gün boyunca "güncel" sayılıyordu). Artık her açılışta denetlenir; uygulama
  uzun süre açık kalırsa günde bir kez daha.
- Açılış animasyonu kapanırken logo birkaç kare arayüzün üstünde hayalet gibi kalıyordu (arka plan ve logo birlikte
  soluyordu). Artık önce logo, ardından arka plan solar. Windows'ta animasyon efektleri kapalıyken logo yarım bir
  solmayla takılarak beliriyordu; artık ilk karede tam görünür.
- Windows'ta "Animasyon efektleri" kapalı olan bilgisayarlarda (birçoğunda performans için kapalı gelir) daktilo animasyonu
  hiç oynamıyor, yalnızca hazır logo görünüp ardından sesler geliyordu. Animasyon artık her bilgisayarda tam oynar;
  istemeyen Ayarlar'dan kapatır. Açılış sesleri önceden hazırlanır, ilk tık animasyonla birlikte çalar.
- Otomatik güncellemede kurulum indirmesi sağlamlaştırıldı: 300 MB sınırı her durumda uygulanır, takılan indirme bir süre
  sonra bırakılır (bildirim kalır), kilitli eski kurulum dosyaları temizliği engellemez.

## [1.3.0] - 2026-12-13

### Eklendi
- Açılış animasyonu: uygulama açılırken orijinal GünlükArşiv logotype'ı daktiloyla yazılır gibi harf harf belirir,
  kitap çizgisi soldan sağa çizilir, yeşil ayraç yerine oturur ve görünüm yumuşakça ana arayüze geçer (~2,3 sn).
  Seçili temada çalışır; Esc ile atlanır, yazmaya başlayınca hemen biter. Windows'ta animasyon efektleri kapalıysa
  yalnızca kısa bir solma gösterilir. Çok hafif daktilo sesleriyle (varsayılan açık, ayarlardan kapatılabilir). Ayarlar → Görünüm.
- Yazma sesleri: günlük yazarken yumuşak, dokunsal tuş sesleri; beş ses profili: Yumuşak Daktilo (varsayılan), Kremsi
  (Creamy), Derin ve Tok (Deep Thock), Yumuşak ASMR ve Klasik Daktilo. Her profilde 10 tuş sesi, daha dolgun boşluk,
  zilsiz kısa Enter ve ayrı Backspace/Delete sesi. Doğal varyasyon (art arda aynı ses yok, çok hafif düzey ve perde farkı;
  kapatılabilir); basılı tutulan tuşun tekrarları daha kısık. Yön tuşları, kısayollar, yapıştırma, seçim ve silinecek bir
  şey yokken Backspace sessizdir. Ayarlar → Ses: açık/kapalı (varsayılan açık), profil, ses seviyesi (%0–100, varsayılan
  %20), doğal varyasyon, Enter/Space/Backspace ve Delete seslerini ayrı kapatma, "Sesi ön izle" ve kaydedilmeyen bir
  ses deneme alanı. Sesler CC0 kayıtlardan işlendi, uygulamaya gömülüdür ve internetsiz çalışır (THIRD-PARTY-NOTICES.md).
- Günlük yazı tipleri: Courier Prime, Special Elite, Cutive Mono, IBM Plex Mono, Space Mono ve Cutive uygulamayla birlikte
  gelir (kurulu olmaları gerekmez). "Varsayılana dön" düğmesi ve seçili fontla ön izleme. Lisanslar: THIRD-PARTY-NOTICES.md.

### Değişti
- Yeni kurulumlarda günlük yazı tipi Courier Prime. Daha önce kaydedilmiş yazı tipi seçimi değişmez; menüler ve ayarlar
  eski yazı tipinde kalır.

### Düzeltildi
- Windows'ta animasyon efektleri kapalıyken açılış animasyonu sesi, ayarlarda açık olduğu halde hiç çalmıyordu. Ses artık
  kısa solma sırasında da çalar; hareket azaltma yalnızca görüntüyü sadeleştirir.
- Koyu temada açılışta pencere bir an beyaz görünüyordu; pencere artık ilk karesi çizilince, doğru temada belirir.
- Daktilo modunda imleç tam söndüğü anda yazmaya başlanınca yazma boyunca görünmez kalıyordu. İmleç artık yazarken hep
  görünür, durunca yanıp sönmeye görünür durumdan başlar; yazı alanı odakta değilken gizlenir.

## [1.2.0] - 2026-12-13

### Eklendi
- Daktilo modu: yazmaya başlayınca görünüm akıcı bir şekilde yazılan satıra yaklaşır ve (odak modunda olmasanız da)
  menüler gizlenir. Gerçek daktilodaki gibi imleç ekranın ortasında durur, yazdıkça kâğıt yumuşakça sola kayar ve
  satır bitince başa döner. İmleç kalınlaşır; etkin satırın 5 satır ötesi yavaşça silikleşir; kâğıt kayarken önceki
  kelimeler pencerenin tam kenarında değil, biraz içeride yumuşakça kaybolur. Yazma bırakılınca (varsayılan 20 sn,
  5–60 sn ayarlanabilir; mod açıkken ok tuşlarıyla gezinmek süreyi sıfırlar) veya sayfadaki bütün yazı silinince ekran
  normale döner. Esc, tıklama, kaydırma, Ctrl+F veya başka güne geçiş hemen normale döndürür. Ayarlar → Görünüm'den
  kapatılabilir. Metne, kayda ve imlece dokunmaz.
- Yazı alanının üst ortasında daktilo modunu açıp kapatan ve koyu/açık temaya geçiren animasyonlu düğmeler.
  Daktilo modundayken altta soluk bir "Esc ile çık" ipucu belirir.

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
