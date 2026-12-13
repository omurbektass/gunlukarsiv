# Güvenlik Politikası

## Desteklenen sürümler

| Sürüm | Destek |
|---|---|
| 1.0.x | ✅ |

## Güvenlik açığı bildirme

Lütfen güvenlik açıklarını herkese açık bir konu (issue) olarak **açmayın**. GitHub deposunun
**Security → Report a vulnerability** (özel güvenlik bildirimi) özelliğini kullanın.
Bildiriminizde etkilenen sürümü, yeniden üretme adımlarını ve olası etkiyi belirtin.
Bildiriminizde gerçek günlük içeriği paylaşmayın.

## Tehdit modeli ve bilinen sınırlamalar

- **Şifreleme yoktur.** Günlükler kasıtlı olarak düz TXT dosyalarıdır. Bilgisayardaki dosya erişim
  yetkisine sahip herkes (diğer Windows kullanıcıları, yönetici hesapları, çalışan programlar) bu
  dosyaları okuyabilir. Koruma için Windows hesap parolası, disk şifrelemesi (BitLocker vb.) ve
  uygun klasör izinleri kullanılmalıdır.
- **Varsayılan olarak ağ erişimi yoktur.** Telemetri veya analitik içermez. Tek ağ isteği isteğe bağlı güncelleme
  denetimidir: kullanıcı açarsa (veya "Şimdi denetle" derse) `https://api.github.com/repos/omurbektass/gunlukarsiv/releases/latest`
  adresine gövdesiz bir GET isteği gönderilir. Kullanıcı verisi gönderilmez, hiçbir dosya indirilmez veya çalıştırılmaz;
  tarayıcıda yalnızca bu projenin `github.com/omurbektass/gunlukarsiv/releases/` sayfaları açılabilir.
  Ayarlardaki GitHub bağlantısı yalnızca kullanıcı tıklarsa varsayılan tarayıcıda açılır.
- **Senkronizasyon klasörleri:** Günlük klasörü OneDrive, Dropbox vb. bir klasördeyse dosyalar o
  hizmet tarafından yüklenir; bu, uygulamanın denetimi dışındadır.
- **Kurulum dosyası imzasızdır.** İndirdiğiniz dosyanın SHA-256 özetini sürüm sayfasındaki `.sha256`
  dosyasıyla karşılaştırın.
