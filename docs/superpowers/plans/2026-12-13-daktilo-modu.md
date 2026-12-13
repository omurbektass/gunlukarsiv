# Daktilo Modu Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Yazmaya başlayınca editörün yakınlaşıp imleci yatayda (kamera) ve dikeyde (sabit yükseklik) izlediği, üst satırların sise gömüldüğü, yazma bırakılınca normale dönen "daktilo modu".

**Architecture:** Mantık iki saf, birim testli sınıfta: durum/zamanlama (`TypewriterModeTracker`) ve kamera/sis hesapları (`TypewriterCamera`). Görsel uygulama `Views/TypewriterPresenter.cs` içinde: mevcut `Editor` TextBox'ına dokunmadan kapsayıcısına `ScaleTransform` + `TranslateTransform`, TextBox'ın iç ScrollViewer'ına animasyonlu dikey ofset, kapsayıcıya `OpacityMask` (sis), çevre öğelere opaklık animasyonu. `MainWindow` yalnızca olayları bağlar.

**Tech Stack:** .NET 10 WPF, C#, xUnit. Harici bağımlılık yok.

**Spec:** `docs/superpowers/specs/2026-12-13-daktilo-modu-design.md`

## Global Constraints

- Yakınlaşma ~1,25 kat; etkin satır görünür alanın üstten ~%40'ında; giriş ~0,6 sn, çıkış ~0,8 sn, takip hareketi ~150 ms, ivmeli (CubicEase/QuadraticEase).
- Bekleme süresi varsayılan 10 sn, ayarlanabilir 5–30 sn; "Daktilo modu" varsayılan açık.
- Yalnızca yazma başlatır (harf/IME metni, Enter, Backspace, Delete, Tab, yapıştırma). Ok tuşları, fare, kısayollar başlatmaz.
- Esc, fareyle tıklama/kaydırma, başka güne geçiş, ayarların açılması dönüşü hemen başlatır.
- Sis: etkin satırın hemen üstü hafif soluk, ~3–4 satır yukarıda neredeyse görünmez; etkin satır ve altı tam net.
- Kenar menüsü, tarih başlığı, durum çubuğu soluklaşır (kaybolmaz).
- Windows'ta animasyonlar kapalıysa (`SystemParameters.ClientAreaAnimation == false`) süreler 0.
- Efekt kapalıyken bugünkü davranış birebir aynı kalır. Metin, kayıt, imleç, seçim, geri alma, Türkçe giriş etkilenmez.
- Harici kütüphane yok. Ayar dosyası geriye uyumlu (eksik alanlar varsayılana düşer).
- Arayüz metinleri `Resources/strings.tsv` → `bash scripts/generate-strings.sh`. `.ps1` dosyaları UTF-8 BOM'lu.

## Review Focus

1. **Türkçe/IME girişi (ğ, ş, ı, İ, ölü tuşlar):** modu başlatmalı, karakterler bozulmamalı → Task 6 UI betiği "ğüşıöçİ 🙂" yazıp dosya içeriğini bayt bayt karşılaştırır.
2. **Başka güne geçiş / gece yarısı / ilk yükleme (programatik metin değişimi):** modu başlatmamalı, etkinse kapatmalı → Task 2 `Cancel` testi; Task 5 yalnızca giriş olaylarını dinler, `EntryLoaded`'da `Cancel` çağırır.
3. **Kısa veya boş günlük, belgenin başı/sonu:** dikey/yatay ofset negatif veya içerik dışına çıkmamalı → Task 3 sınır testleri.
4. **Mod etkinken ayarın kapatılması, pencere yeniden boyutlanması, F11'e geçiş:** anında normale dönmeli / yeniden hesaplamalı → Task 2 `Enabled=false` testi; Task 5 `SizeChanged` ve `IsFocusMode` değişiminde `Follow()`.
5. **Geçersiz ayar değeri (elle düzenlenmiş settings.json: 0, 999, NaN):** 5–30'a sıkıştırılmalı → Task 1 `Normalize` testi.

---

### Task 1: Ayar modeli

**Files:**
- Modify: `src/GunlukArsiv/Models/AppSettings.cs`
- Test: `tests/GunlukArsiv.Tests/SettingsServiceTests.cs`

**Interfaces:**
- Produces: `AppSettings.TypewriterMode : bool` (varsayılan `true`), `AppSettings.TypewriterIdleSeconds : double` (varsayılan `10`), `AppSettings.MinTypewriterIdleSeconds = 5`, `AppSettings.MaxTypewriterIdleSeconds = 30` (const double).

- [ ] **Step 1: Failing tests** — `TypewriterDefaults_AreOnAndTenSeconds` (`new AppSettings()` → `true`, `10`); `Normalize_ClampsTypewriterIdle` (`[InlineData(0, 5)] [InlineData(999, 30)] [InlineData(double.NaN, 10)] [InlineData(12, 12)]`); `OldSettingsFile_WithoutTypewriterFields_UsesDefaults` (JSON'da alan yok → `true`, `10`, `SettingsService.Load` ile).
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~SettingsServiceTests"` → FAIL (özellik yok).
- [ ] **Step 3: Implement** özellikleri ve `Normalize` içinde mevcut `Clamp(value, min, max, fallback)` ile sıkıştırmayı.
- [ ] **Step 4: Run** aynı komut → PASS.
- [ ] **Step 5: Commit** `git commit -m "Daktilo modu ayarları"`.

### Task 2: Durum ve zamanlama — `TypewriterModeTracker`

**Files:**
- Create: `src/GunlukArsiv/Services/TypewriterModeTracker.cs`
- Test: `tests/GunlukArsiv.Tests/TypewriterModeTrackerTests.cs`

**Interfaces:**
- Produces:
  - `public sealed class TypewriterModeTracker`
  - `bool Enabled { get; set; }` — `false` yapılınca etkinse hemen çıkar.
  - `TimeSpan IdleTimeout { get; set; }`
  - `bool IsActive { get; }`
  - `event EventHandler? Entered; event EventHandler? Exited;`
  - `void NotifyTyping(DateTime now)` — `Enabled` ise etkinleştirir (ilk seferde `Entered`), son yazma zamanını günceller.
  - `void Tick(DateTime now)` — etkinse ve `now - lastTyping >= IdleTimeout` ise çıkar (`Exited`).
  - `void Cancel()` — etkinse çıkar.
  - `static bool IsTypingKey(Key key, ModifierKeys modifiers)` — `Enter, Back, Delete, Tab` ve değiştirici `None` ya da `Shift` ise `true`; `Ctrl+V` `true`; diğer her şey (oklar, Home/End, PageUp/Down, Ctrl+S, Ctrl+Z, F11, Esc) `false`.

- [ ] **Step 1: Failing tests**
  - `Typing_Enters_Once` (iki `NotifyTyping` → `Entered` 1 kez, `IsActive` true)
  - `Tick_BeforeTimeout_StaysActive` (t0 yazma, t0+9.9 sn tick, timeout 10 → aktif)
  - `Tick_AfterTimeout_Exits` (t0+10 sn → `Exited` 1 kez, `IsActive` false)
  - `TypingResetsTimer` (t0, t0+8 yazma, t0+15 tick → aktif; t0+18 tick → çıkar)
  - `Disabled_IgnoresTyping` (`Enabled=false` → `NotifyTyping` etkinleştirmez)
  - `Disabling_WhileActive_Exits`
  - `Cancel_WhileActive_Exits_And_WhenIdle_DoesNothing` (`Exited` yalnızca bir kez)
  - `IsTypingKey` teorisi: `(Enter,None,true) (Back,None,true) (Delete,None,true) (Tab,Shift,true) (V,Control,true) (Left,None,false) (Down,Shift,false) (Home,None,false) (S,Control,false) (Z,Control,false) (F11,None,false) (Escape,None,false)`
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~TypewriterModeTrackerTests"` → FAIL.
- [ ] **Step 3: Implement** sınıfı (saat dışarıdan verilir; DispatcherTimer yok).
- [ ] **Step 4: Run** → PASS.
- [ ] **Step 5: Commit** `git commit -m "Daktilo modu durum takibi"`.

### Task 3: Kamera ve sis hesapları — `TypewriterCamera`

**Files:**
- Create: `src/GunlukArsiv/Helpers/TypewriterCamera.cs`
- Test: `tests/GunlukArsiv.Tests/TypewriterCameraTests.cs`

**Interfaces:**
- Produces:
  - `public static class TypewriterCamera`
  - `const double Zoom = 1.25; const double AnchorRatio = 0.4;`
  - `static readonly TimeSpan EnterDuration = 600 ms, ExitDuration = 800 ms, FollowDuration = 150 ms;`
  - `static double HorizontalOffset(double caretX, double viewportWidth, double contentWidth, double zoom)` — yakınlaşmış içerikte imleç görünür alanın ortasını geçince kamerayı kaydıran sola kayma miktarı: `clamp(caretX*zoom - viewportWidth/2, 0, max(0, contentWidth*zoom - viewportWidth))`.
  - `static double VerticalScrollOffset(double caretTop, double viewportHeight, double maxOffset)` — `clamp(caretTop - viewportHeight*AnchorRatio, 0, maxOffset)` (yakınlaşma, merkezi bu yükseklikte olan ölçekle uygulandığı için ölçeksiz koordinattır).
  - `static IReadOnlyList<(double Offset, double Alpha)> FogStops(double lineHeight, double viewportHeight)` — artan, [0,1] içinde ofsetler: `(0,0)`, `(a-3.5h,0)`, `(a-2h,0.25)`, `(a-1h,0.55)`, `(a,1)`, `(1,1)`; `a=AnchorRatio`, `h=lineHeight/viewportHeight`; sıkıştırılınca sıra korunur.
  - `static TimeSpan Scaled(TimeSpan duration, bool animationsEnabled)` → kapalıysa `TimeSpan.Zero`.

- [ ] **Step 1: Failing tests**
  - `Horizontal_LineStart_IsZero` (`caretX=10, vw=780, cw=780` → 0)
  - `Horizontal_PastCenter_Follows` (`caretX=500, zoom 1.25, vw=780, cw=780` → `625-390=235`)
  - `Horizontal_LineEnd_ClampsToContent` (`caretX=780` → `975-780=195`)
  - `Horizontal_ZoomOne_NeverMoves` (`zoom=1, caretX=780, cw=780` → 0)
  - `Vertical_NearTop_IsZero` (`caretTop=50, vh=600` → 0)
  - `Vertical_Anchors_At40Percent` (`caretTop=1000, vh=600, max=5000` → 760)
  - `Vertical_ClampsToMax` (`caretTop=9000, max=5000` → 5000)
  - `FogStops_AreMonotonicAndBounded` (`lineHeight=27, vh=600` ve uç durum `lineHeight=400, vh=300`) → tüm ofsetler [0,1], artan; son iki alfa 1, ilk alfa 0
  - `Scaled_AnimationsOff_IsZero`
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~TypewriterCameraTests"` → FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** → PASS.
- [ ] **Step 5: Commit** `git commit -m "Daktilo modu kamera ve sis hesapları"`.

### Task 4: Ayarlar ekranı

**Files:**
- Modify: `src/GunlukArsiv/Resources/strings.tsv` (+ üretilen `Strings.tr.xaml`, `Strings.en.xaml`)
- Modify: `src/GunlukArsiv/ViewModels/SettingsViewModel.cs`
- Modify: `src/GunlukArsiv/Views/SettingsView.xaml`

**Interfaces:**
- Consumes: Task 1 alanları.
- Produces: `SettingsViewModel.TypewriterMode : bool`, `SettingsViewModel.TypewriterIdleSeconds : double` (set'te `Math.Round` tam sayı, sıkıştırılmış, `_scheduleSave()`), `MinTypewriterIdleSeconds`, `MaxTypewriterIdleSeconds`, `TypewriterIdleText : string` (`Loc.F("Settings_TypewriterDelayValue", n)`), `event EventHandler? TypewriterSettingsChanged` (iki özellikten biri değişince).
- Metinler (TR / EN):
  - `Settings_Typewriter` — "Daktilo modu" / "Typewriter mode"
  - `Settings_TypewriterHint` — "Yazmaya başlayınca görünüm satıra yaklaşır ve imleci izler; yukarıdaki satırlar silikleşir. Yazmayı bırakınca ekran normale döner." / "When you start typing the view zooms in and follows the cursor; earlier lines fade. When you stop, the screen returns to normal."
  - `Settings_TypewriterDelay` — "Normale dönme süresi" / "Return to normal after"
  - `Settings_TypewriterDelayValue` — "{0} sn" / "{0} s"

- [ ] **Step 1:** Metinleri `strings.tsv`'ye ekle, `bash scripts/generate-strings.sh` çalıştır.
- [ ] **Step 2:** ViewModel özelliklerini ekle; dil değişiminde `TypewriterIdleText` yenilensin (`MainViewModel.OnLanguageChanged` → `Settings.RefreshUpdateInfo()` yanına `RefreshTypewriterText()`).
- [ ] **Step 3:** Görünüm kartına, satır aralığı kaydırıcısından sonra: `ToggleSwitch` stilli `CheckBox` (`AutomationProperties.AutomationId="TypewriterToggle"`), ipucu metni, kaydırıcı (`Minimum/Maximum` bağlı, `SmallChange=1`, `IsSnapToTickEnabled=True`, `TickFrequency=1`, `IsEnabled` → `TypewriterMode`), değer metni.
- [ ] **Step 4: Verify** `dotnet build GunlukArsiv.sln -c Release` → 0 uyarı/0 hata; `dotnet test` → hepsi geçer.
- [ ] **Step 5: Commit** `git commit -m "Daktilo modu ayarları ekranı"`.

### Task 5: Görsel uygulama — `TypewriterPresenter` ve pencere bağlantısı

**Files:**
- Create: `src/GunlukArsiv/Views/TypewriterPresenter.cs`
- Modify: `src/GunlukArsiv/Views/MainWindow.xaml` (editörün kapsayıcı `Grid`'ine `x:Name="EditorViewport"` + `ClipToBounds="True"`; tarih başlığı `StackPanel`'ine `x:Name="EditorHeader"`; durum çubuğu `Grid`'ine `x:Name="StatusBar"`)
- Modify: `src/GunlukArsiv/Views/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: Task 2 `TypewriterModeTracker`, Task 3 `TypewriterCamera`, Task 4 `TypewriterSettingsChanged`, `AppSettings.TypewriterMode/TypewriterIdleSeconds`.
- Produces: `internal sealed class TypewriterPresenter(TextBox editor, FrameworkElement viewport, IReadOnlyList<UIElement> dimmed)` with `void Enter()`, `void Exit()`, `void Follow()` (yalnız etkinken), `bool IsActive`.

Davranış (spesifikasyon değerleriyle):
- `Enter`: viewport'a `TransformGroup{ ScaleTransform(CenterY = viewport.ActualHeight*AnchorRatio), TranslateTransform }`; ölçek 1→`Zoom` (`EnterDuration`, CubicEase EaseInOut); TextBox alt dolgusunu `viewport.ActualHeight` yap (son satır çapaya gelebilsin; çıkışta eski `Padding`'e dön); `OpacityMask` = `FogStops`'tan `LinearGradientBrush` (alfalar 1'den hedefe `ColorAnimation`); `dimmed` öğelerin `Opacity` → 0,35; ardından `Follow()`.
- `Follow`: `editor.GetRectFromCharacterIndex(editor.CaretIndex)` + iç `ScrollViewer` (`editor.Template.FindName("PART_ContentHost", editor)`) ile `HorizontalOffset` → `TranslateTransform.X = -offset`, `VerticalScrollOffset` → ScrollViewer dikey ofseti; ikisi de `FollowDuration`, QuadraticEase EaseOut. ScrollViewer ofseti, presenter içinde tanımlı ekli bir `DependencyProperty` (`AnimatedVerticalOffset`) animasyonla sürülür; değişim geri çağrısı `ScrollToVerticalOffset` çağırır.
- `Exit`: ölçek→1, X→0, sis alfaları→1 (`ExitDuration`), sonra `OpacityMask=null`, `RenderTransform=null`, dolgu eski hâline, `dimmed` `Opacity`→1; imleç görünür kalsın (`editor.ScrollToLine` gerekmiyorsa dokunma).
- Tüm süreler `TypewriterCamera.Scaled(..., SystemParameters.ClientAreaAnimation)`.

MainWindow bağlantıları:
- `Editor.PreviewTextInput` (boş olmayan metin) ve `Editor.PreviewKeyDown` (`IsTypingKey`) → `_tracker.NotifyTyping(DateTime.Now)`; `DataObject.AddPastingHandler(Editor, ...)` → `NotifyTyping`.
- `Editor.TextChanged` ve `Editor.SelectionChanged` → etkinse `Dispatcher.BeginInvoke(Follow, DispatcherPriority.Render)` (yerleşim güncellendikten sonra ölç).
- `_tracker.Entered/Exited` → `presenter.Enter/Exit`.
- `DispatcherTimer` 250 ms → `_tracker.Tick(DateTime.Now)`; yalnızca etkinken çalışır.
- Çıkış: pencere `PreviewKeyDown` Esc etkinken → `Cancel()` ve `Handled=true` (ikinci Esc odak modundan çıkar); pencere `PreviewMouseDown`, `PreviewMouseWheel` → `Cancel()`; `EntryLoaded`, `IsSettingsOpen=true` → `Cancel()`.
- `SizeChanged`, `IsFocusMode`/`IsSidebarVisible` değişimi → etkinse `Follow()` (sis duraklarını da yeniden hesapla).
- Ayar: başlangıçta ve `TypewriterSettingsChanged`'de `_tracker.Enabled = settings.TypewriterMode`, `_tracker.IdleTimeout = TimeSpan.FromSeconds(settings.TypewriterIdleSeconds)`.

- [ ] **Step 1:** XAML adlarını ekle; `TypewriterPresenter`'ı yaz.
- [ ] **Step 2:** `MainWindow` bağlantılarını ekle.
- [ ] **Step 3: Verify** `dotnet build -c Release` 0 uyarı; `dotnet test` hepsi geçer; mevcut `tests/ui-smoke.ps1` (efekt açıkken, varsayılan) geçer — kayıt, arama, silme, odak modu bozulmamış.
- [ ] **Step 4: Commit** `git commit -m "Daktilo modu görsel uygulaması"`.

### Task 6: Doğrulama, test sürümü, belgeler

**Files:**
- Create: `tests/typewriter-check.ps1` (UTF-8 BOM)
- Modify: `CHANGELOG.md` (`## [Yayımlanmamış]` → `### Eklendi` maddesi), `README.md` / `README.en.md` (özellik listesi), `docs/TESTING.md` (yeni bölüm)

- [ ] **Step 1:** `typewriter-check.ps1 -Exe <exe> -ScreenshotDir <klasör>`: geçici ayarla (`GUNLUKARSIV_SETTINGS`, `TypewriterIdleSeconds=5`) uygulamayı açar, editöre odaklanıp `SendKeys` ile birkaç satır + "ğüşıöçİ" yazar; 0,3 sn, 1 sn sonra ve 6 sn bekledikten sonra ekran görüntüsü alır; Esc ile çıkışı dener; dosyanın UTF-8 içeriğini beklenen metinle karşılaştırır; `TypewriterMode=false` ile tekrar açıp yazınca görüntünün normal kaldığını kaydeder.
- [ ] **Step 2: Run** betiği Release derlemesine karşı; görüntüleri incele (yakınlaşma, kamera sağa kaymış, üst satırlar silik, 6 sn sonra normal, kapalıyken değişiklik yok). Kaydedilen içerik birebir aynı olmalı.
- [ ] **Step 3: Run** `scripts/build-test.ps1` → `artifacts\test\GunlukArsiv-Test\GunlukArsiv-Test.exe`.
- [ ] **Step 4:** Belgeleri güncelle; TESTING.md'ye neyin otomatik, neyin yalnızca görsel incelendiğini (akıcılık/fps ölçülemedi) dürüstçe yaz.
- [ ] **Step 5: Commit** `git commit -m "Daktilo modu doğrulama betiği ve belgeler"`. Push yok (kullanıcı onayı gerekir).
