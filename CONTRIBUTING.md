# Katkıda Bulunma Rehberi

GunlukArsiv'e katkı vermek istediğiniz için teşekkürler!

## İlkeler

- **Sadelik:** Yeni özellik eklemeden önce bir konu (issue) açarak tartışın. Uygulama bilerek küçük tutulur.
- **Veri güvenliği önce gelir:** Kullanıcının yazdığı metni kaybettirebilecek veya bozabilecek hiçbir değişiklik kabul edilmez.
- **Düz TXT:** Günlük dosyalarına meta veri, JSON veya başka içerik eklenmez.
- **Gizlilik:** Ağ bağlantısı, telemetri, analitik veya üçüncü taraf hizmet eklenmez.
- **Bağımlılık:** Yeni NuGet paketi eklemekten kaçının (uygulamanın şu an hiç paketi yoktur).

## Geliştirme ortamı

1. Windows 10/11 ve [.NET 10 SDK](https://dotnet.microsoft.com/download) kurun.
2. `dotnet build GunlukArsiv.sln` ve `dotnet test GunlukArsiv.sln` komutlarının geçtiğinden emin olun.
3. Uygulamayı gerçek ayarlarınıza dokunmadan çalıştırmak için:

   ```powershell
   $env:GUNLUKARSIV_SETTINGS = "$env:TEMP\ga-dev\settings.json"
   dotnet run --project src/GunlukArsiv
   ```

   Ayar dosyasında `JournalFolder` belirtmezseniz Belgeler\GunlukArsiv\Gunlukler kullanılır.

## Testler

- Birim testleri: `dotnet test` (dosya sistemi, otomatik kayıt oturumu, arama, arşiv, ayarlar, tarih).
- Arayüz duman testi: `tests/ui-smoke.ps1 -Exe <GunlukArsiv.exe>` (geçici klasörde çalışır).
- Kurulum testi: `tests/installer-test.ps1 -Setup <kurulum.exe>` (yönetici izni gerektirmeyen kullanıcı kurulumu).

Ayrıntılar: [docs/TESTING.md](docs/TESTING.md).

## Kod düzeni

- MVVM: iş mantığı `Services` ve `ViewModels` içinde; `Views` yalnızca görünüme özgü davranış içerir.
- Arayüz metinleri `src/GunlukArsiv/Resources/strings.tsv` dosyasındadır. Düzenledikten sonra `bash scripts/generate-strings.sh` çalıştırın. Her anahtarın Türkçe ve İngilizce karşılığı olmalıdır.
- Renkler `Themes/Light.xaml` ve `Themes/Dark.xaml` içinde aynı anahtarlarla tanımlıdır.

## Çekme isteği (Pull Request)

1. Değişikliğinizi ayrı bir dalda yapın.
2. Testleri ekleyin/güncelleyin; `dotnet test` geçmelidir.
3. `CHANGELOG.md` dosyasının "Yayımlanmamış" bölümünü güncelleyin.
4. **Gerçek günlüklerinizi asla depoya eklemeyin.** `.gitignore` `YYYY-MM-DD.txt` dosyalarını engeller; bu kuralı kaldırmayın.

## Branch düzeni

| Branch | Amaç |
|---|---|
| `main` | Kararlı, yayımlanmaya hazır sürüm. Doğrudan commit yapılmaz. |
| `develop` | Geliştirme ve entegrasyon. Yeni branch'ler buradan açılır. |
| `feature/<ad>` | Yeni özellik |
| `fix/<ad>` | Hata düzeltmesi |
| `hotfix/<ad>` | Kararlı sürümde acil düzeltme (`main`'den açılır, `develop`'a da alınır) |
| `experiment/<ad>` | Deneysel tasarım ve özellikler |

Pull Request'ler `develop`'a açılır; `develop` → `main` geçişi yalnızca proje sahibinin onayıyla yapılır.
GitHub Actions bütün bu branch'lerde ve PR'larda derleme ve testleri çalıştırır.

### Test sürümü

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-test.ps1 -Run
```

`artifacts\test\GunlukArsiv-Test\GunlukArsiv-Test.exe` üretilir. Kurulum gerektirmez ve kararlı sürümün üzerine kurulmaz.
Ayarlarını `%APPDATA%\GunlukArsiv-Test`, günlüklerini `Belgeler\GunlukArsiv-Test\Gunlukler` altında tutar; gerçek
günlüklerinize varsayılan olarak erişmez ve kararlı sürümle aynı anda açılabilir. Pencere başlığında "TEST" yazar.

## Sürüm yayımlama (bakımcılar için)

1. Bu sürümdeki değişiklikleri `CHANGELOG.md` içindeki `## [Yayımlanmamış]` bölümüne yazıp commit edin.
2. Önce ne değişeceğine bakın, sonra yayımlayın:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/release.ps1 -Version 1.2.0 -DryRun
powershell -ExecutionPolicy Bypass -File scripts/release.ps1 -Version 1.2.0
```

Betik sürüm numarasını `GunlukArsiv.csproj`, `installer/setup.iss`, `scripts/build-installer.ps1`, README dosyaları ve
kurulum testinde günceller; CHANGELOG'daki bölümü `## [1.2.0] - tarih` yapar; testleri çalıştırır; "Sürüm 1.2.0" commit'ini
ve `v1.2.0` etiketini oluşturup GitHub'a gönderir. Çalışma alanı temiz değilse, `main` dalında değilseniz, sürüm numarası
mevcut sürümden büyük değilse, etiket zaten varsa veya CHANGELOG bölümü boşsa hiçbir şey yapmadan durur.

Etiket gidince `release.yml` iş akışı testleri çalıştırır, kurulum dosyasını üretir, kurulum testini yapar ve GitHub Releases'e yükler.
