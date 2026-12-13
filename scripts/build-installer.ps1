# GunlukArsiv'i self-contained olarak yayımlar ve Inno Setup ile kurulum dosyasını üretir.
# Kullanım: powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1 [-Version 1.3.0] [-SkipTests]
param(
    [string]$Version = "1.3.0",
    [switch]$SkipTests
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$publish = Join-Path $root "artifacts\publish"
$output = Join-Path $root "artifacts\installer"

if (-not $SkipTests) {
    dotnet test (Join-Path $root "GunlukArsiv.sln") -c Release
    if ($LASTEXITCODE -ne 0) { throw "Testler başarısız oldu." }
}

if (Test-Path $publish) { Remove-Item -Recurse -Force $publish }
dotnet publish (Join-Path $root "src\GunlukArsiv\GunlukArsiv.csproj") -c Release -r win-x64 --self-contained true `
    -p:PublishReadyToRun=true -p:Version=$Version -p:DebugType=none -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish başarısız oldu." }

$iscc = @(
    (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source,
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 (ISCC.exe) bulunamadı. https://jrsoftware.org/isinfo.php adresinden kurun." }

& $iscc "/DAppVersion=$Version" "/DPublishDir=$publish" "/DOutputDir=$output" (Join-Path $root "installer\setup.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup derlemesi başarısız oldu." }
Get-ChildItem $output -Filter "GunlukArsiv-Setup-v$Version.exe" | ForEach-Object {
    "{0}  ({1:N1} MB)" -f $_.FullName, ($_.Length / 1MB)
}
