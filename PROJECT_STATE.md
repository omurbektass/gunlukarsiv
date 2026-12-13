# Proje durumu

Kesintiden sonra kaldığı yerden devam etmek için kısa durum kaydı. Her önemli aşamadan sonra güncellenir.

- **Aktif branch:** `feature/auto-update` (develop'tan; yerel, push edilmedi)
- **Son yayın:** v1.3.0 (2026-12-13). Etiket `v1.3.0` → `fbd1235`.
- **Mevcut görev:** Otomatik güncelleme: her açılışta denetim (24 saat kilidi düzeltmesi) + isteğe bağlı "indir ve hemen kur"
  (SHA-256 doğrulama, runas sessiz kurulum, /AUTOUPDATE=1 ile explorer üzerinden yeniden açılma). Kod + testler bitti;
  kullanıcı onayı bekleniyor. Elle denenmedi: UAC onayıyla uygulamanın kendi başlattığı kurulum (yalnızca 1.4.0 yayımlanınca
  gerçekten denenebilir).
- **Ayrıca:** `fix/startup-fade` (develop'tan): açılış animasyonunda logo hayaleti / takılan solma düzeltmesi;
  `feature/auto-update` içine de alındı. Ek: Windows animasyon efektleri kapalıyken de tam animasyon (057c18d).
  Test: 295/295, gerçek arayüz denetimleri geçti.
- **Açık PR #9** (develop → main) gereksiz; kullanıcı kapatabilir.
- **Not:** `main` korumasında açık inceleme yorumları merge'ü engeller ("Resolve conversation" gerekir).
  PowerShell'den `git push` çalışmaz (kimlik istemi yok); push'u bash ile yap.
- **Ses üretimi:** kaynak kayıtlar `scripts/sounds/sources.tsv` (Freesound CC0, ön izleme mp3 → wav), işleme
  `python scripts/sounds/build_sounds.py <wav-klasörü>`, ön izleme `python scripts/sounds/render_previews.py artifacts/ses-onizleme`.

## Aşamalar (yazma sesleri)

- [x] 1. Mevcut sesin analizi, açık lisanslı kaynak araştırması (Freesound CC0)
- [x] 2. Beş profilin üretimi ve teknik ölçümü (düzey, tepe, frekans, çınlama)
- [x] 3. Oynatıcı: gömülü WAV, profil, varyasyon, basılı tutma
- [x] 4. Ayarlar: profil, varyasyon, deneme alanı, TR/EN
- [x] 5. Testler (birim + gerçek klavye), WAV ön izlemeleri, belgeler, test sürümü

## Son durum

- Son güvenli commit: yazma sesleri commit'i (git log -1)
- Son build: 0 uyarı, 0 hata
- Son test: 279/279 (v1.3.0), sound-check 19/19 (açılış sesi dahil), ui-smoke açık/koyu geçti, typewriter-check geçti, startup-check geçti
- Bilinen hatalar: yok. Elle denenmedi: seslerin kulağa gelişi (kullanıcı dinleyecek), gerçek ses gecikmesi
- Sonraki adım: yok (v1.3.0 yayımlandı)

## Önceki görev (daktilo deneyimi, feature/typewriter-experience) tamamlandı

## 2026-12-14: v1.4.0 yayımlandı
- PR #10 merge edildi (4d80ce6), etiket v1.4.0, iş akışı başarılı.
- GunlukArsiv-Setup-v1.4.0.exe 46.577.781 bayt, SHA-256 378fb7908735cbf6b5c57b1e3b196c7090415ec6388ca5fda327bd05922b8113 (indirilip doğrulandı).
- Uçtan uca otomatik kurulum (UAC + kendini kapatma) henüz gerçek kullanıcı sürümüyle denenmedi.
