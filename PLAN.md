# GunlukArsiv — Geliştirme Planı

Hedef: GitHub Releases'ten indirilip kurulabilen, ücretsiz, açık kaynak, internetsiz, hızlı ve güvenilir bir Windows günlük uygulaması.

| # | Aşama | Çıktı |
|---|---|---|
| 1 | Proje mimarisi | Çözüm, WPF projesi (.NET 10 LTS), test projesi, klasör yapısı |
| 2 | Dosya yönetim sistemi | `TextFile` (atomik yazma, kodlama), `JournalStore` (YYYY\MM\YYYY-MM-DD.txt) |
| 3 | Okuma/yazma | Yükleme, kaydetme, tarama, boş günlük kuralı |
| 4 | Otomatik kayıt | `EditorSession` + 750 ms zamanlayıcı, kapanış/geçiş kaydı, hata yönetimi |
| 5 | Ana arayüz | MVVM, editör, durum çubuğu, sayaçlar, tema kaynakları |
| 6 | Kenar menüsü ve arşiv | Gruplu, sanallaştırılmış liste, animasyonlu aç/kapa |
| 7 | Arama, düzenleme, silme | `SearchService`, Geri Dönüşüm Kutusu'na silme |
| 8 | Ayarlar ve tema | Açık/koyu/sistem, yazı tipi/boyut/satır aralığı, TR/EN |
| 9 | Yedekleme ve dışa aktarma | Taşıma, içe aktarma, toplu TXT, ZIP |
| 10 | Testler | xUnit birim testleri, UI Automation duman testi, kurulum testi |
| 11 | Performans | ReadyToRun, sanallaştırma, ölçüm |
| 12 | Kurulum dosyası | Inno Setup sihirbazı, self-contained yayın |
| 13 | Dokümantasyon | README (TR/EN), CONTRIBUTING, SECURITY, CHANGELOG, mimari, test raporu |
| 14 | Yayına hazır sürüm | `GunlukArsiv-Setup-v1.0.0.exe`, GitHub Actions sürüm iş akışı |

Teknik kararlar: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md). İlerleme: [PROGRESS.md](PROGRESS.md).
