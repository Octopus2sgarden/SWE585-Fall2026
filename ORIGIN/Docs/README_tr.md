# ORIGIN — SWE 585 Dönem Projesi (Option B)

Birinci şahıs bulmaca-keşif oyunu. Oyuncu küçük bir odada uyanıyor; odalar 3×3×3'lük bir küp oluşturuyor
ve yatay katmanlar Rubik küpü gibi dönüyor. 3 anahtar parçasını toplayıp başladığın odadaki mühürlü kapıdan çıkıyorsun.

Bu klasör Unity projesinin kaynak kodunu içerir. Sahne, odalar, ışıklar ve sesler koddan üretilir, yani hazır asset
gerekmez; ama görünüm ve sesler `OriginTheme` asset'i üzerinden düzenlenebilir (aşağıda "Kendi asset'lerini eklemek").

```
ORIGIN/
  Assets/ORIGIN/
    Scripts/Core/       Saf C# mantık (UnityEngine'e bağımlı değil): CubeGrid, Solvability, DefaultLayouts
    Scripts/Game/       GameManager (FSM), GameEvents, RotationController, GameBootstrap, CubeLayout (ScriptableObject)
    Scripts/World/      CubeWorld, RoomBuilder, RoomView, DoorPanel, GrateHatch, Ladder, KeyFragment, ExitDoor,
                        NotePickup, CoreMachine, VisibilityCuller, LayerLighting
    Scripts/Player/     PlayerController, ChalkTool, InputAdapter
    Scripts/Audio/      ProceduralAudio (tüm sesler kodla sentezleniyor), AudioDirector
    Scripts/UI/         GameUI (menüler, HUD, notlar, bitiş ekranı), Settings
    Scripts/Profiling/  PerfLogger (CSV), BenchmarkRunner, ScriptedCameraPath, DebugMenu (F1)
    Editor/             ORIGIN menüsü: proje kurulumu, çözülebilirlik kontrolü, layout asset
  Tests/                Çekirdek mantık testleri (dotnet run ile Unity'siz çalışır)
  Tools/analyze_profiling.py   CSV -> rapor tabloları ve grafikler
```

## Kurulum (5 dakika)

1. **Unity Hub → New project → Unity 6 LTS (6000.0.x) → "Universal 3D" (URP)** şablonu.
   (Built-in render pipeline ile de çalışır, ama rapordaki ölçümler için URP önerilir.)
2. Bu klasördeki `Assets/ORIGIN` klasörünü yeni projenin `Assets/` klasörüne kopyala.
3. Unity derlemeyi bitirince üst menüden **ORIGIN → Setup Project (scene, materials, settings)**.
   Bu komut: `Assets/ORIGIN/Scenes/Origin.unity` sahnesini oluşturur ve Build Settings'e ekler,
   parlayan malzemeleri `Resources` içine kaydeder, URP'de nokta ışık gölgelerini açar ve
   *Frame Timing Stats*'ı (GPU süresi için) etkinleştirir.
4. **Play**. Ana menüde küp dışarıdan döner; "Wake up" ile oyun başlar.

**Güncelleme:** Unity kapalıyken (ya da Play modunda değilken) projendeki `Assets/ORIGIN` klasörünü tamamen sil,
zip'teki `Assets/ORIGIN` klasörünü ve yanındaki `ORIGIN.meta` dosyasını `Assets/` içine kopyala, sonra
**ORIGIN → Setup Project**'i tekrar çalıştır. Zip artık sabit GUID'li `.meta` dosyaları içeriyor, böylece sonraki
güncellemelerde sahnedeki script bağlantıları kopmuyor.

Input: Unity 6 varsayılanı olan yeni Input System ile de, eski Input Manager ile de çalışır (`InputAdapter`).

## Kontroller

| Tuş | İşlev |
|---|---|
| WASD / oklar | Yürü (Shift: koş) |
| Fare | Bak |
| E / sol tık | Kullan (not oku, parça al, kapak/merdiven, kapıya parça yerleştir) |
| F / sağ tık | Duvara tebeşirle işaret çiz (işaretler odayla birlikte döner) |
| Space | Merdivenden bırak |
| Esc / P | Duraklat (Ayarlar: hassasiyet, ses, ters Y, ses altyazıları) |
| F1 | Profiling ve debug menüsü |
| F2 | Canlı performans katmanı (FPS, GPU ms, batch, SetPass, fizik) |

## Oyunda neler var (Phase I must-have listesi)

- 26 odalı küp, ortada dönüşleri süren makine (ızgaralardan görünen dişliler).
- Sabit rutin: üst saat yönünde, orta saat yönünün tersine, alt saat yönünde; 18 sn arayla (ilk sürümde 30 sn idi, oyun testinden sonra kısaltıldı); 12 dönüşte küp başa döner.
- Normal kapılar, ritim kapıları (belirli katmanın dönüşünden sonra 14 sn açılır, turuncu lamba),
  tek yönlü kapılar (mavi lamba), zemin kapakları (aşağı düşme), merdivenli tavan ızgaraları (yukarı çıkma),
  üst katta "hiçbir yere çıkmayan" merdiven (rüzgar, fısıltılı melodi ve "There is no up. Only down." notu).
- 3 anahtar parçası (biri üst katta), başlangıç odası = çıkış, kapının altından sızan ışık, 3 yuva.
- İpuçları: kat ışık rengi (üst soğuk beyaz, orta sarı, alt loş kırmızı), dış duvarlar teal boyalı
  (sayısı konumu söyler: 3 köşe, 2 kenar, 1 yüz), çekirdeğe bakan duvarlarda dişli görünen ızgara,
  başlangıç odasının kapı altından sızan ışık (3D müzik kutusu melodisi de var ama oyun testinden sonra varsayılan olarak kapalı: `GameBootstrap.playMusicBox`), dönüşten önce çan sesleri (üst 1, orta 2, alt 3)
  ve sadece dönecek katmanın ışıklarının titremesi.
- Tebeşir, sabit sırada çıkan 6 not (sonuncusu "The way out is where you began."), ana menü, duraklatma, ayarlar,
  uyanış girişi ve kapıdan çıkınca kameranın geri çekilip küpü dışarıdan gösterdiği bitiş sahnesi.
- Görsel karakter: her odada kodla boyanmış çerçeveli bir tablo (8 desen: kırmızı güneş, yukarıdan 3×3 küp, halkalar,
  renk blokları, aşağı inen merdiven, sarmal, göz, çizgiler; 128 px dokular paylaşılıyor, yani 8 malzeme).
  Aynı oda hep aynı tabloyu gösterir, yön bulmada işaret olarak da işe yarar (`World/Paintings.cs`).
- Bitiş sahnesi: kısa bir geçişten sonra oda içinden, oyuncunun koyu silüeti kapıdan ışığa yürür; arkasındaki
  sıcak spot ışık gölgesini dışarıdaki uzun yürüme yoluna düşürür. Sonra kamera kafasının üstünden kapıdan çıkar
  ve küpü dışarıdan gösterir (`World/EndingFigure.cs`, `GameBootstrap.EndingRoutine`).
- Dışarıdan görünüş: menü ve bitiş çekiminde küpün 27 hücresi katman rengindeki parlayan dikişlerle belli
  (`World/CubeFrame.cs`). Dikişler katmanla birlikte döner; oyun sırasında kapalıdır, performansı etkilemez.
- Yardım ipuçları (Ayarlar → "Puzzle hints", varsayılan açık): sağ üstte sonraki dönüşün katmanı ve kalan süre,
  sol üstte parça sayacı (0/3), kapalı ızgara/kapakta "kaç dönüş sonra, hangi katman (kaç çan), yaklaşık kaç sn"
  sonra hizalanacağı (ızgaranın kopyası üzerinde gelecek dönüşler simüle edilerek hesaplanır), ritim kapısının
  yanında hangi katmanın dönüşünü beklediği ve kapı açılınca "14 saniye" uyarısı.
- Çözülebilirlik kontrolü (editor menüsü + layout inspector butonu) ve profiling için debug menüsü.

### Phase I'e göre bir tasarım notu (rapora yazmaya değer)
Bir yatay katman dönerken o katmandaki odalar birlikte döner, yani **yatay komşular hiç değişmez**.
Değişen tek şey dikey hizalama (hangi odanın üstte/altta olduğu) ve odaların mutlak konumu.
Bu yüzden:
- Bulmacanın zorluğu kapak/ızgara/merdiven hizalamasında, ritim kapılarında ve tek yönlü kapılarda.
- "İlk dönüşte oyuncu bir sonraki odanın kaydığını görür" fikri, başlangıç odasının **tavan ızgarasından**
  gerçekleşiyor: ilk dönüş orta katman ve oyuncu yukarı baktığında erken tetikleniyor, üstteki oda kayıp gidiyor.
  (Yatay bir kapıdan bakınca aynı katmandaki oda seninle birlikte döndüğü için kaymaz.)

Çözülebilirlik testi tasarlanan layout için: döngü 12 dönüş, tüm parçalar ulaşılabilir, başlangıca dönülemeyen
oda yok, kilitlenme (soft-lock) durumu yok. En kısa tam çözüm 34 hamle (Tests klasöründeki çıktıya bak).

## Kendi asset'lerini eklemek (malzeme, doku, tablo, ses, model)
**ORIGIN → Setup Project** artık `Assets/ORIGIN_Content/` klasörünü de oluşturur (ya da tek başına:
**ORIGIN → Create or Update Theme**). Bu klasör `Assets/ORIGIN` dışında, yani script güncellemesinde silinmez.

- `OriginTheme.asset`: tek ScriptableObject; tüm slotlar Inspector'da. Boş slot = koddaki hazır sürüm.
- `Materials/Surface_*.mat`: iç duvar, dış (teal) duvar, zemin, tavan, metal, kapı, ahşap, pirinç. Renk değiştir ya da
  Base Map / Normal Map'e doku sürükle. Duvar/zemin UV'leri metre cinsinden, doku gerilmez (`Texture Tile Metres`).
- Katman ışık renkleri ve şiddetleri (üst/orta/alt).
- `Paintings/Painting_0..7.png`: hazır tablolar PNG olarak. Üzerine çiz ya da kendi resimlerini listeye ekle (istediğin kadar).
- Sesler: her oyun sesi için bir slot (Chime, Rumble, Footstep...). `Sounds/Built-in (reference)/` içinde mevcut sesler WAV olarak.
- Prop'lar: anahtar parçası modeli, başlangıç odası sandalyesi, not sandığı, odaların boş köşeleri için rastgele dekorlar
  (aynı oda her zaman aynı dekoru alır). Modeller otomatik boyutlanır ve yere oturtulur (`PropUtil`).

Kod: `World/OriginTheme.cs`, `World/MaterialLibrary.cs` (`ForSurface`, `TileUVs`), `World/PropUtil.cs`,
`Editor/OriginThemeTools.cs`. Eski `GameBootstrap` ses alanları hâlâ çalışır, theme'deki slot önceliklidir.
Dışarıdan ses/model kullanırsan rapordaki kaynaklar bölümüne ekle (lisans: CC0 / CC-BY).

Yeni bir seviye: **ORIGIN → Create Default Layout Asset**, sonra asset'i Inspector'dan düzenle ve
"Check solvability" butonuna bas. Kod değişikliği gerekmez.

## Profiling (performans değerlendirmesi, %30)

### Ana technical challenge: final sahnesi (dökülen küpler)
3. anahtar takılınca başlangıç odası sarsılır, tavandan yüzlerce/binlerce fiziksel küp dökülür, sonra çıkış kapısı
açılır ve oyuncu küplerin arasından yürüyüp çıkar (`World/FallingCubes.cs`, `World/ExitDoor.cs`). Küp modeli, materyali,
sayısı ve boyutu `OriginTheme` → "Final: falling cubes" slotlarında (boşsa iç duvar materyaliyle düz küp).
Deney `final_cubes` (11 konfigürasyon, F1'de varsayılan): küp sayısı 0/250/1000/2000 × çizim naive/shared/instanced ×
fizik mesh_dynamic/box_dynamic/box_baked. Kayıt ilk küp düştüğü anda başlar. Grafikler:
`python Tools/plot_final_cubes.py frames_final_cubes.csv` (medyanlar, fizik için ortalama, yağmur sırasında p95).
F1 → "Watch the finale (cube rain)" sahneyi kayıt yapmadan oynatır (Profiler ekran görüntüsü için).
Ek deney `shadow_challenge`: gölgeli ışık sayısı × URP gölge atlas boyutu × küçük objelerin gölgesi
(`Profiling/RenderChallenge.cs`, `Tools/plot_shadow_challenge.py`).

### Eski deneyler (Phase I planı)

Üç parametre + dönüş maliyeti testi (Phase I'deki plan):

| Deney | Konfigürasyonlar | Ana metrikler |
|---|---|---|
| `cube_size` | 2³, 3³, 4³, 5³ oda (sadece test için; oyun hep 3³) | FPS, 1% low, GPU ms, batch, SetPass, bellek |
| `shadow_lights` | Oda başına 0 / 1 / 2 gölgeli ışık (her odada hep 2 ışık var, sadece gölge sayısı değişir) | GPU ms, shadow casters, FPS |
| `culling` | 3³ ve 5³, kırpma kapalı/açık | Batch, SetPass, GPU ms, FPS |
| `rotation_colliders` | 3³ ve 5³, statik collider vs katman başına kinematik Rigidbody, 6 sn'de bir dönüş | Dönüş sırasındaki frame ms ve fizik ms (ortalama ve maksimum) |

Adımlar:
1. **File → Build Profiles / Build Settings → Development Build** işaretle, build al (ölçümler editor'de değil build'de yapılmalı).
2. Build'i aç, **F1 → Duration 60 s, Repeats 3 → Run selected**. (Tamamı yaklaşık 45 dk sürer; önce 10 s / 1 tekrar ile dene.)
   İstersen aynı anda Unity Profiler'ı build'e bağla (Window → Analysis → Profiler, "Autoconnect Profiler") ve
   ekran görüntüleri al: CPU modülünde `Physics.Processing`, GPU ve Rendering modülleri.
3. CSV'ler: F1 menüsündeki "Open output folder" ile açılır
   (Windows: `%USERPROFILE%\AppData\LocalLow\<Company>\<Product>\ORIGIN_Profiling\<tarih>`).
   `summary.csv` her koşu için bir satır, `frames_<deney>.csv` her kare için bir satır.
4. Grafik ve tablolar: `pip install pandas matplotlib` sonra
   `python Tools/analyze_profiling.py <CSV klasörü>` → `results.md` + PNG grafikler.

"Free-fly with these settings" ile kayıt yapmadan aynı kamera yolunu izleyip Profiler'a canlı bakabilirsin;
"Play the game with these" oyunu seçilen gölge/kırpma/collider ayarlarıyla başlatır.

## Teknik zorluklar kodda nerede
1. **Mantıksal ızgara ile dünyanın senkronu:** `Core/CubeGrid.cs` (tek doğru kaynak, indeks rotasyonu),
   `Game/RotationController.cs` (önce ızgara, sonra animasyon, sonra snap), `World/CubeWorld.cs` (`SnapLayer`),
   `World/DoorPanel.cs` (`Resolve`, her dönüşten sonra), `Core/Solvability.cs` (12 dönüşlük döngüyü simüle eder).
2. **Oyuncuyu dönen odayla taşımak:** `Player/PlayerController.cs` (`BeginCarry` / `CarryUpdate` / `EndCarry`),
   merdivendeyken dönüş başlarsa `ForceOffLadder`.
3. **Çok sayıda ışıklı odanın render ve fizik maliyeti:** `World/VisibilityCuller.cs`, `World/RoomBuilder.cs`
   (gölgeli ışık sayısı), `World/CubeWorld.cs` (katman başına kinematik Rigidbody), `Profiling/*`.

## Testler (Unity gerekmez)
```
cd Tests && dotnet run
```
Dönüş matematiği, 4 dönüşte katmanın geri gelmesi, çıkışın hep dışarı bakması, çözülebilirlik ve
oluşturulan 2³/4³/5³ küplerin döngüsü kontrol edilir.

## Bilinen durum
Kod Unity referans kütüphanelerine karşı hatasız derleniyor ve çekirdek mantık testleri geçiyor, ancak bu ortamda
Unity Editor olmadığı için oyun henüz Unity içinde çalıştırılarak denenmedi. İlk açılışta küçük ayarlar
(ışık şiddeti, ses seviyeleri, kapı zamanlamaları) gerekebilir; Console'daki hata/uyarıları paylaşırsan düzeltirim.

## Video
**Kolay yol: ana menüde "Watch demo".** Yaklaşık 1,5 dakikalık, eller serbest bir tur oynar (`Game/DemoDirector.cs`):
uyanış, tavan ızgarasından ilk dönüş ve çanlar, kapılardan yürüme, not okuma, tablo, merdivenle yukarı çıkma,
kendi katmanın dönerken taşınma ("Something is moving. Hold still."), parça alma, ritim kapısı, çıkış kapısı,
silüet ve küpün dışarıdan görünüşü. Kısa İngilizce altyazılar var. Gerçek oyun sistemleri çalışır; sadece oyuncu
scriptle yönetilir ve dönüşler zamanlayıcı yerine sırası gelince tetiklenir. Esc ile duraklatılır, menüye dönünce durur.

Unity Recorder paketi (Window → General → Recorder) ya da OBS ile 2-3 dakikalık oynanış: uyanış, ilk dönüş,
merdiven, parça toplama, ritim kapısı, çıkış ve kameranın geri çekilmesi.
