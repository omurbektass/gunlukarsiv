# Daktilo modu – tasarım

> **Revizyon (13 Aralık 2026, kullanıcı geri bildirimi):** Sis kaldırıldı — önceki satırlar ve satırın başı her zaman
> görünür kalır (büyütülmüş satır pencereye sığıyorsa ortalanır, sığmıyorsa kamera imleci izler). Yazarken menüler
> (kenar menüsü, üst çubuk, bildirimler, tarih, durum çubuğu) odak modunda olunmasa da tamamen gizlenir. Sayfadaki bütün
> yazı silinince mod biter. Geçişler daha yavaş ve yumuşak (giriş ~1 sn, takip ~0,45 sn, çıkış ~0,9 sn) ve kullanıcı
> açıkça istediği için Windows'un "animasyonları kapat" ayarından bağımsız olarak her zaman animasyonludur.
>
> **Revizyon 2:** Kullanıcı yatay hareket için A seçeneğine geçti: imleç pencerenin yatay ortasında sabit durur, yazdıkça
> kâğıt sola kayar (harf başına ~0,22 sn), satır bitince/Enter'da kâğıt ~0,55 sn'de yumuşakça başa döner. Uzun satırların
> başı bu sırada pencerenin solundan dışarı çıkabilir (gerçek daktilodaki gibi).
>
> **Revizyon 3:** Yakınlaşma 1,45 kat. Kâğıt kayarken yazı pencerenin tam kenarında değil, kenardan ~%4 içeride ve ~%10'luk
> yumuşak bir geçişle kaybolur. Etkin satırın 5 satır yukarısı ve aşağısı net, sonraki 3 satırda yavaşça silikleşir.
> Daktilo modunda sistem imleci gizlenir, yerine 3 px kalın, yanıp sönen bir imleç çizilir (normal modda imleç değişmez).
>
> **Revizyon 4:** Bekleme süresi varsayılan 20 sn, ayarlanabilir 5–60 sn. Mod açıkken ok tuşları, Home/End ve PageUp/PageDown
> bekleme süresini sıfırlar (modu kendileri başlatmaz).
>
> **Revizyon 5:** Üst çubuğun ortasında iki animasyonlu düğme: daktilo modu aç/kapat (ayarı değiştirir) ve koyu ↔ açık tema.
> Durum değişince simge dönerek değişir, arkada renkli zemin belirir; tıklamadan sonra imleç yazı alanına döner. Daktilo
> modunda pencerenin altında ortada soluk "Daktilo modundan çıkmak için Esc tuşuna basın" ipucu belirir.

Tarih: 13 Aralık 2026 · Branch: `experiment/daktilo-modu` · Durum: onay bekliyor

## Amaç

Yazarken dikkat yalnızca o an yazılan satırda kalsın; daktilo hissiyle, yazılmış olana takılmadan akıp gitmek.
Kullanıcının isteği: yazmaya başlayınca görünüm akıcı bir animasyonla satıra yaklaşsın, yazdıkça soldan sağa
ilerlesin, yukarıda kalan satırlar siste kaybolur gibi silikleşsin, yazma bırakılınca (ör. 10 sn) ekran normale dönsün.

## Kullanıcının kararları

- Yatay hareket **B: kamera izler.** Metin yerinde durur; görünüm imleci soldan sağa takip eder, yeni satırda sola döner.
- Bekleme süresi örneği 10 saniye.

## Davranış (önerilen ve kullanıcıya gösterilen)

1. **Başlama:** Yazı yazılınca (harf, Enter, Backspace, yapıştırma) başlar. Ok tuşları, fare, kısayollar başlatmaz.
   Görünüm ~0,6 sn ivmeli animasyonla ~1,25 kat yakınlaşır; yazılan satır görünür alanın üstten ~%40'ında durur.
   Kenar menüsü, tarih başlığı ve durum çubuğu soluklaşır (kaybolmaz).
2. **Kamera:** İmleç görünür alanın yatay ortasını geçince görünüm sağa kayar, satır sonuna kadar takip eder; satır
   başına dönünce (Enter ya da kelime kaydırma) sola döner. Dikeyde etkin satır hep aynı yükseklikte kalır, sayfa
   yukarı kayar. Her hareket kısa (~150 ms) ve yumuşaktır; titreme olmaz.
3. **Sis:** Etkin satırın hemen üstü hafif soluk; yukarı çıktıkça ~3–4 satırda neredeyse görünmez. Etkin satır ve altı tam net.
4. **Dönüş:** Son tuştan sonra bekleme süresi (varsayılan 10 sn) dolunca ~0,8 sn'de uzaklaşır, sis kalkar, çevre
   netleşir, görünüm bugünkü hâline döner. Esc, fareyle tıklama/kaydırma veya başka güne geçiş dönüşü hemen başlatır.
5. **Ayar (Görünüm):** "Daktilo modu" açık/kapalı (varsayılan açık) ve bekleme süresi 5–30 sn (varsayılan 10).
   Windows'ta animasyonlar kapalıysa geçişler animasyonsuz yapılır.
6. F11 odak moduyla birlikte de çalışır.

## Hedefler / hedef dışı / başarısızlık sayılacaklar

- Hedef: akıcı (60 fps'e yakın), takılmayan animasyon; yazma gecikmesi hissedilmemeli.
- Hedef dışı: ses efekti, daktilo yazı tipi, metnin kendisinin değişmesi.
- Başarısızlık: yazılan karakterin gecikmesi, imleç/seçim kayması, metnin veya kaydın etkilenmesi, Türkçe karakter
  girişinin bozulması, efekt kapalıyken bugünkü davranışın değişmesi.

## Yaklaşımlar

1. **Seçilen – mevcut yazı alanına görsel dönüşümler:** Editörün kapsayıcısına yakınlaştırma + kaydırma dönüşümü,
   kaydırma konumunun animasyonla sürülmesi, üst kısma saydamlık geçişi (sis). Yazma, imleç, seçim, geri alma, IME
   bugünkü TextBox'ta kalır. Ek kütüphane yok.
2. Yazı alanını sıfırdan çizmek: satır bazında tam kontrol, ama imleç, seçim, IME, geri alma yeniden yazılmalı – çok riskli.
3. Yazarken metnin salt okunur kopyasını göstermek: kopya ile gerçek imleç kayabilir.

Seçim gerekçesi: tek yol düzenleme davranışına dokunmuyor; risk yalnızca görsel katmanda.

## Kısıtlar

- .NET 10 WPF, MVVM, harici bağımlılık yok. Mevcut otomatik kayıt, gün geçişi ve odak modu bozulmamalı.
- Ayarlar `AppSettings`'e eklenir (geriye uyumlu, eski ayar dosyaları okunur).
- Geliştirme `experiment/daktilo-modu` branch'inde; kullanıcı test sürümüyle (`scripts/build-test.ps1`) dener.

## Yapan kişiye kalanlar

- Animasyon eğrileri ve süreler (yukarıdaki değerler başlangıç noktası), sis geçişinin tam biçimi, soluklaşma oranı.
- Kaydırma konumunun animasyonla sürülme yöntemi ve imleç konumunun ölçülmesi.
- Mantığın (zamanlayıcı, durumlar, kamera hedef hesabı) birim testli ayrı bir sınıfa ayrılması.
