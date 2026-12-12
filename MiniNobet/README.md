# MiniNobet: hekim nöbet çizelgesi

Hastanelerde aylık nöbet listesi çoğu zaman Excel'de, elle hazırlanır. Bu iş saatler sürer, kuralları kaçırmak kolaydır ve adalet tartışması yaratır. MiniNobet bu süreci üç adımda ele alır:

1. **Çözüm:** Kısıt tabanlı bir çözücü çizelgeyi saniyenin altında üretir.
2. **Denetim:** Her değişiklik çözücüden bağımsız bir kural denetçisinden geçer.
3. **Adalet:** Yük puanla ölçülür ve aylar arasında devreden bakiyeyle dengelenir.

Çözücü (açgözlü başlangıç + benzetimli tavlama) harici bir kütüphane kullanmadan C# ile yazıldı.

## Ekran görüntüleri

**Yayındaki aylık çizelge**: sıfır sert kural ihlali, çözücünün ceza puanı düşüşü, kişi başı puan/hedef ve devreden bakiye

![Yayındaki aylık çizelge](docs/cizelge.png)

**Raporlar**: kişi bazında aylık puan, hedeften fark ve yıl içi kümülatif fark

![Raporlar](docs/raporlar.png)

## Teknoloji

| Katman | Kullanılan |
|---|---|
| API | .NET 10 Minimal API, EF Core 10 (SQL Server), saklı yordamlar için Dapper, JWT ve rol/birim bazlı yetki |
| Veritabanı | SQL Server Express. `nobet`, `guvenlik` ve `rapor` şemaları |
| Çözücü | Açgözlü başlangıç + simulated annealing (yeniden atama ve takas hamleleri) |
| Arayüz | React 19, TypeScript, Vite |
| Test | xUnit + WebApplicationFactory (39 test) |

## Çalıştırma

Ön koşullar: .NET 10 SDK, Node 20+, ve `.\SQLEXPRESS01` örneği. Bağlantı dizesi `src/MiniNobet.Api/appsettings.json` dosyasında.

API ilk açılışta migration'ları uygular ve sentetik veriyi üretir (yaklaşık 15–30 sn). Önce API'yi başlatın:

```powershell
cd src/MiniNobet.Api; dotnet run --urls http://localhost:5600
```

Sonra arayüzü başlatın. Vite 5177 portunda açılır ve istekleri 5600'e yönlendirir:

```powershell
cd web; npm install; npm run dev
```

Testleri çalıştırmak için:

```powershell
dotnet test MiniNobet.sln
```

Tüm demo hesaplarının şifresi `Demo.2026!`. Personel hesapları `ad.soyad` biçimindedir (Türkçe karakterler ASCII'ye çevrilir).

| Kullanıcı | Rol | Ne yapabilir |
|---|---|---|
| `sorumlu.acil`, `sorumlu.dahiliye`, `sorumlu.cerrahi` | Birim sorumlusu | Çizelge oluşturur, elle düzenler, yayınlar, ayı kapatır. İzin ve değişim taleplerini onaylar. Birim raporlarını görür. |
| `elif.aydin`, `can.demir` (Acil asistanları) | Hekim | Kendi nöbetlerini görür, takvime ekler. Tercih ve izin girer. Devir ya da takas talebi açar, gelen talebe yanıt verir. |
| `yonetici` | Yönetici | Tüm birimleri **salt okur** ve raporları görür. Çizelge değiştiremez. |

## Kurallar

**Sert kurallar asla bozulmaz.** Çözücü hamlelerinde, elle düzenlemede, değişimde ve yayında aynı denetim uygulanır:

| Kod | Kural |
|---|---|
| `IZINLI` | Onaylı izin gününe görev verilmez. |
| `NOBET_SONRASI` | 24 saat nöbetin ertesi günü görev verilmez. Önceki ayın son günü de dikkate alınır. |
| `AYNI_GUN` | Kişi başına günde tek görev. Veritabanında filtrelenmiş benzersiz indeks `UX_Atama_KisiGun` ile de korunur. |
| `AYLIK_SINIR` | Kişinin aylık en fazla nöbet sayısı aşılmaz. |
| `UNVAN_UYUMSUZ`, `MUAF` | Görev doğru unvandaki kişiye verilir. Nöbetten muaf personele görev verilmez. |
| `KIDEMLI_YOK` | Acil ve Dahiliyede her asistan nöbet ekibinde en az bir kıdemli asistan (2. yılını doldurmuş) bulunur. |
| `ACIK_SLOT` | Tüm görevler doldurulur. Personel yetmezse çözücü açık görevi raporlar ama diğer kuralları bozmaz. |

**Yumuşak hedefler ağırlıklı ceza puanıyla en aza indirilir:**

| Hedef | Ceza |
|---|---|
| Puan sapması | 10 × (puan − adil pay)² |
| Hafta sonu ve tatil sayısının sapması | 6 × fark² |
| İstemediği güne nöbet | 12 |
| İstediği günün verilmemesi | 3 |
| İki nöbet arasında tek gün olması (gün aşırı nöbet) | 4 |

### Puan ve adil pay

**Gün puanları:**

| Gün | Puan |
|---|---|
| Hafta içi | 1 |
| Cuma | 1,25 |
| Hafta sonu | 1,5 |
| Arife | 1,5 |
| Resmî tatil | 2 |

İcap, aynı günün 24 saat nöbetinin yarısı kadar puan alır.

Adil pay, aynı unvandaki toplam işin kişilere paylaştırılmasıyla bulunur. Her kişinin ağırlığı **yük katsayısı × izinsiz gün oranı**'dır. Örneğin yarı yüklü bir asistan (katsayı 0,5) yarı pay alır; 10 gün izinli olan biri 21/31 pay alır.

**Devreden bakiye:** Ay kapanınca her kişinin hedefi ve gerçekleşen puanı `Bakiyeler` tablosuna yazılır. Sonraki ayda kişinin hedefi, son 12 aydaki farkının (ortalamaya göre) yarısı kadar düzeltilir. Ay içinde devir alıp fazla nöbet tutan biri, sonraki ay daha az nöbet alır.

## İş akışı

1. **Hazırlık:** Hekimler gelecek ay için en fazla 4 "istemiyorum" ve 4 "istiyorum" günü işaretler, izin talebi girer. Sorumlu izinleri onaylar.
2. **Oluşturma:** Sorumlu "Çizelge oluştur" der. Çözücü sert kuralları bozmadan ceza puanını düşürür. Örneğin Acil ocak ayı için ceza 305'ten 30'a iner (yaklaşık 0,3 sn).
3. **Elle düzenleme:** Bir göreve tıklanınca tüm adaylar listelenir. Her aday için uygun olup olmadığı ve uygun değilse hangi kuralı bozacağı yazar; ayrıca atanırsa puanı ile adil payı görünür. Kilitlenen atama yeniden oluşturmada korunur.
4. **Yayın:** Sert ihlal varsa çizelge yayınlanamaz. Yayından sonra tercihler kilitlenir.
5. **Nöbet değişimi:** Hekim devir ya da takas talebi açar, karşı taraf kabul eder, sorumlu onaylar. Her adımda kurallar yeniden denetlenir. Onay koşullu güncellemedir: nöbet bu arada el değiştirmişse onay reddedilir (`ESZAMANLI`) ve aynı nöbete bağlı diğer açık talepler iptal edilir. Aynı nöbet için aynı anda tek açık talep olabilir; bunu filtrelenmiş benzersiz indeks sağlar.
6. **İzin çakışması:** Yayındaki çizelgede nöbeti olan güne izin, önce nöbet devredilmeden onaylanamaz (`IZIN_NOBET_CAKISMASI`). Taslakta çakışan görevler boşaltılır.
7. **Kapanış:** Ay bitince sorumlu ayı kapatır ve bakiye yazılır.
8. **Takvim:** Hekim nöbetlerini `.ics` olarak indirip telefon takvimine ekleyebilir.

## SQL raporları (`rapor` şeması)

| Nesne | Ne yapar |
|---|---|
| `vw_AtamaDetay` | Atama, çizelge, birim, personel ve gün türü (hafta sonu/tatil) bilgisini birleştirir. |
| `sp_YukDagilimi` | Kişi × ay puan ve hedeften farkı hesaplar. Yıl içi kümülatif farkı `SUM() OVER (... ROWS UNBOUNDED PRECEDING)` ile çıkarır. |
| `sp_AdaletOzeti` | Birim × unvan × ay için farkın standart sapmasını, ±1,5 puan dışında kalan kişi sayısını ve özel gün aralığını verir. |
| `sp_KuralDenetimi` | Kuralları C# denetçisinden **bağımsız** olarak, `LAG()` ile SQL'de yeniden denetler (önceki ayın son günleri dahil). İki denetim aynı sonucu verir. |
| `sp_DegisimIstatistik` | Ay bazında talep, onay, ret, devir/takas ve ortalama karar süresini verir. |

## Sentetik veri

Veri 3 birimden oluşur: Acil Tıp, İç Hastalıkları ve Genel Cerrahi. Toplam 48 hekim var; aralarında bir yarı yüklü asistan ve bir nöbetten muaf asistan bulunur.

- **Geçmiş:** Bugünden geriye 3 ay üretildi, yayınlandı, içinde devir ve takaslar yapıldı ve ay kapatıldı. Bu aylardan bakiye oluştu.
- **Bu ay:** Çizelge yayında. Bekleyen değişim talepleri var: biri Elif'in yanıtını, biri sorumlunun onayını bekliyor.
- **Gelecek ay:** İzinler (bir kısmı onay bekliyor) ve tercihler girildi, çizelge henüz yok. Demo buradan başlar.

Tatil tablosu 2026–2027 resmî tatillerini içerir. Dinî bayram tarihleri Diyanet takvimine göre girildi ve gerekirse tablodan düzeltilebilir.

## Demo senaryosu

1. `sorumlu.acil` ile girin. Gelecek ayın boş çizelgesinde onaylı izinleri (taralı), tercihleri (✕ ve +) ve hedef puanları görün. "Çizelge oluştur" deyin.
2. Bir göreve tıklayın. Adaylar panelinde uygun olmayanların nedenlerini görün ("24 saat nöbetin ertesi günü görev" gibi). Bir atama yapın ve kilitleyin, sonra "Yeniden oluştur" deyin: kilitli atama korunur.
3. "Yayınla" deyin. İzinler sayfasında bekleyen talepleri sonuçlandırın.
4. `elif.aydin` ile girin. Nöbetlerim sayfasından bir nöbeti Can'a devretmeyi ya da takas etmeyi deneyin. Gelen talebi kabul edin ve `.ics` dosyasını indirin.
5. `sorumlu.acil` ile değişimi onaylayın. Çizelge anında güncellenir.
6. `yonetici` ile Raporlar sayfasını açın. Devreden bakiyeyi, adalet özetini, değişim istatistiğini ve SQL kural denetimini inceleyin.

## Sınırlar

- Veri sentetiktir. Gerçek kurallar (mevzuat, kurum yönergesi, nöbet ücreti hesabı) kuruma göre değişir.
- Çözücü yerel aramadır ve optimumu garanti etmez. Aynı tohum aynı sonucu verir. Çok büyük birimlerde (100+ kişi) ILP veya CP-SAT ile kıyaslanmalıdır.
- Nöbet ücreti, fazla mesai saati, HBYS/İK entegrasyonu ve bildirim (SMS, e-posta) yoktur.
- Hekimler arası birim değişimi ve rotasyon modellenmedi.
