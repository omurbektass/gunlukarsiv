# Mimari ve Teknik Kararlar

## Genel yapı

```
src/GunlukArsiv/
├── Assets/        Simge ve logo (scripts/generate-icon.ps1 ile üretilir)
├── Models/        AppSettings, JournalEntryInfo, SaveResult, TransferReport, SearchHit
├── Services/      Arayüzden bağımsız iş mantığı (birim testli)
│   ├── TextFile        UTF-8 okuma (BOM/ANSI algılama) ve atomik yazma
│   ├── JournalStore    YYYY\MM\YYYY-MM-DD.txt düzeni, kaydet/yükle/tara/sil
│   ├── EditorSession   Açık günlüğün metni, kirli durumu, sıraya alınmış kayıt ve silme
│   ├── SearchService   Yerel, iptal edilebilir, önbellekli arama
│   ├── ArchiveService  Taşıma, içe/dışa aktarma, ZIP yedeği (üzerine yazmadan)
│   ├── SettingsService settings.json ve kurulumdan gelen defaults.ini
│   ├── DayWatcher      Gün değişimi algılama
│   ├── RecycleBin      SHFileOperation ile Geri Dönüşüm Kutusu
│   └── Loc, ThemeService, Dialogs  (WPF'e bağlı ince katman)
├── ViewModels/    MainViewModel (ana durum ve komutlar), SettingsViewModel
├── Views/         MainWindow, SettingsView, TextViewerWindow (yalnızca görünüm davranışı)
├── Helpers/       ObservableObject, RelayCommand, dönüştürücüler, TextStats, DateText, P/Invoke
├── Resources/     strings.tsv → Strings.tr.xaml / Strings.en.xaml
└── Themes/        Light.xaml, Dark.xaml (renkler), Controls.xaml (stiller)
```

Harici NuGet paketi yoktur. MVVM için küçük `ObservableObject` ve `RelayCommand` sınıfları yeterlidir.

## Veri güvenliği kararları

| Karar | Gerekçe |
|---|---|
| **Atomik yazma**: aynı klasörde `*.gatmp` dosyasına yaz → `Flush(true)` → `File.Move(overwrite)` | NTFS'te aynı birimde yeniden adlandırma tek adımdır; elektrik kesilmesi veya çökme eski dosyayı bozamaz. Yarım kalmış `.gatmp` dosyası listelenmez ve sonraki kayıtta üzerine yazılır. |
| **750 ms gecikmeli otomatik kayıt** (`DispatcherTimer`) | Her tuş vuruşunda diske yazmadan en fazla ~0,75 sn'lik veri riski. |
| **Kayıtlar sıraya alınır** (`SemaphoreSlim`) | Otomatik kayıt ile Ctrl+S aynı anda çalışsa da dosyaya sırayla yazılır; son metin kazanır. |
| **Hata durumunda metin bellekte kalır** | `EditorSession` başarısız kayıtta "kirli" kalır; durum çubuğu "Kaydedilemedi." gösterir, bir kez uyarı verilir, sonraki değişiklikte/Ctrl+S'de yeniden denenir. |
| **Kapanışta kayıt başarısızsa** | `%LOCALAPPDATA%\GunlukArsiv\Kurtarma` altına kurtarma kopyası yazılır ve kullanıcıya kapatmak isteyip istemediği sorulur. Windows oturumu kapanırken (SessionEnding) sessizce kaydedilir. |
| **Kaydedilemeyen günlükten başka güne geçilmez** | Kaydedilmemiş metnin sessizce kaybolmasını önler. |
| **Okunamayan günlük düzenlemeye kapatılır** | Okuma hatasında boş editörle açıp üzerine yazma riski ortadan kalkar. |
| **Silme, kayıt kuyruğundan geçer** + "nesil" sayacı | Silmeden önce başlamış bir otomatik kayıt dosyayı yeniden oluşturamaz. |
| **Boş metin dosya oluşturmaz**; içeriği tamamen silinen günlük Geri Dönüşüm Kutusu'na taşınır | "Yalnızca yazılmış günler listelenir" kuralı ve geri alınabilirlik. |
| **Silme önce Geri Dönüşüm Kutusu'nu dener**; olmazsa kalıcı silme için ayrıca onay istenir | Ağ sürücülerinde Geri Dönüşüm Kutusu yoktur. |
| **Tek örnek (mutex)** | İki pencerenin aynı dosyanın üzerine birbirini ezerek yazmasını önler; ikinci açılış mevcut pencereyi öne getirir. |
| **Taşıma/içe aktarmada üzerine yazılmaz** | Aynı içerik → atlanır; farklı içerik → çakışma olarak raporlanır ve kaynak yerinde bırakılır. Kopyalanan dosya bayt bayt doğrulandıktan sonra kaynak silinir. |
| **UTF-8 (BOM'suz) yazma, esnek okuma** | Not Defteri uyumu. Okurken BOM (UTF-8/UTF-16) algılanır; geçersiz UTF-8 eski Türkçe ANSI (1254) olarak çözülür ve bir sonraki kayıtta UTF-8'e dönüşür. |
| **Satır sonları korunur** | Metin olduğu gibi yazılır; dönüştürme yapılmaz. |

## Konumlar

- Günlükler: varsayılan `Environment.GetFolderPath(MyDocuments)` (Windows Bilinen Klasörler API'si) altında `GunlukArsiv\Gunlukler`. Kullanıcı adı / sürücü sabit kodlanmaz.
- Ayarlar: `%APPDATA%\GunlukArsiv\settings.json` (atomik yazılır; bozuksa `.bozuk.bak` olarak saklanıp varsayılanlarla devam edilir).
- Kurulumda seçilen klasör: `{app}\defaults.ini` (UTF-8). Yalnızca kullanıcının henüz ayarı yoksa kullanılır; böylece yükseltme mevcut ayarları ezmez.
- Geliştirme: `GUNLUKARSIV_SETTINGS` ortam değişkeni farklı bir ayar dosyası kullandırır (testler bunu kullanır).

## Tarih yönetimi

- Tüm tarihler yerel sistem saatinden (`DateTime.Now`) alınır, `DateOnly` olarak tutulur.
- `DayWatcher` her 30 saniyede, sistem saati değiştiğinde (`SystemEvents.TimeChanged`) ve uykudan dönüşte kontrol edilir.
- Gün değişince açık günlük kaydedilir, metin yeni güne **taşınmaz**, "Yeni bir gün başladı" bildirimi ve "Bugünün günlüğüne geç" düğmesi gösterilir.

## Arama

Sorgu kelimelere ayrılır; her kelime ya tarih etiketinde (ISO, `gg.aa.yyyy`, Türkçe ve İngilizce ay/gün adları) ya da içerikte geçmelidir. Tırnak içindeki ifade tam kelime olarak aranır. Karşılaştırma arayüz kültürüyle büyük/küçük harf duyarsızdır (Türkçede `i/İ`, `ı/I` doğru eşleşir). Arama `Task.Run` üzerinde, 250 ms gecikmeli ve iptal edilebilir çalışır; dosya içerikleri son değiştirilme zamanı + boyutla önbelleklenir. Editör performansını etkilemez.

## Güncelleme denetimi

`UpdateService` uygulamadaki tek ağ kodudur ve yalnızca `CheckForUpdates` ayarı açıksa (varsayılan kapalı) ya da kullanıcı
"Şimdi denetle" dediğinde çalışır.

- İstek: `GET api.github.com/repos/omurbektass/gunlukarsiv/releases/latest`, gövdesiz, genel `User-Agent: GunlukArsiv-UpdateCheck/1`, 10 sn zaman aşımı.
- Otomatik denetim her açılışta, uygulama açık kaldıkça da son başarılı denetimden 24 saat sonra yapılır; ağ hatası sessizce geçilir.
  (Önceden açılışta da 24 saat bekleniyordu: yayından hemen önceki bir "güncel" sonucu bir gün boyunca bildirimi engelliyordu.)
- Etiket (`v1.2.3`) sürüme çevrilir; taslak ve ön sürümler yok sayılır. Yalnızca daha yeni bir sürüm bildirilir.
- Bildirimdeki bağlantı yalnızca `https://github.com/omurbektass/gunlukarsiv/releases/...` ise kullanılır; değilse proje Releases sayfası açılır.
- Otomatik kurulum yalnızca `AutoInstallUpdates` açıksa (varsayılan kapalı) yapılır. Kurulum dosyası ve `.sha256` özeti
  yalnızca `https://github.com/omurbektass/gunlukarsiv/releases/download/` altından ve `GunlukArsiv-Setup-<etiket>.exe` adıyla
  kabul edilir; `%LOCALAPPDATA%\GunlukArsiv\Guncelleme` içine indirilir, özet tutmazsa silinir. Sonra yazı kaydedilir,
  kurulum `runas` ile `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /AUTOUPDATE=1` başlatılır (onay reddedilirse uygulama açık
  kalır) ve pencere kapanır. Inno Setup aynı `AppId` ile yükseltir; `/AUTOUPDATE=1` görünce uygulamayı `explorer.exe`
  üzerinden yönetici olmadan yeniden açar. Kurulum imzasız olduğundan özet yalnızca bozuk indirmeye karşı korur.
- "Bu sürümü atla" sürüm numarasını `SkippedUpdateVersion` olarak saklar; daha yeni bir sürüm çıkınca bildirim yeniden gelir.

## Performans

- `PublishReadyToRun` ile önceden derlenmiş, self-contained yayın.
- Kenar menüsü listesi sanallaştırılmıştır (gruplu sanallaştırma açık); binlerce günlükte yalnızca görünen öğeler oluşturulur.
- Tarama ve dosya işlemleri arka plan iş parçacığında yapılır.
- Kelime/karakter sayımı 200 ms gecikmeyle güncellenir.
- Arka planda yalnızca 30 saniyelik gün kontrolü zamanlayıcısı çalışır.

Ölçümler için [TESTING.md](TESTING.md).

## Kurulum

`installer/setup.iss` (Inno Setup 6): hoş geldiniz → MIT lisansı → uygulama konumu (`{autopf}\GunlukArsiv`) → günlük konumu (özel sayfa, Program Files reddedilir) → ek görevler (masaüstü kısayolu) → kurulum → bitiş. Sabit `AppId` yükseltmeleri tanır. `[UninstallDelete]` yalnızca `defaults.ini` dosyasını siler; günlük klasörü ve `%APPDATA%` ayarları kaldırmada **silinmez**. `PrivilegesRequiredOverridesAllowed=dialog commandline` yönetici olmayan kullanıcıların "yalnızca benim için" kurmasına izin verir.
