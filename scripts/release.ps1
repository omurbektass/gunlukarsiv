# Yeni sürüm yayımlar: sürüm numarasını her yerde değiştirir, CHANGELOG'daki "Yayımlanmamış" bölümünü sürüme çevirir,
# testleri çalıştırır, commit atar, vX.Y.Z etiketini oluşturur ve main ile etiketi GitHub'a gönderir.
# Etiket gidince .github/workflows/release.yml kurulum dosyasını üretip GitHub Releases'e yükler.
# Yalnızca main üzerinde ve proje sahibinin açık onayıyla çalıştırılır (bkz. CLAUDE.md: sürüm, push ve Release onay ister).
#
# Kullanım:
#   powershell -ExecutionPolicy Bypass -File scripts/release.ps1 -Version 1.2.0            # yayımla
#   powershell -ExecutionPolicy Bypass -File scripts/release.ps1 -Version 1.2.0 -DryRun    # yalnızca ne değişeceğini göster
#   ... -NoPush       commit ve etiketi yerelde oluştur, gönderme
#   ... -SkipTests    testleri atla (önerilmez)
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [switch]$DryRun,
    [switch]$NoPush,
    [switch]$SkipTests
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Fail($message) { Write-Host "HATA: $message" -ForegroundColor Red; exit 1 }
# git ilerleme mesajlarını stderr'e yazar; PowerShell 5.1 bunları hata saymasın diye burada "Continue" kullanılır.
function Invoke-Git {
    $ErrorActionPreference = "Continue"
    $out = & git.exe @args 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { Fail "git $($args -join ' ') başarısız:`n$($out -join "`n")" }
    $out
}

# Dosyayı kodlamasını (BOM) koruyarak okuyup yazar.
function Update-File($path, [scriptblock]$change) {
    $full = Join-Path $root $path
    $bytes = [IO.File]::ReadAllBytes($full)
    $bom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $text = [Text.Encoding]::UTF8.GetString($bytes, ($(if ($bom) { 3 } else { 0 })), $bytes.Length - ($(if ($bom) { 3 } else { 0 })))
    $new = & $change $text
    if ($new -ne $text) {
        [IO.File]::WriteAllText($full, $new, (New-Object Text.UTF8Encoding($bom)))
        Write-Host "  güncellendi: $path"
    }
}

# --- Ön kontroller
if ($Version -notmatch '^\d+\.\d+\.\d+$') { Fail "Sürüm X.Y.Z biçiminde olmalı (ör. 1.2.0). Verilen: $Version" }
$tag = "v$Version"
$csproj = "src/GunlukArsiv/GunlukArsiv.csproj"
$current = ([regex]::Match([IO.File]::ReadAllText((Join-Path $root $csproj)), '<Version>([^<]+)</Version>')).Groups[1].Value
if (-not $current) { Fail "$csproj içinde <Version> bulunamadı." }
if ([Version]$Version -le [Version]$current) { Fail "Yeni sürüm ($Version) mevcut sürümden ($current) büyük olmalı." }

$branch = (Invoke-Git rev-parse --abbrev-ref HEAD).Trim()
if ($branch -ne "main") { Fail "Yayın yalnızca main dalından yapılır (şu an: $branch)." }
if (Invoke-Git status --porcelain) { Fail "Commit edilmemiş değişiklikler var. Önce onları commit edin." }
if (Invoke-Git tag --list $tag) { Fail "$tag etiketi zaten var." }
if (-not $NoPush -and -not $DryRun) {
    Invoke-Git fetch origin --tags --quiet | Out-Null
    if (Invoke-Git tag --list $tag) { Fail "$tag etiketi GitHub'da zaten var." }
    $behind = (Invoke-Git rev-list --count HEAD..origin/main).Trim()
    if ($behind -ne "0") { Fail "Yerel main, GitHub'daki main'in $behind commit gerisinde. Önce 'git pull' yapın." }
}

$changelog = [IO.File]::ReadAllText((Join-Path $root "CHANGELOG.md"))
$m = [regex]::Match($changelog, '(?s)## \[Yayımlanmamış\][ \t]*\r?\n(.*?)(?=\r?\n## \[|\z)')
if (-not $m.Success) { Fail "CHANGELOG.md içinde '## [Yayımlanmamış]' bölümü bulunamadı." }
if (-not $m.Groups[1].Value.Trim()) { Fail "CHANGELOG.md'deki '## [Yayımlanmamış]' bölümü boş. Önce bu sürümdeki değişiklikleri oraya yazın." }

Write-Host "Sürüm $current -> $Version" -ForegroundColor Cyan

# --- Dosyaları güncelle
$date = Get-Date -Format "yyyy-MM-dd"
Update-File $csproj { param($t) $t -replace '<Version>[^<]+</Version>', "<Version>$Version</Version>" }
Update-File "installer/setup.iss" { param($t) ($t -replace '#define AppVersion "[^"]+"', "#define AppVersion `"$Version`"") -replace '/DAppVersion=[\d.]+', "/DAppVersion=$Version" }
Update-File "scripts/build-installer.ps1" { param($t) ($t -replace '\[string\]\$Version = "[^"]+"', "[string]`$Version = `"$Version`"") -replace '\[-Version [\d.]+\]', "[-Version $Version]" }
foreach ($f in "README.md", "README.en.md", "tests/installer-test.ps1") {
    Update-File $f { param($t) ($t -replace 'Setup-v\d+\.\d+\.\d+\.exe', "Setup-v$Version.exe") -replace '-Version \d+\.\d+\.\d+', "-Version $Version" }
}
Update-File "CHANGELOG.md" { param($t) $t.Replace("## [Yayımlanmamış]", "## [Yayımlanmamış]`n`n## [$Version] - $date") }

if ($DryRun) {
    Write-Host "`n--- Deneme modu: değişiklikler" -ForegroundColor Yellow
    git --no-pager diff --stat
    git --no-pager diff -- CHANGELOG.md $csproj
    git checkout -- . | Out-Null
    Write-Host "`nDeneme modu: dosyalar eski hâline döndürüldü, hiçbir şey commit edilmedi veya gönderilmedi." -ForegroundColor Yellow
    exit 0
}

# --- Test
if (-not $SkipTests) {
    Write-Host "Testler çalışıyor..." -ForegroundColor Cyan
    dotnet test GunlukArsiv.sln -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) {
        git checkout -- . | Out-Null
        Fail "Testler başarısız. Değişiklikler geri alındı, hiçbir şey yayımlanmadı."
    }
}

# --- Commit, etiket, gönder
Invoke-Git add -A | Out-Null
Invoke-Git commit -q -m "Sürüm $Version" | Out-Null
Invoke-Git tag -a $tag -m "GunlukArsiv $Version" | Out-Null
Write-Host "Commit ve $tag etiketi oluşturuldu." -ForegroundColor Green

if ($NoPush) {
    Write-Host "Gönderilmedi (-NoPush). Göndermek için: git push origin main; git push origin $tag"
    exit 0
}

Invoke-Git push origin main | Out-Null
Invoke-Git push origin $tag | Out-Null
Write-Host "main ve $tag GitHub'a gönderildi. Yayın iş akışı: https://github.com/omurbektass/gunlukarsiv/actions" -ForegroundColor Green
