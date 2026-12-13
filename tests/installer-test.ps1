# Kurulum dosyasını yönetici izni gerektirmeyen "yalnızca bu kullanıcı" modunda, geçici klasörlerde sınar:
# kurulum, ilk açılışta kurulumda seçilen klasörün kullanılması, yükseltme (yeniden kurulum) ve kaldırma.
# Kullanım: powershell -ExecutionPolicy Bypass -File tests/installer-test.ps1 -Setup artifacts\installer\GunlukArsiv-Setup-v1.4.0.exe
param([Parameter(Mandatory = $true)][string]$Setup)
$ErrorActionPreference = "Stop"
$failures = @()
function Check($name, $condition) {
    if ($condition) { Write-Host "  [OK]   $name" -ForegroundColor Green }
    else { Write-Host "  [HATA] $name" -ForegroundColor Red; $script:failures += $name }
}

$work = Join-Path ([IO.Path]::GetTempPath()) ("GunlukArsivSetupTest-" + [Guid]::NewGuid().ToString("N"))
$appDir = Join-Path $work "App"
$journal = Join-Path $work "Gunluklerim"
New-Item -ItemType Directory -Force $work | Out-Null
$setupArgs = @("/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CURRENTUSER", "/DIR=`"$appDir`"", "/JOURNALDIR=`"$journal`"", "/LOG=`"$work\setup.log`"")

Write-Host "1) Kurulum"
$p = Start-Process $Setup -ArgumentList $setupArgs -Wait -PassThru
Check "Kurulum başarıyla tamamlandı (çıkış kodu $($p.ExitCode))" ($p.ExitCode -eq 0)
Check "GunlukArsiv.exe kuruldu" (Test-Path "$appDir\GunlukArsiv.exe")
Check "Self-contained: .NET çalışma zamanı uygulamayla birlikte" (Test-Path "$appDir\coreclr.dll")
Check "Kaldırıcı oluşturuldu" (Test-Path "$appDir\unins000.exe")
Check "Günlük klasörü oluşturuldu" (Test-Path $journal)
$ini = Get-Content "$appDir\defaults.ini" -Raw -ErrorAction SilentlyContinue
Check "defaults.ini seçilen günlük klasörünü içeriyor" ($ini -and $ini.Contains($journal))
$uninstallKey = Get-ChildItem "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall" | Where-Object { $_.PSChildName -like "*6B0E2C4A-8F7D-4E1B-9C3A-2D5F7A9B1E40*" }
Check "Windows 'Uygulamalar' listesine kaydedildi" ($null -ne $uninstallKey)

Write-Host "2) İlk açılış kurulumda seçilen klasörü kullanır"
$settings = Join-Path $work "settings.json"
$env:GUNLUKARSIV_SETTINGS = $settings
$app = Start-Process "$appDir\GunlukArsiv.exe" -PassThru
for ($i = 0; $i -lt 40 -and -not (Test-Path $settings); $i++) { Start-Sleep -Milliseconds 250 }
Start-Sleep -Milliseconds 500
$app.CloseMainWindow() | Out-Null
$app.WaitForExit(8000) | Out-Null
$json = Get-Content $settings -Raw | ConvertFrom-Json
Check "Ayarlara kurulumdaki klasör yazıldı" ($json.JournalFolder -eq $journal)

# Kullanıcı verisi (günlük) oluştur
$entryDir = Join-Path $journal "2026\12"
New-Item -ItemType Directory -Force $entryDir | Out-Null
[IO.File]::WriteAllText("$entryDir\2026-12-13.txt", "Kaldırmada silinmemeli 😀")

Write-Host "3) Yükseltme / yeniden kurulum"
$p = Start-Process $Setup -ArgumentList ($setupArgs | Where-Object { $_ -notlike "/JOURNALDIR*" }) -Wait -PassThru
Check "Yeniden kurulum başarılı" ($p.ExitCode -eq 0)
Check "Günlükler korundu" (Test-Path "$entryDir\2026-12-13.txt")
Check "Kullanıcı ayarları korundu" (((Get-Content $settings -Raw | ConvertFrom-Json).JournalFolder) -eq $journal)
$ini = Get-Content "$appDir\defaults.ini" -Raw
Check "Önceki günlük klasörü seçimi hatırlandı" ($ini.Contains($journal))
$log = Get-Content "$work\setup.log" -Raw
Check "Elle kurulumda uygulama kendiliğinden açılmaz" (-not ($log -match "explorer\.exe"))

Write-Host "3b) Otomatik güncelleme (/AUTOUPDATE=1): kurulum bitince uygulama yeniden açılır"
Remove-Item "$work\setup.log" -ErrorAction SilentlyContinue
$p = Start-Process $Setup -ArgumentList (@($setupArgs | Where-Object { $_ -notlike "/JOURNALDIR*" }) + "/AUTOUPDATE=1") -Wait -PassThru
Check "Otomatik güncelleme kurulumu başarılı" ($p.ExitCode -eq 0)
$log = Get-Content "$work\setup.log" -Raw
Check "Kurulum uygulamayı explorer ile (yönetici olmadan) yeniden açtı" ($log -match "explorer\.exe" -and $log.Contains("$appDir\GunlukArsiv.exe"))
# Açılan uygulama gerçek ayarları kullanır (explorer ortam değişkenlerini almaz): hemen kapat.
for ($i = 0; $i -lt 20; $i++) {
    $started = Get-Process GunlukArsiv -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$appDir*" }
    if ($started) { $started | Stop-Process -Force; break }
    Start-Sleep -Milliseconds 250
}
Start-Sleep -Seconds 1
Check "Günlükler otomatik güncellemede korundu" (Test-Path "$entryDir\2026-12-13.txt")

Write-Host "4) Kaldırma"
$p = Start-Process "$appDir\unins000.exe" -ArgumentList "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART" -Wait -PassThru
Start-Sleep -Seconds 2
Check "Kaldırma başarılı" ($p.ExitCode -eq 0)
Check "Uygulama dosyaları kaldırıldı" (-not (Test-Path "$appDir\GunlukArsiv.exe"))
Check "Günlükler kaldırmadan sonra duruyor" ((Test-Path "$entryDir\2026-12-13.txt") -and ([IO.File]::ReadAllText("$entryDir\2026-12-13.txt") -eq "Kaldırmada silinmemeli 😀"))
Check "Ayar dosyası kaldırmadan sonra duruyor" (Test-Path $settings)
$uninstallKey = Get-ChildItem "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall" | Where-Object { $_.PSChildName -like "*6B0E2C4A-8F7D-4E1B-9C3A-2D5F7A9B1E40*" }
Check "Kaldırma kaydı silindi" ($null -eq $uninstallKey)

Remove-Item Env:\GUNLUKARSIV_SETTINGS
Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
if ($failures.Count -eq 0) { Write-Host "Tüm kurulum testleri geçti." -ForegroundColor Green; exit 0 }
Write-Host "$($failures.Count) kontrol başarısız: $($failures -join '; ')" -ForegroundColor Red
exit 1
