# İlerleme

Son güncelleme: 13 Aralık 2026

## Tamamlanan

- [x] 1. Proje mimarisi (çözüm, WPF .NET 10, xUnit test projesi, klasör yapısı, git deposu)
- [x] 2. Dosya yönetim sistemi (atomik yazma, UTF-8/BOM/ANSI okuma)
- [x] 3. Günlük okuma/yazma, tarama, boş günlük kuralı
- [x] 4. Otomatik kayıt (750 ms, Ctrl+S, kapanış, gün geçişi, oturum kapanışı, kurtarma kopyası)
- [x] 5. Ana arayüz (editör, yer tutucu, sayaçlar, kayıt durumu, animasyonlar)
- [x] 6. Kenar menüsü ve yıl/ay gruplu arşiv
- [x] 7. Arama, geçmiş günlük düzenleme, Geri Dönüşüm Kutusu'na silme
- [x] 8. Ayarlar, açık/koyu/sistem teması, Türkçe/İngilizce
- [x] 9. Konum değiştirme/taşıma, içe aktarma, toplu dışa aktarma, ZIP yedeği
- [x] 10. 94 birim testi, UI duman testi, kurulum testi — hepsi geçiyor
- [x] 11. Performans ölçümü (3000 günlükle ~0,8 sn açılış)
- [x] 12. Inno Setup kurulum dosyası `GunlukArsiv-Setup-v1.0.0.exe` (43,5 MB)
- [x] 13. README (TR/EN), CONTRIBUTING, SECURITY, CHANGELOG, mimari ve test belgeleri
- [x] 14. GitHub Actions: derleme/test ve etiketle sürüm yayımlama

## 1.1.0

- [x] İsteğe bağlı güncelleme bildirimi (varsayılan kapalı, günde en fazla bir denetim, "Bu sürümü atla", "Şimdi denetle"). 26 yeni birim testi; gerçek GitHub'a karşı 0.9.0 ve 1.0.0 derlemeleriyle denendi.

## Bulunan ve düzeltilen hatalar

- Kurulumun `[INI]` bölümü `defaults.ini` dosyasını ANSI yazdığından Türkçe karakterli kullanıcı yolları bozuluyordu → dosya UTF-8 yazılıyor, uygulama kodlamayı algılıyor.
- Kenar menüsünde açık günlüğün vurgusu görünmüyordu (stil tetikleyicisi bool yerine metinle karşılaştırıyordu) → düzeltildi.
- `ThemeMode` adı .NET 10'daki `System.Windows.ThemeMode` ile çakışıyordu → `AppTheme` olarak değiştirildi.

## Kalan / doğrulanmamış

- [x] GitHub depo adresi güncellendi: https://github.com/omurbektass/gunlukarsiv
- [ ] Program Files'a yönetici kurulumu, gerçek gece yarısı geçişi, dosya seçme pencereleri ve dolu disk elle denenmedi (bkz. docs/TESTING.md).
- [ ] GitHub Actions iş akışları henüz GitHub üzerinde çalıştırılmadı.
- [ ] Kurulum dosyası kod imzalı değil (SmartScreen uyarısı görülebilir).
- [ ] Yalnızca x64 derleme üretiliyor (ARM64 yok).
