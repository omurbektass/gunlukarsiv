# Yeni sürüm yayımlar. main korumalı olduğu (değişiklikler yalnızca PR ile girer) için iki aşamalıdır:
#
#   1) Hazırla:  scripts/release.ps1 -Stage Prepare -Version 1.2.0 [-DryRun] [-NoPush] [-SkipTests]
#      origin/develop'tan release/v1.2.0 branch'i açar; sürüm numarasını her yerde günceller, CHANGELOG'daki
#      "Yayımlanmamış" bölümünü sürüme çevirir, testleri çalıştırır, "Sürüm 1.2.0" commit'ini atar, branch'i gönderir
#      ve main'e Pull Request açma bağlantısını yazar.
#   2) PR GitHub'da main'e merge edilir.
#   3) Yayımla:  scripts/release.ps1 -Stage Publish -Version 1.2.0 [-DryRun] [-NoPush]
#      origin/main'deki sürümün 1.2.0 olduğunu doğrular, v1.2.0 etiketini origin/main'e atıp gönderir ve main'i
#      develop'a geri alır. Etiket gidince .github/workflows/release.yml kurulumu üretip GitHub Releases'e yükler.
#
# Yalnızca proje sahibinin açık onayıyla çalıştırılır (bkz. CLAUDE.md: sürüm, push ve Release onay ister).
param(
    [Parameter(Mandatory = $true)][ValidateSet("Prepare", "Publish")][string]$Stage,
    [Parameter(Mandatory = $true)][string]$Version,
    [switch]$DryRun,
    [switch]$NoPush,
    [switch]$SkipTests
)
$ErrorActionPreference = "Stop"
# git çıktısı UTF-8; konsolun kod sayfası (Türkçe Windows'ta 857) Türkçe harfleri bozup CHANGELOG başlığını bulunamaz yapar.
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$repoUrl = "https://github.com/omurbektass/gunlukarsiv"

function Fail($message) { Write-Host "HATA: $message" -ForegroundColor Red; exit 1 }

# git ilerleme mesajlarını stderr'e yazar; PowerShell 5.1 bunları hata saymasın diye burada "Continue" kullanılır.
function Invoke-Git {
    $ErrorActionPreference = "Continue"
    $out = & git.exe @args 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { Fail "git $($args -join ' ') başarısız:`n$($out -join "`n")" }
    $out
}

function Test-GitRef($ref) {
    $ErrorActionPreference = "Continue"
    & git.exe rev-parse --verify --quiet $ref 2>$null | Out-Null
    $LASTEXITCODE -eq 0
}

function Read-Version($text) { ([regex]::Match($text, '<Version>([^<]+)</Version>')).Groups[1].Value }

# Dosyayı kodlamasını (BOM) koruyarak okuyup yazar.
function Update-File($path, [scriptblock]$change) {
    $full = Join-Path $root $path
    $bytes = [IO.File]::ReadAllBytes($full)
    $bom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $skip = if ($bom) { 3 } else { 0 }
    $text = [Text.Encoding]::UTF8.GetString($bytes, $skip, $bytes.Length - $skip)
    $new = & $change $text
    if ($new -ne $text) {
        [IO.File]::WriteAllText($full, $new, (New-Object Text.UTF8Encoding($bom)))
        Write-Host "  güncellendi: $path"
    }
}

# --- Ortak ön kontroller
if ($Version -notmatch '^\d+\.\d+\.\d+$') { Fail "Sürüm X.Y.Z biçiminde olmalı (ör. 1.2.0). Verilen: $Version" }
$tag = "v$Version"
$releaseBranch = "release/$tag"
$csproj = "src/GunlukArsiv/GunlukArsiv.csproj"
if (Invoke-Git status --porcelain) { Fail "Commit edilmemiş değişiklikler var. Önce onları commit edin." }
Invoke-Git fetch origin --tags --prune --quiet | Out-Null
if (Test-GitRef "refs/tags/$tag") { Fail "$tag etiketi zaten var." }
foreach ($b in "origin/main", "origin/develop") { if (-not (Test-GitRef $b)) { Fail "$b bulunamadı." } }
$startBranch = (Invoke-Git rev-parse --abbrev-ref HEAD) -join ""

if ($Stage -eq "Prepare") {
    $current = Read-Version ((Invoke-Git show "origin/develop:$csproj") -join "`n")
    if (-not $current) { Fail "$csproj içinde <Version> bulunamadı." }
    if ([Version]$Version -le [Version]$current) { Fail "Yeni sürüm ($Version) develop'taki sürümden ($current) büyük olmalı." }
    if ((Test-GitRef "refs/heads/$releaseBranch") -or (Test-GitRef "origin/$releaseBranch")) { Fail "$releaseBranch branch'i zaten var." }

    $changelog = (Invoke-Git show "origin/develop:CHANGELOG.md") -join "`n"
    $m = [regex]::Match($changelog, '(?s)## \[Yayımlanmamış\][ \t]*\r?\n(.*?)(?=\r?\n## \[|\z)')
    if (-not $m.Success) { Fail "CHANGELOG.md içinde '## [Yayımlanmamış]' bölümü bulunamadı." }
    if (-not $m.Groups[1].Value.Trim()) { Fail "develop'taki CHANGELOG.md '## [Yayımlanmamış]' bölümü boş. Önce bu sürümün değişikliklerini yazıp develop'a alın." }

    Invoke-Git switch -q -c $releaseBranch origin/develop | Out-Null
    Write-Host "Sürüm $current -> $Version ($releaseBranch, origin/develop'tan)" -ForegroundColor Cyan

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
        Invoke-Git checkout -- . | Out-Null
        Invoke-Git switch -q $startBranch | Out-Null
        Invoke-Git branch -q -D $releaseBranch | Out-Null
        Write-Host "`nDeneme modu: değişiklikler ve $releaseBranch geri alındı; hiçbir şey commit edilmedi veya gönderilmedi." -ForegroundColor Yellow
        exit 0
    }

    if (-not $SkipTests) {
        Write-Host "Testler çalışıyor..." -ForegroundColor Cyan
        dotnet test GunlukArsiv.sln -c Release --nologo -v q
        if ($LASTEXITCODE -ne 0) {
            Invoke-Git checkout -- . | Out-Null
            Invoke-Git switch -q $startBranch | Out-Null
            Invoke-Git branch -q -D $releaseBranch | Out-Null
            Fail "Testler başarısız. Değişiklikler ve $releaseBranch geri alındı, hiçbir şey yayımlanmadı."
        }
    }

    Invoke-Git add -A | Out-Null
    Invoke-Git commit -q -m "Sürüm $Version" | Out-Null
    Write-Host "$releaseBranch üzerinde 'Sürüm $Version' commit'i oluşturuldu." -ForegroundColor Green
    if ($NoPush) {
        Write-Host "Gönderilmedi (-NoPush). Göndermek için: git push -u origin $releaseBranch"
        exit 0
    }

    Invoke-Git push -u origin $releaseBranch | Out-Null
    Write-Host "$releaseBranch gönderildi." -ForegroundColor Green
    Write-Host "Şimdi main'e Pull Request açıp CI geçince merge edin:"
    Write-Host "  $repoUrl/compare/main...$($releaseBranch)?expand=1"
    Write-Host "Merge'den sonra: scripts/release.ps1 -Stage Publish -Version $Version"
    exit 0
}

# --- Publish: etiketi origin/main'e at
$mainVersion = Read-Version ((Invoke-Git show "origin/main:$csproj") -join "`n")
if ($mainVersion -ne $Version) {
    Fail "origin/main'deki sürüm $mainVersion, beklenen $Version. $releaseBranch PR'ı main'e merge edildi mi?"
}
$mainChangelog = (Invoke-Git show "origin/main:CHANGELOG.md") -join "`n"
if (-not $mainChangelog.Contains("## [$Version]")) { Fail "origin/main'deki CHANGELOG.md içinde '## [$Version]' bölümü yok." }
$mainSha = ((Invoke-Git rev-parse origin/main) -join "").Trim()

if ($DryRun) {
    Write-Host "Deneme modu: $tag etiketi $($mainSha.Substring(0, 7)) (origin/main) commit'ine atılacaktı; ardından main develop'a alınacaktı." -ForegroundColor Yellow
    exit 0
}

Invoke-Git tag -a $tag $mainSha -m "GunlukArsiv $Version" | Out-Null
Write-Host "$tag etiketi $($mainSha.Substring(0, 7)) (origin/main) commit'ine atıldı." -ForegroundColor Green

# main'deki sürüm commit'ini develop'a geri al (develop'ta ileri gitmiş değişiklikler korunur).
Invoke-Git switch -q develop | Out-Null
Invoke-Git merge --ff-only -q origin/develop | Out-Null
Invoke-Git merge -q --no-edit origin/main | Out-Null
Write-Host "main develop'a alındı." -ForegroundColor Green

if ($NoPush) {
    Write-Host "Gönderilmedi (-NoPush). Göndermek için: git push origin $tag; git push origin develop"
    exit 0
}

Invoke-Git push origin $tag | Out-Null
Invoke-Git push origin develop | Out-Null
if (Test-GitRef "refs/heads/$releaseBranch") { Write-Host "Yerel $releaseBranch branch'i artık gerekmiyor; silmek için: git branch -d $releaseBranch" }
Write-Host "$tag ve develop gönderildi. Yayın iş akışı: $repoUrl/actions" -ForegroundColor Green
