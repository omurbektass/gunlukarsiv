# Daktilo sesleri doğrulaması: gerçek klavye girişiyle (SendInput) yazar ve uygulamanın hangi sesi çaldığını
# GUNLUKARSIV_SOUND_TRACE iz dosyasından okur. Ses düzeyi %1 kullanılır (duyulmaz, ama bütün yol çalışır).
# Panoya dokunan kopyala/yapıştır burada denenmez (kullanıcının panosunu değiştirir); onlar birim testlerindedir.
# Gerçek ayarlara ve günlüklere dokunmaz (geçici klasör + GUNLUKARSIV_SETTINGS).
# Kullanım: powershell -ExecutionPolicy Bypass -File tests/sound-check.ps1 -Exe <GunlukArsiv.exe>
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$ScreenshotDir = ""
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Threading;
public static class Kb {
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit, Size = 40)] struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEYBDINPUT ki; }
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    const uint KEYUP = 2, UNICODE = 4;
    static void Send(ushort vk, ushort scan, uint flags) {
        var i = new INPUT[2];
        i[0].type = 1; i[0].ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags };
        i[1].type = 1; i[1].ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags | KEYUP };
        SendInput(2, i, Marshal.SizeOf(typeof(INPUT)));
    }
    public static void Key(ushort vk) { Send(vk, 0, 0); Thread.Sleep(40); }
    // Basılı tutma: tuş bırakılmadan art arda gelen basmaları Windows "tekrar" olarak işaretler.
    public static void Hold(ushort vk, int repeats, int delay) {
        var down = new INPUT[1]; down[0].type = 1; down[0].ki = new KEYBDINPUT { wVk = vk };
        for (var n = 0; n <= repeats; n++) { SendInput(1, down, Marshal.SizeOf(typeof(INPUT))); Thread.Sleep(delay); }
        var up = new INPUT[1]; up[0].type = 1; up[0].ki = new KEYBDINPUT { wVk = vk, dwFlags = KEYUP };
        SendInput(1, up, Marshal.SizeOf(typeof(INPUT)));
        Thread.Sleep(60);
    }
    public static void Chord(ushort mod, ushort vk) {
        var i = new INPUT[4];
        i[0].type = 1; i[0].ki = new KEYBDINPUT { wVk = mod };
        i[1].type = 1; i[1].ki = new KEYBDINPUT { wVk = vk };
        i[2].type = 1; i[2].ki = new KEYBDINPUT { wVk = vk, dwFlags = KEYUP };
        i[3].type = 1; i[3].ki = new KEYBDINPUT { wVk = mod, dwFlags = KEYUP };
        SendInput(4, i, Marshal.SizeOf(typeof(INPUT)));
        Thread.Sleep(60);
    }
    // Oklar "genişletilmiş" tuşlardır; bayrak olmadan Shift+ok sayısal tuş takımı gibi yorumlanır ve seçim yapmaz.
    public static void ChordExt(ushort mod, ushort vk) {
        var i = new INPUT[4];
        i[0].type = 1; i[0].ki = new KEYBDINPUT { wVk = mod };
        i[1].type = 1; i[1].ki = new KEYBDINPUT { wVk = vk, dwFlags = 1 };
        i[2].type = 1; i[2].ki = new KEYBDINPUT { wVk = vk, dwFlags = 1 | KEYUP };
        i[3].type = 1; i[3].ki = new KEYBDINPUT { wVk = mod, dwFlags = KEYUP };
        SendInput(4, i, Marshal.SizeOf(typeof(INPUT)));
        Thread.Sleep(60);
    }
    public static void Text(string s, int delay) {
        foreach (var c in s) {
            if (c == '\n') Send(0x0D, 0, 0); else Send(0, c, UNICODE);
            Thread.Sleep(delay);
        }
    }
}
"@

$failures = @()
function Check($name, $condition) {
    if ($condition) { Write-Host "  [OK]   $name" -ForegroundColor Green }
    else { Write-Host "  [HATA] $name" -ForegroundColor Red; $script:failures += $name }
}

function Save-Shot($handle, $name) {
    if (-not $ScreenshotDir) { return }
    $path = Join-Path $ScreenshotDir $name
    $r = New-Object Kb+RECT
    [Kb]::GetWindowRect($handle, [ref]$r) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($r.R - $r.L), ($r.B - $r.T))
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    [Kb]::PrintWindow($handle, $hdc, 2) | Out-Null
    $g.ReleaseHdc($hdc); $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    Write-Host "  Ekran görüntüsü: $path"
}

# Pencerenin bir bölgesindeki en koyu piksel (0 = siyah, 255 = beyaz). Bölge pencereye göre oranlarla verilir.
function Assert-Foreground($handle) {
    if ([Kb]::GetForegroundWindow() -ne $handle) {
        [Kb]::SetForegroundWindow($handle) | Out-Null
        Start-Sleep -Milliseconds 300
    }
    if ([Kb]::GetForegroundWindow() -ne $handle) {
        throw "Uygulama penceresi önde değil; tuşlar başka pencereye gitmesin diye durduruldu."
    }
}

function Start-App($settings) {
    [System.IO.File]::WriteAllText($settingsPath, ($settings | ConvertTo-Json))
    $p = Start-Process -FilePath $Exe -PassThru
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep -Milliseconds 250
        $p.Refresh()
        if ($p.MainWindowHandle -ne [IntPtr]::Zero) { break }
    }
    Start-Sleep -Milliseconds 1500
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, "Editor")
    $editor = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if ($null -eq $editor) { throw "Yazı alanı bulunamadı." }
    $editor.SetFocus()
    Start-Sleep -Milliseconds 400
    return $p
}

function Stop-App($p) {
    Start-Sleep -Milliseconds 1500   # otomatik kayıt (750 ms) bitsin
    [Kb]::PostMessage($p.MainWindowHandle, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    if (-not $p.WaitForExit(10000)) { $p.Kill(); throw "Uygulama kapanmadı." }
}

# İz satırı: "<tür>[+]<TAB><profil>" ("+" basılı tutulan tuşun tekrarı).
function Read-Trace {
    if (-not (Test-Path $tracePath)) { return @() }
    return @([System.IO.File]::ReadAllLines($tracePath) | Where-Object { $_ } | ForEach-Object { $_.Split("`t")[0] })
}

function Read-TraceProfiles {
    if (-not (Test-Path $tracePath)) { return @() }
    return @([System.IO.File]::ReadAllLines($tracePath) | Where-Object { $_ } | ForEach-Object { $_.Split("`t")[1] } | Select-Object -Unique)
}

function Find-Id($root, $id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Reset-Trace { if (Test-Path $tracePath) { Remove-Item $tracePath } }

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("GunlukArsivSes-" + [Guid]::NewGuid().ToString("N"))
$journal = Join-Path $work "Gunlukler"
New-Item -ItemType Directory -Force -Path $work | Out-Null
$settingsPath = Join-Path $work "settings.json"
$tracePath = Join-Path $work "ses-izi.txt"
$env:GUNLUKARSIV_SETTINGS = $settingsPath
$env:GUNLUKARSIV_SOUND_TRACE = $tracePath
$todayFile = Join-Path $journal ("{0:yyyy}\{0:MM}\{0:yyyy-MM-dd}.txt" -f (Get-Date))
$base = @{ JournalFolder = $journal; Theme = "Light"; Language = "tr"; WindowWidth = 1180; WindowHeight = 760;
           StartupAnimation = $false; TypewriterSound = $true; TypewriterSoundVolume = 1 }

try {
    Write-Host "1) Bütün sesler açık"
    $p = Start-App $base
    $h = $p.MainWindowHandle
    Reset-Trace
    Assert-Foreground $h
    [Kb]::Text("ğü ş", 120)                 # 4 karakter: tuş, tuş, boşluk, tuş
    [Kb]::Key(0x0D)                          # Enter
    Start-Sleep -Milliseconds 120
    [Kb]::Key(0x08)                          # Backspace
    Assert-Foreground $h
    foreach ($vk in 0x25, 0x25, 0x26, 0x28, 0x24, 0x23, 0x10, 0x11, 0x71) {   # oklar, Home/End, Shift, Ctrl, F2
        [Kb]::Key($vk); Start-Sleep -Milliseconds 60
    }
    [Kb]::Key(0x24)                          # Home
    [Kb]::ChordExt(0x10, 0x27)               # Shift+Sağ: metin seçme
    Start-Sleep -Milliseconds 120
    [Kb]::Key(0x2E)                          # Delete: seçimi siler
    Start-Sleep -Milliseconds 120
    [Kb]::Key(0x23)                          # End
    [Kb]::Key(0x2E)                          # sonda Delete: silinecek bir şey yok, ses yok
    [Kb]::Chord(0x11, 0x41)                  # Ctrl+A
    [Kb]::Key(0x12)                          # tek başına Alt (odağı menü erişimine alır; en sona)
    Start-Sleep -Milliseconds 400
    $trace = Read-Trace
    Write-Host ("    iz: " + ($trace -join ", "))
    Check "Karakter, boşluk, satır geçişi ve silme doğru sesleri çaldı" (($trace -join ",") -eq "Key,Key,Space,Key,Return,Delete,Delete")
    Stop-App $p
    $saved = [System.IO.File]::ReadAllText($todayFile)
    Check "Yazılanlar otomatik kaydedildi (sesler kaydı etkilemedi)" ($saved -eq "ü ş")
    $stored = Get-Content $settingsPath -Raw | ConvertFrom-Json
    Check "Ses ayarları kapanınca korundu" ($stored.TypewriterSound -eq $true -and $stored.TypewriterSoundVolume -eq 1)
    Check "Eski ayar dosyasında profil yoktu: Yumuşak Daktilo çaldı" ((Read-TraceProfiles) -join "," -eq "SoftTypewriter")

    Write-Host "2) Satır geçişi, boşluk ve silme sesleri kapalı"
    $s = $base.Clone(); $s.TypewriterSoundReturn = $false; $s.TypewriterSoundSpace = $false; $s.TypewriterSoundDelete = $false
    $p = Start-App $s
    $h = $p.MainWindowHandle
    Reset-Trace
    Assert-Foreground $h
    [Kb]::Key(0x23)
    [Kb]::Text("a b", 120)
    [Kb]::Key(0x0D); Start-Sleep -Milliseconds 120
    [Kb]::Key(0x08); Start-Sleep -Milliseconds 300
    $trace = Read-Trace
    Write-Host ("    iz: " + ($trace -join ", "))
    Check "Yalnızca karakter sesleri çaldı" (($trace -join ",") -eq "Key,Key")
    Stop-App $p

    Write-Host "3) Daktilo sesi kapalı"
    $s = $base.Clone(); $s.TypewriterSound = $false
    $p = Start-App $s
    $h = $p.MainWindowHandle
    Reset-Trace
    Assert-Foreground $h
    [Kb]::Text("x y", 120)
    [Kb]::Key(0x0D); [Kb]::Key(0x08)
    Start-Sleep -Milliseconds 300
    Check "Ana anahtar kapalıyken hiç ses çalmadı" ((Read-Trace).Count -eq 0)
    Stop-App $p
    $stored = Get-Content $settingsPath -Raw | ConvertFrom-Json
    Check "Alt seçenekler ana anahtar kapalıyken silinmedi" ($stored.TypewriterSoundSpace -eq $true -and $stored.TypewriterSoundReturn -eq $true)

    Write-Host "4) Basılı tutulan Backspace"
    Remove-Item $todayFile -ErrorAction SilentlyContinue
    $p = Start-App $base
    $h = $p.MainWindowHandle
    Assert-Foreground $h
    [Kb]::Key(0x23)
    [Kb]::Text("abcdefghij", 60)
    Start-Sleep -Milliseconds 200
    Reset-Trace
    [Kb]::Hold(0x08, 5, 45)                  # 1 basma + 5 otomatik tekrar
    Start-Sleep -Milliseconds 200
    $trace = Read-Trace
    Write-Host ("    iz: " + ($trace -join ", "))
    Check "Basılı Backspace: ilk silme normal, tekrarlar ayrı (daha kısık) işaretli" (($trace -join ",") -eq "Delete,Delete+,Delete+,Delete+,Delete+,Delete+")
    Reset-Trace
    [Kb]::Key(0x24)                          # Home: başta Backspace silmez
    [Kb]::Hold(0x08, 3, 45)
    Start-Sleep -Milliseconds 200
    Check "Silinecek bir şey yokken basılı Backspace sessiz" ((Read-Trace).Count -eq 0)
    Stop-App $p
    Check "Basılı Backspace 6 karakter sildi" ([System.IO.File]::ReadAllText($todayFile) -eq "abcd")

    Write-Host "5) Ayarlar: profil değişimi ve ses deneme alanı"
    Remove-Item $todayFile -ErrorAction SilentlyContinue
    $p = Start-App $base
    $h = $p.MainWindowHandle
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
    $settingsBtn = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button))) |
        Where-Object { $_.Current.Name -in @("Ayarlar", "Settings") } | Select-Object -First 1
    $settingsBtn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 800
    $combo = Find-Id $root "SoundProfileCombo"
    $box = Find-Id $root "SoundTestBox"
    Check "Profil seçimi ve deneme alanı ayarlarda" ($null -ne $combo -and $null -ne $box)
    $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Start-Sleep -Milliseconds 300
    $item = $combo.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) |
        Where-Object { $_.Current.Name -like "*Deep Thock*" } | Select-Object -First 1
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
    Start-Sleep -Milliseconds 300
    $variation = Find-Id $root "SoundVariationToggle"
    $variation.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    $box.SetFocus()
    Start-Sleep -Milliseconds 300
    Reset-Trace
    Assert-Foreground $h
    [Kb]::Text("a b", 120)
    [Kb]::Key(0x0D); Start-Sleep -Milliseconds 120
    [Kb]::Key(0x08); Start-Sleep -Milliseconds 300
    $trace = Read-Trace
    Write-Host ("    iz: " + ($trace -join ", ") + " / profil: " + ((Read-TraceProfiles) -join ","))
    Check "Deneme alanında karakter, boşluk, Enter ve silme sesleri çaldı" (($trace -join ",") -eq "Key,Space,Key,Return,Delete")
    Check "Yeni profil yeniden başlatmadan duyuldu" ((Read-TraceProfiles) -join "," -eq "DeepThock")
    Save-Shot $h "ses-ayarlari.png"
    Stop-App $p
    Check "Deneme alanındaki metin günlüğe kaydedilmedi" (-not (Test-Path $todayFile) -or -not ([System.IO.File]::ReadAllText($todayFile).Contains("a b")))
    $stored = Get-Content $settingsPath -Raw | ConvertFrom-Json
    Check "Profil ve varyasyon seçimi kalıcı" ($stored.TypewriterSoundProfile -eq "DeepThock" -and $stored.TypewriterSoundVariation -eq $false)

    Write-Host "6) Açılış animasyonu sesi (Windows animasyon efektleri açık ve kapalı)"
    foreach ($motion in "reduced", "full") {
        $env:GUNLUKARSIV_STARTUP_MOTION = $motion
        Reset-Trace
        $s = $base.Clone(); $s.StartupAnimation = $true; $s.StartupAnimationSound = $true
        $p = Start-App $s
        Start-Sleep -Milliseconds 2500
        $startup = @(Read-Trace | Where-Object { $_ -like "Startup*" })
        Write-Host ("    $motion iz: " + ($startup -join ", "))
        $expected = if ($motion -eq "reduced") { 3 } else { 13 }
        Check "Açılış sesi çaldı ($motion)" ($startup.Count -eq $expected -and $startup[-1] -eq "StartupSettle")
        Stop-App $p
        Reset-Trace
        $s.StartupAnimationSound = $false
        $p = Start-App $s
        Start-Sleep -Milliseconds 2500
        Check "Açılış sesi kapalıyken sessiz ($motion)" (@(Read-Trace | Where-Object { $_ -like "Startup*" }).Count -eq 0)
        Stop-App $p
    }
    Remove-Item Env:\GUNLUKARSIV_STARTUP_MOTION
}
finally {
    if ($p -and -not $p.HasExited) { $p.Kill() }
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}

if ($failures.Count -gt 0) {
    Write-Host "`nBaşarısız: $($failures.Count)" -ForegroundColor Red
    exit 1
}
Write-Host "`nTüm daktilo sesi testleri geçti." -ForegroundColor Green
