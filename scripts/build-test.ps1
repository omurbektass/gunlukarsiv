# Yerelde denemek için ayrı kimlikli TEST sürümü üretir (kurulum dosyası yoktur, kararlı sürümün üzerine kurulmaz).
# Ayarlar %APPDATA%\GunlukArsiv-Test, günlükler Belgeler\GunlukArsiv-Test\Gunlukler altında tutulur; gerçek günlüklere
# varsayılan olarak erişmez ve kararlı sürümle aynı anda açılabilir.
# Kullanım: powershell -ExecutionPolicy Bypass -File scripts/build-test.ps1 [-SkipTests] [-Run]
param([switch]$SkipTests, [switch]$Run)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src\GunlukArsiv\GunlukArsiv.csproj"
$out = Join-Path $root "artifacts\test\GunlukArsiv-Test"

$version = ([regex]::Match([IO.File]::ReadAllText($project), '<Version>([^<]+)</Version>')).Groups[1].Value
$branch = (& git -C $root rev-parse --abbrev-ref HEAD 2>$null)
if (-not $branch) { $branch = "yerel" }
$label = ($branch -replace '[^A-Za-z0-9]+', '.').Trim('.')

if (-not $SkipTests) {
    dotnet test (Join-Path $root "GunlukArsiv.sln") -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "Testler başarısız; test sürümü üretilmedi." }
}

if (Test-Path $out) { Remove-Item -Recurse -Force $out }
dotnet publish $project -c Release -r win-x64 --self-contained true -p:TestEdition=true `
    -p:Version="$version-test.$label" -p:DebugType=none -o $out --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Test sürümü derlenemedi." }

# Exe adı farklı olsun ki görev çubuğunda ve süreç listesinde kararlı sürümle karışmasın.
Move-Item (Join-Path $out "GunlukArsiv.exe") (Join-Path $out "GunlukArsiv-Test.exe") -Force
$exe = Join-Path $out "GunlukArsiv-Test.exe"
Write-Host "Test sürümü hazır: $exe  (sürüm $version-test.$label)" -ForegroundColor Green
if ($Run) { Start-Process $exe }
