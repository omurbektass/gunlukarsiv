# GunlukArsiv – Claude için çalışma kuralları

Bu kurallar bu depodaki bütün geliştirme işleri için geçerlidir.

## Branch yapısı

| Branch | Amaç |
|---|---|
| `main` | Kararlı, yayımlanmaya hazır sürüm. Yalnızca kullanıcı onayıyla merge edilir. |
| `develop` | Geliştirme ve entegrasyon testleri. Yeni branch'ler buradan açılır. |
| `feature/<kısa-ad>` | Yeni özellikler |
| `experiment/<kısa-ad>` | Deneysel tasarım ve özellikler |
| `fix/<kısa-ad>` | Hata düzeltmeleri (`develop`'tan) |
| `hotfix/<kısa-ad>` | Kararlı sürümdeki acil hatalar (`main`'den açılır, sonra `develop`'a da alınır) |
| `release/vX.Y.Z` | Yalnızca sürüm numarası ve CHANGELOG değişikliği; `scripts/release.ps1` açar, PR ile `main`'e girer |

## Zorunlu kurallar

1. Hiçbir yeni özellik için doğrudan `main` üzerinde çalışma.
2. Her işe başlamadan önce `git status --short --branch` ile durumu kontrol et.
3. Kullanıcının kaydedilmemiş değişikliklerini silme veya üzerine yazma. Çalışma alanı temiz değilse önce kullanıcıya sor.
4. Her yeni özellik için uygun adlı ayrı bir branch aç.
5. Deneysel tasarımları `experiment/*` üzerinde geliştir.
6. Değişiklikleri açıklayıcı commit mesajlarıyla kaydet.
7. Her geliştirmeden sonra derle ve mümkün olan bütün testleri çalıştır (aşağıdaki komutlar).
8. Kullanıcının yeni özelliği yerelde deneyebilmesi için test sürümü üret (`scripts/build-test.ps1`).
9. Bitince değişen dosyaları, test sonuçlarını ve test edilemeyenleri kullanıcıya bildir.
10. Kullanıcı açıkça onay vermeden `main` ile merge yapma.
11. Kullanıcı açıkça izin vermeden GitHub'a push yapma (branch, etiket dahil).
12. Kullanıcı onayı olmadan Release yayımlama.
13. Kullanıcı onayı olmadan sürüm numarasını değiştirme.
14. `push --force`, `reset --hard`, `clean -fd`, branch silme gibi veri kaybettirebilecek işlemleri izinsiz yapma.
15. Kullanıcının gerçek günlük dosyalarını hiçbir koşulda depoya ekleme. Commit öncesi `git diff --cached --name-only`
    çıktısında `YYYY-MM-DD.txt`, `settings.json`, `artifacts/` olmadığını kontrol et (`.gitignore` bunları zaten engeller).

## Kesinti protokolü (kullanım limiti)

- Büyük işi küçük, bağımsız aşamalara böl. Her aşama sonunda: derle, ilgili testleri çalıştır, yerel commit at ve
  `PROJECT_STATE.md` dosyasını güncelle (aktif branch, görev, tamamlanan/yarım aşamalar, önemli dosyalar, son güvenli
  commit, son build/test sonucu, bilinen hatalar, sonraki adım). Durumu kaydetmeyi sona bırakma.
- Limit yaklaşıyorsa yeni büyük işe başlama; mevcut işi güvenli bir noktaya getir. Kalan kullanımı göremiyorsan tahmin etme.
- Kullanıcı "devam et" derse önce `PROJECT_STATE.md`, `git status` ve `git log`'a bak; tamamlanmış aşamaları tekrarlama.

## Geliştirme süreci

1. Projeyi ve branch durumunu incele, yapılacakları belirle.
2. `develop`'tan uygun branch'i aç: `git switch -c feature/<ad> develop`.
3. Geliştir, derle, test et.
4. `scripts/build-test.ps1` ile test sürümünü üret, kullanıcıya nasıl deneyeceğini söyle.
5. Kullanıcıdan onay al. Beğenmezse aynı branch'te revizyon yap; `main` etkilenmez.
6. Onaydan sonra (push izniyle) branch'i gönder ve `develop`'a Pull Request hazırla.
7. Kullanıcı izin verirse merge et. `develop` → `main` geçişi de ayrı onay ister.

## Test sürümü

`powershell -ExecutionPolicy Bypass -File scripts/build-test.ps1` → `artifacts\test\GunlukArsiv-Test\GunlukArsiv-Test.exe`

`-p:TestEdition=true` ile derlenir (`TEST_EDITION` sabiti, `Helpers/AppEdition.cs`). Kurulum dosyası yoktur, kararlı sürümün
üzerine kurulmaz. Ayrı kimlik kullanır:

- Ayarlar: `%APPDATA%\GunlukArsiv-Test`, kurtarma: `%LOCALAPPDATA%\GunlukArsiv-Test`
- Varsayılan günlük klasörü: `Belgeler\GunlukArsiv-Test\Gunlukler` (gerçek günlüklere varsayılan olarak erişmez)
- Ayrı tek örnek kilidi: kararlı sürümle aynı anda açılabilir
- Pencere başlığında ve kenar menüsünde "TEST" yazar; kurulumun `defaults.ini` dosyasını ve güncelleme denetimini kullanmaz

## Sürümleme ve yayın

- Semantic Versioning: MAJOR uyumsuz değişiklik, MINOR geriye uyumlu özellik, PATCH geriye uyumlu düzeltme.
- Her kararlı sürüm için `CHANGELOG.md` içindeki `## [Yayımlanmamış]` bölümünü doldur.
- GitHub'da `main` korumalıdır: doğrudan push reddedilir, değişiklikler yalnızca Pull Request ile girer.
  `gh` olmadığı için PR'ı kullanıcı açar ve merge eder; Claude "compare" bağlantısını verir.
- Yayın yalnızca kullanıcının açık onayından sonra, iki aşamada (`scripts/release.ps1`):
  1. `-Stage Prepare -Version X.Y.Z -DryRun`, sonra `-DryRun` olmadan: `origin/develop`'tan `release/vX.Y.Z` açar, sürümü her
     yerde günceller, testleri çalıştırır, commit atar, branch'i gönderir ve `main`'e PR bağlantısını yazar.
  2. Kullanıcı PR'ı CI geçtikten sonra merge eder.
  3. `-Stage Publish -Version X.Y.Z`: `origin/main`'deki sürümü doğrular, `vX.Y.Z` etiketini atıp gönderir, `main`'i `develop`'a alır.
  Kullanıcı yayını istediyse bu adımları ona komut vermeden Claude yapar; yalnızca PR merge'ü kullanıcıdadır.
- Etiket gidince `release.yml` kurulumu üretir, test eder ve Release'i yayımlar. İş akışının bittiğini ve Release dosyasının
  SHA-256 özetini kontrol et. Testler başarılı olmadan kararlı sürüm oluşturma.

## Derleme ve test komutları

```powershell
$env:PATH = "C:\Program Files\dotnet;" + $env:PATH       # dotnet bu makinede PATH'te değil
dotnet build GunlukArsiv.sln -c Release
dotnet test GunlukArsiv.sln -c Release
powershell -ExecutionPolicy Bypass -File tests/ui-smoke.ps1 -Exe <GunlukArsiv.exe>      # gerçek arayüz testi
powershell -ExecutionPolicy Bypass -File tests/typewriter-check.ps1 -Exe <GunlukArsiv.exe>   # daktilo modu (gerçek klavye)
powershell -ExecutionPolicy Bypass -File tests/startup-check.ps1 -Exe <GunlukArsiv.exe>      # açılış animasyonu (kare kare)
powershell -ExecutionPolicy Bypass -File tests/sound-check.ps1 -Exe <GunlukArsiv.exe>        # daktilo sesleri (gerçek klavye)
powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1                      # kurulum dosyası
powershell -ExecutionPolicy Bypass -File tests/installer-test.ps1 -Setup <setup.exe>      # kurulum testi
```

- `.ps1` dosyaları UTF-8 **BOM'lu** kaydedilmeli (Windows PowerShell 5.1 Türkçe karakterleri yoksa bozar).
- Arayüz metinleri `src/GunlukArsiv/Resources/strings.tsv` dosyasındadır; değiştirince `bash scripts/generate-strings.sh`.
- Testler `GUNLUKARSIV_SETTINGS` ile geçici ayar dosyası kullanır; gerçek ayarlara ve günlüklere dokunmaz.
- `gh` CLI kurulu değil; Pull Request için GitHub'ın "compare" sayfası bağlantısını ver.
