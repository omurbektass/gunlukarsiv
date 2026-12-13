# Proje durumu

Kesintiden sonra kaldığı yerden devam etmek için kısa durum kaydı. Her önemli aşamadan sonra güncellenir.

- **Aktif branch:** `feature/typewriter-experience` (yerel; `experiment/startup-animation` üzerine açıldı, o da henüz
  `develop`'ta değil → bu branch açılış animasyonuna bağımlı)
- **Mevcut görev:** Daktilo deneyimi: imleç hatası, açılış sesi varsayılanı, Courier Prime ve alternatif fontlar,
  mekanik daktilo sesleri ve ses ayarları.

## Aşamalar

- [x] 1. İmleç hatası: kök neden bulundu, test + düzeltme
- [x] 2. Açılış animasyonu sesi varsayılan açık
- [x] 3. Fontlar (Courier Prime varsayılan + alternatifler, lisanslar)
- [x] 4. Mekanik daktilo sesleri
- [x] 5. Ses ayarları, ön izleme, TR/EN metinler
- [x] 6. Tam test, belgeler, test sürümü

## Son durum

- Son güvenli commit: aşama 6 belgeler commit'i (git log -1)
- Son build: 0 uyarı, 0 hata
- Son test: 258/258, typewriter-check 18/18, startup-check 20/20, sound-check 6/6, ui-smoke açık/koyu 32/32, kurulum testi 17/17
- Bilinen hatalar: yok. Elle denenmedi: seslerin kulağa gelişi, kopyala/yapıştır (gerçek uygulamada), DPI ölçekleri
- Yarım kalan: yok
- Sonraki adım: kullanıcı test sürümünü deneyip onaylarsa push izni; PR önce experiment/startup-animation (açılış animasyonu) develop'a girmeli
