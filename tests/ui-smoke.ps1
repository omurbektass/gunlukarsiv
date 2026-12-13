# GunlukArsiv arayüz duman testi (UI Automation ile gerçek uygulama üzerinde).
# Gerçek ayarlarınıza ve günlüklerinize dokunmaz: geçici bir klasör ve GUNLUKARSIV_SETTINGS kullanır.
# Kullanım: powershell -ExecutionPolicy Bypass -File tests/ui-smoke.ps1 -Exe <GunlukArsiv.exe yolu> [-ScreenshotDir <klasör>] [-Theme Light|Dark]
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$ScreenshotDir = "",
    [string]$Theme = "Light",
    [string]$Language = "tr"
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Win {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
}
"@

$failures = @()
function Check($name, $condition) {
    if ($condition) { Write-Host "  [OK]   $name" -ForegroundColor Green }
    else { Write-Host "  [HATA] $name" -ForegroundColor Red; $script:failures += $name }
}

function Save-WindowImage($handle, $name) {
    if (-not $ScreenshotDir) { return }
    $path = Join-Path $ScreenshotDir $name
    $r = New-Object Win+RECT
    [Win]::GetWindowRect($handle, [ref]$r) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($r.R - $r.L), ($r.B - $r.T))
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    [Win]::PrintWindow($handle, $hdc, 2) | Out-Null
    $g.ReleaseHdc($hdc); $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    Write-Host "  Ekran görüntüsü: $path"
}

function Start-App {
    $p = Start-Process -FilePath $Exe -PassThru
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep -Milliseconds 250
        $p.Refresh()
        if ($p.MainWindowHandle -ne [IntPtr]::Zero) { break }
    }
    Start-Sleep -Milliseconds 1200
    return $p
}

function Find-ById($root, $id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("GunlukArsivSmoke-" + [Guid]::NewGuid().ToString("N"))
$journal = Join-Path $work "Gunlukler"
New-Item -ItemType Directory -Force -Path $work | Out-Null
$settingsPath = Join-Path $work "settings.json"
$settingsJson = @{ JournalFolder = $journal; Theme = $Theme; Language = $Language; WindowWidth = 1180; WindowHeight = 760 } | ConvertTo-Json
[System.IO.File]::WriteAllText($settingsPath, $settingsJson)
$env:GUNLUKARSIV_SETTINGS = $settingsPath
if ($ScreenshotDir) { New-Item -ItemType Directory -Force -Path $ScreenshotDir | Out-Null }

# Geçmiş günlükler (arşiv listesi için)
$today = Get-Date
$seed = @{ 1 = "Sabah yürüyüşü yaptım, deniz kenarı çok sakindi."; 3 = "Kitap okudum ve akşam arkadaşlarla buluştum."; 5 = "Yoğun bir iş günüydü."; 20 = "Ayın ilk günleri, yeni planlar yaptım."; 40 = "Geçen aydan bir not." }
foreach ($k in $seed.Keys) {
    $d = $today.AddDays(-$k)
    $dir = Join-Path $journal ("{0:yyyy}\{0:MM}" -f $d)
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $dir ("{0:yyyy-MM-dd}.txt" -f $d)), $seed[$k], (New-Object System.Text.UTF8Encoding($false)))
}
$todayFile = Join-Path $journal ("{0:yyyy}\{0:MM}\{0:yyyy-MM-dd}.txt" -f $today)

Write-Host "1) İlk açılış"
$sw = [System.Diagnostics.Stopwatch]::StartNew()
$proc = Start-App
$sw.Stop()
Check "Pencere açıldı ($([int]$sw.ElapsedMilliseconds) ms, 1,2 sn bekleme dahil)" ($proc.MainWindowHandle -ne [IntPtr]::Zero)
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
$editor = Find-ById $root "Editor"
Check "Yazı alanı bulundu" ($null -ne $editor)
$value = $editor.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
Check "Bugünün günlüğü boş açıldı" ($value.Current.Value -eq "")
Check "Boş günlük için dosya oluşturulmadı" (-not (Test-Path $todayFile))
Save-WindowImage $proc.MainWindowHandle "01-bos-gunluk-$($Theme.ToLower()).png"

Write-Host "2) Yazma ve otomatik kayıt"
$text = "Bugün harika bir gündü! 😀 Çağrı, Şule ve İlkay ile ığdır'a gittik.`r`nİkinci satır: ğüşöçİı 🎉"
$value.SetValue($text)
Start-Sleep -Milliseconds 1800
Check "Dosya otomatik kaydedildi" (Test-Path $todayFile)
if (Test-Path $todayFile) {
    $saved = [System.IO.File]::ReadAllText($todayFile, [System.Text.Encoding]::UTF8)
    Check "İçerik (Türkçe, emoji, satır sonu) birebir korundu" ($saved -ceq $text)
    $bytes = [System.IO.File]::ReadAllBytes($todayFile)
    Check "BOM'suz UTF-8" (-not ($bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB))
}
$todayFiles = @(Get-ChildItem $journal -Recurse -File | Where-Object { $_.Name -like ("{0:yyyy-MM-dd}*" -f $today) })
Check "Aynı gün için tek dosya var" ($todayFiles.Count -eq 1)
Save-WindowImage $proc.MainWindowHandle "02-yazilmis-gunluk-$($Theme.ToLower()).png"

Write-Host "3) Arama"
$search = Find-ById $root "SearchBox"
$search.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue("deniz")
Start-Sleep -Milliseconds 900
$all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
$names = @($all | ForEach-Object { $_.Current.Name })
Check "Arama sonucu gösterildi" (($names | Where-Object { $_ -match "1 sonuç|1 results" }).Count -ge 1)
Save-WindowImage $proc.MainWindowHandle "03-arama-$($Theme.ToLower()).png"
$search.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue("")
Start-Sleep -Milliseconds 400

Write-Host "4) Kapatma (bekleyen değişiklik dahil) ve yeniden açma"
$value.SetValue($text + "`r`nKapanmadan hemen önce eklendi.")
$wp = $root.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern)
$wp.Close()
$exited = $proc.WaitForExit(8000)
Check "Uygulama kapandı" $exited
$saved = [System.IO.File]::ReadAllText($todayFile, [System.Text.Encoding]::UTF8)
Check "Kapanırken bekleyen değişiklik kaydedildi" ($saved -ceq ($text + "`r`nKapanmadan hemen önce eklendi."))

$proc = Start-App
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
$editor = Find-ById $root "Editor"
$value = $editor.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
Check "Yeniden açılışta aynı günün günlüğü yüklendi" ($value.Current.Value -ceq $saved)

Write-Host "5) Geçmiş günlüğü açma ve düzenleme"
$past = $today.AddDays(-3)
$pastFile = Join-Path $journal ("{0:yyyy}\{0:MM}\{0:yyyy-MM-dd}.txt" -f $past)
$all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)))
$culture = if ($Language -eq "en") { [Globalization.CultureInfo]::GetCultureInfo("en-US") } else { [Globalization.CultureInfo]::GetCultureInfo("tr-TR") }
$label = if ($Language -eq "en") { $past.ToString("MMMM d, dddd", $culture) } else { $past.ToString("d MMMM, dddd", $culture) }
$btn = $all | Where-Object { $_.Current.Name -eq $label } | Select-Object -First 1
if ($null -eq $btn) {
    # Liste öğesinin adı içteki metinden gelir; metin öğesini arayıp üst düğmeyi bul.
    $textCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $label)
    $t = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $textCond)
    if ($t) { $btn = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($t) }
}
Check "Listede geçmiş günlük bulundu ($label)" ($null -ne $btn)
if ($btn) {
    $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 800
    Check "Geçmiş günlük yüklendi" ($value.Current.Value -ceq $seed[3])
    $value.SetValue($seed[3] + " (düzenlendi)")
    Start-Sleep -Milliseconds 1600
    Check "Geçmiş günlük kendi dosyasına kaydedildi" (([System.IO.File]::ReadAllText($pastFile)) -ceq ($seed[3] + " (düzenlendi)"))
    Check "Bugünün dosyası değişmedi" (([System.IO.File]::ReadAllText($todayFile)) -ceq $saved)
    Save-WindowImage $proc.MainWindowHandle "04-gecmis-gunluk-$($Theme.ToLower()).png"
}

Write-Host "6) Ayarlar ekranı"
$settingsBtn = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button))) |
    Where-Object { $_.Current.Name -in @("Ayarlar", "Settings") } | Select-Object -First 1
if ($settingsBtn) {
    $settingsBtn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 700
    Save-WindowImage $proc.MainWindowHandle "05-ayarlar-$($Theme.ToLower()).png"
}
Check "Ayarlar düğmesi bulundu" ($null -ne $settingsBtn)
$autoInstall = Find-ById $root "AutoInstallUpdatesToggle"
Check "Otomatik kurulum seçeneği var ve güncelleme denetimi kapalıyken pasif" ($autoInstall -and -not $autoInstall.Current.IsEnabled)

function Find-Button($name) {
    $cond = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)),
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}
function Invoke-El($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Select-Radio($name) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $r = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if ($r) { $r.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select() }
    return $null -ne $r
}

Write-Host "7) Tema ve dil değişimi (çalışma anında)"
$otherTheme = if ($Theme -eq "Dark") { "Açık" } else { "Koyu" }
Check "Tema değiştirildi ($otherTheme)" (Select-Radio $otherTheme)
Start-Sleep -Milliseconds 600
Check "Dil İngilizce yapıldı" (Select-Radio "English")
Start-Sleep -Milliseconds 900
Save-WindowImage $proc.MainWindowHandle "06-ayarlar-ingilizce-$($Theme.ToLower()).png"
$back = Find-Button "Back (Esc)"
Check "Arayüz metinleri İngilizceye geçti" ($null -ne $back)
if ($back) { Invoke-El $back; Start-Sleep -Milliseconds 500 }
$enHeader = $past.ToString("dddd, MMMM d, yyyy", [Globalization.CultureInfo]::GetCultureInfo("en-US"))
$hdr = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $enHeader)))
Check "Tarih başlığı İngilizce ($enHeader)" ($null -ne $hdr)
Start-Sleep -Milliseconds 700
Check "Dil ve tema ayarı kaydedildi" ((Get-Content $settingsPath -Raw) -match '"Language": "en"')

Write-Host "8) Odak modu"
$focusBtn = Find-Button "Focus mode (F11)"
Check "Odak modu düğmesi bulundu" ($null -ne $focusBtn)
if ($focusBtn) {
    Invoke-El $focusBtn; Start-Sleep -Milliseconds 800
    Check "Odak modunda dışa aktar düğmesi gizlendi" ($null -eq (Find-Button "Export entry (Ctrl+E)"))
    Check "Odak modunda yazı alanı duruyor" ($null -ne (Find-ById $root "Editor"))
    Save-WindowImage $proc.MainWindowHandle "07-odak-modu-$($Theme.ToLower()).png"
    $exitBtn = Find-Button "Exit focus mode (Esc)"
    if ($exitBtn) { Invoke-El $exitBtn; Start-Sleep -Milliseconds 600 }
    Check "Odak modundan çıkıldı" ($null -ne (Find-Button "Export entry (Ctrl+E)"))
}

Write-Host "9) Silme onayı (Hayır seçilince dosya korunur)"
$del = Find-Button "Delete entry"
if ($del) {
    # Invoke mesaj kutusu kapanana kadar bekleyebilir; ayrı iş parçacığında çağrılır.
    $ps = [PowerShell]::Create().AddScript({ param($e) $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }).AddArgument($del)
    $async = $ps.BeginInvoke()
    $dialog = $null
    for ($i = 0; $i -lt 20 -and -not $dialog; $i++) {
        Start-Sleep -Milliseconds 300
        $dialog = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children,
            (New-Object System.Windows.Automation.AndCondition(
                (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)),
                (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty, "#32770")))))
        if (-not $dialog) { $dialog = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty, "#32770"))) }
    }
    Check "Silme onay penceresi açıldı" ($null -ne $dialog)
    if ($dialog) {
        $txt = ($dialog.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join " "
        Check "Onay metni doğru" ($txt -match "Are you sure you want to delete this entry")
        # Standart Windows mesaj kutusu: "Hayır" (IDNO = 7) komutu doğrudan gönderilir.
        [Win]::PostMessage([IntPtr]$dialog.Current.NativeWindowHandle, 0x0111, [IntPtr]7, [IntPtr]::Zero) | Out-Null
        Start-Sleep -Milliseconds 800
        $still = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children,
            (New-Object System.Windows.Automation.AndCondition(
                (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)),
                (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty, "#32770")))))
        Check "Onay penceresi Hayır ile kapandı" ($null -eq $still)
        Check "Hayır seçildi, günlük dosyası korundu" (Test-Path $pastFile)
    }
    $ps.EndInvoke($async) | Out-Null; $ps.Dispose()
}

$root.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
Check "Uygulama ikinci kez kapandı" ($proc.WaitForExit(8000))
Check "Ayar dosyası kaydedildi" ((Get-Content $settingsPath -Raw) -match "WindowWidth")

Remove-Item Env:\GUNLUKARSIV_SETTINGS
Remove-Item -Recurse -Force $work
Write-Host ""
if ($failures.Count -eq 0) { Write-Host "Tüm UI duman testleri geçti." -ForegroundColor Green; exit 0 }
Write-Host "$($failures.Count) kontrol başarısız: $($failures -join '; ')" -ForegroundColor Red
exit 1
