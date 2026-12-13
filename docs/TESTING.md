# Test Raporu

Son çalıştırma: 13 Aralık 2026 — Windows 11 Pro (10.0.26300), .NET SDK 10.0.405, Inno Setup 6.7.3.

## Otomatik testler

| Katman | Komut | Sonuç |
|---|---|---|
| Birim testleri (xUnit, 120 test) | `dotnet test GunlukArsiv.sln` | ✅ 120/120 geçti |
| Arayüz duman testi (UI Automation, gerçek uygulama) | `tests/ui-smoke.ps1 -Exe <exe>` | ✅ açık ve koyu temada geçti |
| Kurulum testi (sessiz, kullanıcı kapsamında) | `tests/installer-test.ps1 -Setup <setup.exe>` | ✅ geçti |

Gerçek Windows Geri Dönüşüm Kutusu testi Geri Dönüşüm Kutusu'na küçük bir dosya bıraktığı için yalnızca
`GUNLUKARSIV_RECYCLE_TEST=1` ile çalışır (bu tarihte çalıştırıldı ve geçti).

## İstenen senaryolar

| Senaryo | Nasıl doğrulandı | Durum |
|---|---|---|
| İlk kurulum ve ilk açılış | installer-test: kurulum, kısayol/kaldırıcı, ilk açılışta kurulumda seçilen klasörün kullanılması | ✅ |
| İlk günlük yazma | ui-smoke 2; EditorSessionTests.FirstEntry | ✅ |
| Otomatik kayıt | ui-smoke 2 (750 ms sonra dosya oluşuyor) | ✅ |
| Kapatıp yeniden açma | ui-smoke 4 (kapanışta bekleyen değişiklik kaydı + yeniden yükleme) | ✅ |
| Aynı günün günlüğüne devam | ui-smoke 4; EditorSessionTests.ReopenSameDay | ✅ |
| Geçmiş günlüğü düzenleme | ui-smoke 5 (aynı dosya, tarih korunur, bugünün dosyası değişmez) | ✅ |
| Günlük silme | EditorSessionDeleteTests (Geri Dönüşüm, başarısızsa onaysız silmeme, yarış koşulu); ui-smoke 9 (onay penceresi, "Hayır" dosyayı korur) | ✅ |
| Günlük arama | SearchServiceTests (tarih, içerik, kelime, tam kelime, emoji, Türkçe büyük/küçük harf); ui-smoke 3 | ✅ |
| Boş günlük davranışı | JournalStoreTests.Save_EmptyText; ui-smoke 1 (dosya oluşmuyor) | ✅ |
| Türkçe karakter desteği | Birim + ui-smoke 2 (bayt bayt karşılaştırma) | ✅ |
| Emoji desteği | Birim + ui-smoke 2; karakter sayacında emoji tek karakter | ✅ |
| Gece yarısı tarih değişimi | DayWatcherTests (sahte saatle) | ⚠️ Mantık birim testli; bildirim çubuğu gerçek gece yarısında elle denenmedi |
| Ay ve yıl değişimi | DayWatcherTests, JournalStoreTests.GetPath_HandlesMonthAndYearBoundaries | ✅ |
| Kayıt klasörünün bulunamaması | JournalStoreTests (olmayan sürücü), installer-test sırasında gerçek uyarı penceresi görüldü | ✅ |
| Dosya yazma izninin olmaması | Salt okunur dosya: kayıt başarısız, metin korunuyor, düzelince kaydediliyor | ✅ (ACL ile izin kaldırma ayrıca denenmedi) |
| Disk alanının yetersiz olması | Aynı hata yolu (IOException) ve "Diskte yeterli boş alan yok" mesajı | ⚠️ Gerçek dolu disk benzetilmedi |
| Ani uygulama kapanması | Yarım `.gatmp` dosyası mevcut günlüğü bozmuyor, listelenmiyor | ✅ (süreç öldürme ile ayrıca denenmedi) |
| Binlerce günlük | 3000 dosya tarama testi; 3000 günlükle uygulama açılışı ölçüldü | ✅ |
| Koyu ve açık tema | ui-smoke her iki temada + çalışma anında tema değişimi | ✅ |
| Kurulum ve kaldırma | installer-test (kaldırmadan sonra günlükler ve ayarlar duruyor) | ✅ (kullanıcı kapsamında; Program Files yönetici kurulumu elle denenmedi) |
| Yeni sürüme yükseltme | installer-test (yeniden kurulum; ayarlar, günlükler ve klasör seçimi korunuyor) | ✅ (aynı sürümle) |
| Yedekleme ve dışa aktarma | ArchiveServiceTests (ZIP içeriği, toplu TXT sırası, taşıma ve içe aktarma çakışmaları) | ✅ (dosya seçme pencereleri elle denenmedi) |

## Güncelleme bildirimi (eklenme tarihi: 13 Aralık 2026)

| Senaryo | Nasıl doğrulandı | Durum |
|---|---|---|
| Sürüm karşılaştırma, bozuk/ön sürüm yanıtı, ağ hatası, güvenilmeyen bağlantı, istek içeriği | UpdateServiceTests (sahte HTTP, 26 test) | ✅ |
| Ayar kapalıyken hiç denetim yapılmaz | Gerçek uygulama (0.9.0 olarak derlendi): `LastUpdateCheckUtc` hiç yazılmadı, bildirim yok | ✅ |
| Eski sürümde bildirim çıkar | Gerçek GitHub'a karşı 0.9.0 derlemesi: "Yeni sürüm var: 1.0.0 (kullandığınız sürüm: 0.9.0)" | ✅ |
| Güncel sürümde bildirim çıkmaz | Gerçek GitHub'a karşı 1.0.0 derlemesi | ✅ |
| "Bu sürümü atla" kalıcıdır | Düğmeye basıldı, ayara `1.0.0` yazıldı, yeniden açılışta yeni denetimde bildirim çıkmadı | ✅ |
| "Şimdi denetle" pencereleri ve "İndirme sayfasını aç" | Tarayıcı açtığı / pencere gösterdiği için elle denenmedi; kod yolu otomatik denetimle aynı | ⚠️ |

## Otomatik güncelleme (eklenme tarihi: 13 Aralık 2026)

| Senaryo | Nasıl doğrulandı | Durum |
|---|---|---|
| Açılışta yakın tarihli denetim olsa da yeniden denetlenir; açıkken 24 saatte bir | UpdateServiceTests | ✅ |
| Kurulum/özet yalnızca projenin Release indirme adresinden; güvenilmeyen adres yok sayılır | UpdateServiceTests | ✅ |
| Özet tutmazsa / okunamazsa dosya silinir, kurulum yapılmaz | UpdateServiceTests (sahte HTTP) | ✅ |
| Gerçek GitHub v1.3.0'dan indirme ve özet doğrulama | Geçici test, 1.2.0 gibi: 46,5 MB indirildi, özet tuttu | ✅ |
| `/AUTOUPDATE=1` ile sessiz kurulum uygulamayı explorer ile yeniden açar; elle kurulumda açmaz | installer-test.ps1 3b | ✅ |
| Uygulamanın kurulumu yönetici onayıyla başlatıp kapanması | Windows onay penceresi (UAC) gerektirdiği için otomatik denenemedi | ⚠️ |

## Yazma sesi profilleri (eklenme tarihi: 13 Aralık 2026)

| Senaryo | Nasıl | Durum |
|---|---|---|
| Beş profil gömülü kaynaktan bir kez okunur; her profilde 10 tuş, 3 boşluk, 3–4 silme, 2 Enter sesi | `TypingSoundTests.SoundBank_EachProfile_*` | ✅ |
| Her ses kısa (tuş ≤ 170 ms, Enter ≤ 400 ms), tepe -1 dBFS altı, başı ve sonu tıksız, başta sessizlik < 15 ms | `TypingSoundTests.SoundBank_EachProfile_*` | ✅ |
| Profiller arası algılanan düzey farkı < 3 dB; parlaklık sırası Derin ve Tok < Kremsi < Yumuşak Daktilo < Klasik | `TypingSoundTests.SoundBank_ProfilesSoundDifferent_*` | ✅ |
| Varyasyon açık: art arda aynı ses yok, düzey ±%7, perde ±%1,5; kapalı: hep aynı ses ve düzey | `TypingSoundTests` | ✅ |
| Basılı tutulan Backspace: ilk silme normal, tekrarlar işaretli (%80 düzey); silinecek şey yokken sessiz | `tests/sound-check.ps1` (gerçek klavye) | ✅ |
| Profil değişimi yeniden başlatmadan duyulur; profil ve varyasyon kalıcı; eski ayar dosyasında Yumuşak Daktilo | `TypingSoundTests`, `tests/sound-check.ps1` | ✅ |
| Ses deneme alanı: karakter/boşluk/Enter/silme sesleri, yazılan günlüğe kaydedilmez | `tests/sound-check.ps1` | ✅ |
| Hızlı yazmada profil değiştirirken tuş başına bekleme < 2 ms, en fazla 3 ses | `TypingSoundTests.Player_FastTyping_*` | ✅ |
| Seslerin rahatlatıcı/tatmin edici olup olmadığı | Elle — `artifacts/ses-onizleme/*.wav` dinlenerek | ⬜ |
| Tuşa basma ile duyulan ses arasındaki gerçek gecikme (aygıta bağlı) | Elle — ölçüm aracı yok | ⬜ |

## Daktilo deneyimi: imleç, yazı tipleri, sesler (eklenme tarihi: 13 Aralık 2026)

| Senaryo | Nasıl | Durum |
|---|---|---|
| İmleç söndüğü anda yazmaya başlama, yazarken hep görünür, durunca yeniden yanıp söner | `TypewriterPresenterTests.Typing_WhileCaretBlinkedOff_*` | ✅ |
| Konumu değiştirmeyen silme (Delete) imleci gösterir; odak kaybında gizlenir, dönünce görünür | `TypewriterPresenterTests` | ✅ |
| Altı gömülü font uygulama kaynağından yüklenir, Türkçe karakterlerin hepsi var, emoji yedeği | `JournalFontsTests` | ✅ |
| Yeni kurulumda Courier Prime, kayıtlı seçim korunur, "Varsayılana dön", lisanslar kurulumda | `JournalFontsTests`, `SettingsServiceTests` | ✅ |
| Daktilo modu kamera/satır takibi Courier Prime ile | `tests/typewriter-check.ps1` (18 kontrol) | ✅ |
| Hangi tuş hangi sesi çalar; değiştirici, yön, işlev tuşu, seçim, Ctrl+A, sonda Delete sessiz | `TypingSoundTests`, `tests/sound-check.ps1` (gerçek klavye) | ✅ |
| Satır geçişi/boşluk/silme ayrı kapatma; ana anahtar kapalıyken hiç ses, alt tercihler silinmez | `TypingSoundTests`, `tests/sound-check.ps1` | ✅ |
| Ses seviyesi %0 sessiz, %100'de tepe ~-7 dBFS (bozulma yok), ayarlar yeniden açılışta korunur | `TypingSoundTests` | ✅ |
| Hızlı yazmada tuş başına bekleme < 2 ms, en fazla 3 ses, kapatınca aygıt bırakılır | `TypingSoundTests.Player_FastTyping_*` | ✅ |
| Kopyala/yapıştır sessiz | `TypingSoundTests` (kural); gerçek uygulamada pano değişeceği için denenmedi | ⬜ |
| Seslerin kulağa nasıl geldiği (yumuşaklık, rahatsız etmeme) | Elle — yalnızca frekans ölçümü yapıldı | ⬜ |
| Farklı DPI ölçekleri, uzun günlüklerde font akıcılığı | Elle | ⬜ |

## Açılış animasyonu (eklenme tarihi: 13 Aralık 2026)

| Senaryo | Nasıl | Durum |
|---|---|---|
| Logotype geometrisi `docs/brand/GunlukArsiv-Logotype-Final.svg` ile birebir aynı | `StartupOverlayTests.Geometry_IsIdenticalToBrandSvg` | ✅ |
| Harfler G ü n l ü k A r ş i v sırasıyla, kitap → ayraç → solma, katman kendini kaldırır | `StartupOverlayTests` (gerçek WPF penceresi) | ✅ |
| Açık ve koyu tema: ilk kareden itibaren tema renginde, beyaz/siyah parlama yok, logo soldan sağa | `tests/startup-check.ps1` (kare kare PrintWindow) | ✅ |
| Animasyon kapalı, Esc ile atlama, yazmaya başlayınca bitme + otomatik kayıt, hareket azaltma | `tests/startup-check.ps1` | ✅ |
| Bugünün günlüğünün yüklenmesi, mevcut ayarlar | `tests/startup-check.ps1`, `tests/ui-smoke.ps1` | ✅ |
| Ses açık (duyulan ses) | Elle | ⬜ |
| Farklı DPI ölçekleri (125/150/175 %), çok küçük ekran, düşük donanımda akıcılık (FPS) | Elle | ⬜ |

## Daktilo modu (eklenme tarihi: 13 Aralık 2026)

| Senaryo | Nasıl doğrulandı | Durum |
|---|---|---|
| Başlama/bitme kuralları (yalnızca yazma başlatır, bekleme süresi, Esc/iptal, ayar kapatılınca çıkış, tuş sınıflandırması) | TypewriterModeTrackerTests (19 test) | ✅ |
| Kâğıt kayar hesapları (imleç çapada, satır başına dönüş, belge başı/sonu, kısa günlük; süreler) | TypewriterCameraTests (15 test) | ✅ |
| Ayar varsayılanları, sınırlar (0, 999, NaN), eski ayar dosyası, ayarlar ekranı mantığı | SettingsServiceTests, TypewriterSettingsTests | ✅ |
| Gerçek klavye girişiyle yazma, Türkçe karakter ve emoji, kayıt içeriği birebir | `tests/typewriter-check.ps1` (SendInput, Unicode) | ✅ |
| Yazarken etkin satır net, kenar menüsü soluk; bekleme sonrası yeniden net | Aynı betik, ekran piksel ölçümü | ✅ |
| Yakınlaşma, imlecin ekran ortasında kalması, menülerin gizlenmesi, normale dönüş, Esc | Aynı betiğin ekran görüntüleri gözle incelendi | ✅ |
| Kaydırma takibi geri çekilmeden (titremesiz) ilerler; fareyle çıkış anında olur; imleç ortada kalır ve görüntü kendi hareketini ölçüp kaymaz | TypewriterPresenterTests (ekran dışı gerçek WPF penceresi) | ✅ |
| Ctrl+F ile aramaya geçince görünüm normale döner | `tests/typewriter-check.ps1` | ✅ |
| Mod kapalıyken davranış değişmez | Aynı betik (kapalı ayarla yazma + kayıt denetimi) ve `ui-smoke.ps1` | ✅ |
| Animasyonun akıcılığı (kare hızı, takılma) | Ölçülemedi; test sürümünde elle denenmeli | ⚠️ |
| Bütün yazı silinince normale dönüş; boş sayfada Backspace başlatmaz | `tests/typewriter-check.ps1` | ✅ |
| Mod açıkken ok tuşlarıyla gezinmek süreyi sıfırlar, modu başlatmaz | TypewriterModeTrackerTests ve betik (8 sn gezinme, 5 sn bekleme süresi) | ✅ |
| Ortadaki daktilo/tema düğmeleri, ayarların kaydı, altta Esc ipucu | TypewriterSettingsTests, TypewriterPresenterTests ve betik (UI Automation ile) | ✅ |
| Düğme animasyonlarının akıcılığı | Elle | ⬜ |
| 5 satır net / sonrası silikleşir, kenar güvenli bölgesi, kalın imleç (normal pencere ve odak modu) | TypewriterCameraTests, TypewriterPresenterTests ve betiğin ekran görüntüleri | ✅ |
| IME ile yazma (ör. Japonca/Çince aday penceresi) | Elle denenmedi | ⚠️ |


`artifacts\publish\GunlukArsiv.exe` (self-contained, ReadyToRun), 3000 günlük, aynı makinede 3 deneme:

| Ölçüm | Sonuç |
|---|---|
| Pencere görünene kadar | 811 – 883 ms |
| Bellek (working set, açılıştan 3 sn sonra) | ~146 MB |
| Toplam CPU (açılış dahil) | ~2,2 sn |

Ölçümler tek bir geliştirme bilgisayarında alınmıştır; düşük donanımlı bilgisayarlarda doğrulanmamıştır.

## Elle denenmesi önerilenler

- Program Files'a yönetici olarak gerçek kurulum (UAC) ve Başlat menüsünden kaldırma.
- Gerçek gece yarısı geçişi ve uykudan dönüş.
- Ayarlar → Depolama'daki dosya/klasör seçme pencereleri (konum değiştirme, içe/dışa aktarma, ZIP).
- Ekran okuyucu (Narrator) ile gezinme ve yüksek DPI / çoklu monitör.
