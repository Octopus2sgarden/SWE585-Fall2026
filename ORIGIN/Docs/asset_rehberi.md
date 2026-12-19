# ORIGIN: Kendi asset'lerini ekleme rehberi

Oyunun görünümü ve sesleri artık tek bir asset'ten yönetiliyor: **OriginTheme**. İçinde malzemeler, ışık renkleri,
tablolar, sesler ve 3D model slotları var. **Bir slotu boş bırakırsan kodla yapılmış hazır sürüm kullanılır**, yani
hiçbir şeyi bozmadan istediğin parçayı tek tek değiştirebilirsin.

## 1. Güncellemeyi kur (bir kere)

1. Unity'de Play modunda değilken projendeki `Assets/ORIGIN/Scripts` ve `Assets/ORIGIN/Editor` klasörlerini sil.
2. Zip'teki `ORIGIN/Assets/ORIGIN/Scripts` ve `ORIGIN/Assets/ORIGIN/Editor` klasörlerini `Assets/ORIGIN/` içine kopyala.
   (Klasörlerin iç içe girmediğini kontrol et: `Assets/ORIGIN/Scripts/World/OriginTheme.cs` diye bir yol olmalı.)
3. Derleme bitince üst menüden **ORIGIN → Setup Project**.
4. Project penceresinde yeni bir klasör göreceksin: **`Assets/ORIGIN_Content/`**

```
Assets/ORIGIN_Content/
  OriginTheme.asset              <- her şeyin ayarlandığı yer
  Materials/Surface_*.mat        <- 8 yüzey malzemesi
  Paintings/Painting_0..7.png    <- odalardaki 8 tablo
  Sounds/Built-in (reference)/   <- oyundaki seslerin WAV kopyaları (dinlemek için)
  Props/                         <- kendi modellerini buraya koy
  README.txt
```

Bu klasör `Assets/ORIGIN` **dışında**. Sonraki script güncellemelerinde `Assets/ORIGIN`'i silsen de senin çalışman kaybolmaz.
Setup Project'i tekrar çalıştırmak da hiçbir dosyanı ezmez, sadece eksik olanları ekler.

Theme'i bulmanın kısa yolu: **ORIGIN → Select Theme**. Değişiklikler bir sonraki **Play**'de görünür.

## 2. Duvar, zemin, tavan malzemesi (doku ekleme)

1. `Materials/Surface_WallInner.mat` dosyasına tıkla (iç duvarlar).
2. Inspector'da **Base Map** yanındaki renk kutusuyla rengi değiştirebilirsin.
3. Doku eklemek için bir resmi (örn. beton, sıva, tuğla .png/.jpg) Project'e sürükle, sonra **Base Map**'in solundaki küçük kareye bırak.
   Varsa normal map'i **Normal Map** kutusuna bırak (Unity "Fix Now" derse bas).
4. Doku duvara gerilmiyor, metre cinsinden tekrar ediyor. Sıklığını Theme'deki **Texture Tile Metres** ile ayarla (varsayılan 2 m).

| Malzeme | Nerede |
|---|---|
| WallInner | Odaların iç duvarları |
| WallOuter | Küpün dışına bakan duvar / zemin / tavan (teal ipucu). **İç duvardan belirgin farklı kalsın**, oyunun ipucu bu |
| Floor / Ceiling | Zemin ve tavan |
| Metal | Izgaralar, kapaklar, merdivenler, pencere parmaklıkları |
| Door | Kapı panelleri |
| Wood | Tablo çerçeveleri, sandalye, not sandığı |
| Brass | Anahtar kaidesi, ortadaki makine |

Ücretsiz doku için: ambientCG ve Poly Haven (ikisi de CC0). Kullandığın kaynakları raporda yaz.

## 3. Işık renkleri

OriginTheme → **Layer light colours**: Top / Middle / Bottom renk ve şiddet. Bu renkler oyunda "hangi kattayım"
ipucu, üçünü birbirinden ayırt edilebilir tut.

## 4. Tablolar

- En kolayı: `Paintings/Painting_3.png` gibi bir dosyayı Photoshop / Krita / Paint ile açıp üzerine çiz, kaydet.
- Kendi resimlerini eklemek: OriginTheme → **Paintings** listesindeki bir slota resmi sürükle ya da listenin sayısını
  artırıp yenilerini ekle. Her oda id'sine göre listeden bir resim alır; aynı oda hep aynı resmi gösterir.
- Kare resimler hazır çerçeve boyutlarını kullanır, yatay/dikey resimler kendi oranında çerçeve alır.

## 5. Sesler

OriginTheme → **Sounds** listesinde oyundaki her ses için bir slot var (Chime, Rumble, Footstep, DoorSlide, Whisper...).

1. `Sounds/Built-in (reference)/` içinden mevcut sesi dinle (tıkla, Inspector'daki play tuşu).
2. Kendi sesini (.wav / .ogg / .mp3) Project'e sürükle.
3. İlgili slotun **Clip** alanına bırak. Boş slot = kodla üretilen ses.

Loop sesler (Wind, Whisper, CoreHum, MusicBox) kesintisiz döngü olacak şekilde kesilmiş olmalı.
Freesound'dan CC0 ses iyi bir kaynak.

## 6. 3D modeller (prefab / FBX)

Modeli (Asset Store, Sketchfab, Blender'dan .fbx ya da prefab) `Props/` klasörüne koy, sonra Theme'de:

| Slot | Ne yapar |
|---|---|
| Key Fragment Model | Parlayan kristal parçaların yerine görünür. Dönüp süzülme ve "E ile al" aynen çalışır |
| Start Room Prop | Başlangıç odasındaki kırık sandalyenin yerine |
| Note Crate Model | Notların durduğu sandığın yerine; not otomatik olarak modelin üstüne konur |
| Decorations | Liste: odaların iki boş köşesine rastgele yerleşir (kutu, boru, bitki, kemik...). Aynı oda her oyunda aynı dekoru alır, bu da yön bulmaya yardım eder |
| Decoration Chance | Bir köşeye dekor gelme olasılığı (0.5 = yarısı) |
| Auto Fit Models | Açıkken modeller otomatik boyutlanır ve yere oturtulur (anahtar 0.45 m, sandalye 1 m, sandık 0.9 m, dekor en fazla `Decoration Size`) |

Modelin malzemesi pembe görünürse URP'ye çevrilmemiştir: modelin malzemesini seç, **Edit → Rendering → Materials →
Convert Selected Built-in Materials to URP**.

## 7. Bunu raporda nasıl anlatırsın (Software design)

"Data-driven content: ScriptableObject (OriginTheme) ile içerik koddan ayrıldı. Kod her parça için bir varsayılan üretir
(fallback), tasarımcı asset ekledikçe onun yerine geçer. İçerik klasörü script klasöründen ayrı tutuldu, böylece kod
güncellemeleri içeriği silmez. Dokular gerilmesin diye kutu mesh'lerinin UV'leri metre cinsinden yeniden hesaplanıyor
(boyut başına bir paylaşılan mesh)."

Not: Profiling ölçümlerini yaparken dekor eklediysen bunu raporda belirt; ek modeller draw call / batch sayısını artırır.
