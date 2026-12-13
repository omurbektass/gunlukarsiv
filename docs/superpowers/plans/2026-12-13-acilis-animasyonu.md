# Açılış animasyonu – plan ve ilerleme

Branch: `experiment/startup-animation` (develop'tan). İstek: kullanıcının "Cinematic Startup Animation" metni.
Bu dosya aynı zamanda ilerleme kaydıdır: oturum kesilirse buradan devam edilir.

## Teknik yaklaşım

- **Ayrı pencere yok.** Animasyon `MainWindow` içinde, her şeyin üstünde duran bir katmandır (`StartupOverlay`).
  Böylece görev çubuğunda ikinci simge, pencere konumu sıçraması veya pencere geçişi parlaması olmaz. Tema, pencere
  oluşmadan önce yüklendiği için ilk kare doğru temadadır. Bugünün günlüğü animasyon oynarken arka planda yüklenir.
- **Logotype**: `docs/brand/GunlukArsiv-Logotype-Final.svg` içindeki path'ler XAML `Path.Data` olarak birebir aynı
  metinle kopyalanır (`F0` = evenodd). Bir test, SVG'deki her `d` değerini XAML'dekiyle karşılaştırır.
  `Viewbox` ile oran korunarak ölçeklenir; renkler tema kaynaklarından (`Brush.Fg`, ayraç için `Brush.BrandBookmark`).
- **Zaman çizelgesi** saf bir sınıfta (`StartupTimeline`), tek `Storyboard` kodla kurulur; her karede hesap yok.
  Harf: anında görünür (daktilo vuruşu), imleç bir sonraki harfe hızlıca kayar. Kitap: `RectangleGeometry` klibi
  soldan sağa açılır. Ayraç: yukarıdan aşağı kısa kayma + saydamlık. Sonra katman yumuşakça kaybolur.
- **Esc** atlar; başka bir tuşa basılırsa animasyon hızlıca biter ve tuş yazı alanına gider.
- **Hareket azaltma** (Windows "Animasyon efektleri" kapalı): logo tamamlanmış hâlde kısa bir solma ile gösterilir.
- **Ses** (varsayılan kapalı): dosya yok; kısa tıklama sesleri bellekte üretilir (lisans sorunu yok), `SoundPlayer`.
- **Ayarlar**: `StartupAnimation` (açık), `StartupAnimationSound` (kapalı); Görünüm kartında iki anahtar.

## İlerleme

- [x] Ayarlar + zaman çizelgesi (testler)
- [x] Logotype bileşeni + geometri koruma testi
- [x] Açılış katmanı: daktilo, kitap, ayraç, geçiş, Esc
- [x] Ses, hareket azaltma, ayarlar ekranı, metinler
- [x] Derleme, testler, gerçek uygulama ekran görüntüleri (açık/koyu, kapalı, Esc)
- [x] Belgeler, test sürümü

## Sonuç (13 Aralık 2026)

- Ek bulgu: WPF ilk karesini çizene kadar pencere içi beyaz görünüyordu (koyu temada parlama). Pencere ilk kare
  çizilene kadar DWM ile gizleniyor (`NativeMethods.SetCloak`), en geç 3 sn sonra her durumda gösterilir.
- Doğrudan karakter/IME girişi tuş olayı üretmediği için `PreviewTextInput` da animasyonu bitirir.
- Testler: 200 birim testi, ui-smoke (animasyon açık), typewriter-check 18/18, startup-check 22/22, kurulum testi.
- Elle denenmesi gerekenler: ses, DPI ölçekleri, düşük donanımda akıcılık.
