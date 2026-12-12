# MiniHBYS — SGK kesintilerini faturadan önce yakalayan mini hastane bilgi yönetim sistemi

> **Simülasyon projesidir.** Tüm hasta verileri sentetiktir. MEDULA ve e-Nabız bağlantıları yerel **mock** servislerdir;
> gerçek SGK / Sağlık Bakanlığı servislerine bağlanmaz. SUT kodları ve fiyatları **temsilidir**.

Poliklinik akışını uçtan uca kuran bir HBYS prototipi: **hasta kabul → MEDULA provizyonu → muayene (ICD-10, SUT, LOINC) →
fatura ön denetimi → e-Nabız paket gönderimi**, yanında değiştirilemez bir denetim logu ve SQL tabanlı yönetici raporları.

Projenin ayırt edici parçası **ön fatura kural motoru**: SGK incelemesinde kesintiye yol açan eksikleri
(endikasyonu yazılmamış tetkik, boş muayene notu, mükerrer işlem, cinsiyet/basamak uyumsuzluğu…) fatura kesilmeden yakalar,
riskli tutarı hesaplar ve düzeltme önerisi verir.

## Ekran görüntüleri

**Fatura ön denetimi**: kural bazında kesinti riski ve en riskli başvurular

![Fatura ön denetimi](docs/fatura.png)

**e-Nabız gönderim kuyruğu (outbox)**: paket durumu, deneme sayısı ve SYS takip numaraları; mock servisler arayüzden çökertilebilir

![e-Nabız gönderim kuyruğu (outbox)](docs/enabiz.png)

**Yönetici paneli**: `rapor` şemasındaki view ve saklı yordamlardan okunan günlük özet

![Yönetici paneli](docs/panel.png)

## Neden bu problem?

- Özel hastanelerde SGK fatura kesinti oranı **%0,13–%1,72** arasında; kesintilerin **sayıca en sık nedeni dosyada endikasyon
  ve muayene bilgisinin eksik olması**, tutarca en büyük nedeni yanlış basamaklandırma (DergiPark ve Bakırçay Üniversitesi çalışmaları).
- Süresinde itiraz edilmeyen kesinti kabul edilmiş sayılır. Hastaneler bu kontrolü çoğunlukla manuel "dosya hazırlama rehberleri" ile yapıyor.
- Bu kontrolü fatura öncesinde otomatik yapmak, hem fatura biriminin iş yükünü hem de gelir kaybını azaltır.

## Mimari

```mermaid
flowchart LR
    W["React + TypeScript<br/>(web)"] -->|REST /api| A["ASP.NET Core 10 API"]
    A -->|EF Core + Dapper| DB[("SQL Server<br/>hbys · ref · rapor<br/>entegrasyon · denetim")]
    A -->|SOAP / WCF + Basic Auth| M1["MEDULA mock<br/>(provizyon)"]
    Q["e-Nabız gönderim servisi<br/>(BackgroundService)"] -->|SOAP| M2["e-Nabız mock<br/>(SYS paketleri)"]
    A -. outbox .-> DB
    Q -->|kuyruğu okur| DB
    subgraph Mock["MiniHBYS.MockServices (SoapCore)"]
      M1
      M2
    end
```

| Proje | Görev |
|---|---|
| `src/MiniHBYS.Core` | Alan mantığı: TCKN doğrulama, **fatura kural motoru** (veritabanından bağımsız, tamamen birim test edilebilir) |
| `src/MiniHBYS.Contracts` | MEDULA ve e-Nabız SOAP sözleşmeleri (sunucu ve istemci ortak kullanır) |
| `src/MiniHBYS.Api` | Minimal API uçları, EF Core veri modeli, migration'lar, SOAP istemcileri, e-Nabız kuyruk servisi, sentetik veri |
| `src/MiniHBYS.MockServices` | SoapCore ile WSDL yayınlayan sahte MEDULA ve e-Nabız; kesinti / zaman aşımı / hata simülasyonu |
| `tests/MiniHBYS.Tests` | xUnit: kural motoru, TCKN, gerçek SOAP çağrılarıyla entegrasyon testleri, kesinti senaryosu ölçümü |
| `web` | React 19 + TypeScript (Vite) arayüzü |

## Modüller

| Modül | Öne çıkan teknik nokta |
|---|---|
| **Hasta kabul** | TCKN algoritma kontrolü (istemci + sunucu), klavyeyle hızlı arama, SGK'lı hastada otomatik provizyon |
| **MEDULA provizyon** | WCF `ChannelFactory` + `BasicHttpBinding` (TransportCredentialOnly, HTTP Basic Auth), 5 sn zaman aşımı. MEDULA çökse bile başvuru açılır, provizyon sonradan tekrar denenir |
| **Poliklinik muayene** | ICD-10 tanı, SUT kodlu istem ve endikasyon, LOINC kodlu laboratuvar sonucu, referans dışı ve **panik değer** tespiti |
| **Ön fatura denetimi** | 9 kurallı motor, risk skoru, riskli tutar (aynı satır iki kez sayılmaz), engelleyici bulgu varsa faturalama `422` ile reddedilir |
| **e-Nabız kuyruğu** | **Outbox deseni**: paket iş kaydıyla aynı transaction'da yazılır; arka plan servisi gönderir; geçici hatada **exponential backoff** (5 sn → 5 dk), kalıcı hatada elle müdahale |
| **Denetim logu** | SAMİLOG'dan esinlenen **hash zinciri** (SHA-256, T-SQL `HASHBYTES`), `UPDLOCK/HOLDLOCK` ile çatallanmaz, `INSTEAD OF` trigger ile UPDATE/DELETE yasak, `LAG()` ile zincir doğrulama |
| **Yönetici raporları** | Ayrı `rapor` şeması: view'lar + çoklu sonuç kümesi dönen stored procedure, Dapper `QueryMultiple`; indeks dostu tarih aralığı filtreleri |

### Fatura kuralları

| Kod | Kural | Seviye |
|---|---|---|
| R01 | Muayene notunda şikâyet veya bulgu yok | Engelleyici |
| R02 | Hiç ICD-10 tanısı yok | Engelleyici |
| R03 | Endikasyon gerektiren işlemde gerekçe yok / çok kısa | Engelleyici |
| R04 | İşlem, girilen tanılarla uyumsuz (ör. tiroid tanısı olmadan TSH) | Uyarı |
| R05 | Aynı işlem aynı gün izin verilenden fazla | Engelleyici |
| R06 | SGK'lı hastada MEDULA takip numarası yok | Engelleyici |
| R07 | Cinsiyete özel işlem uyumsuz (kadına PSA, erkeğe mamografi) | Engelleyici |
| R08 | İşlem tesisin basamağında yapılamaz (2. basamakta PET-BT) | Engelleyici |
| R09 | Faturalanan tetkikin sonucu dosyada yok | Uyarı |

Yeni kural eklemek için `IFaturaKurali` arayüzünü uygulayan bir sınıf yazmak yeterli (`src/MiniHBYS.Core/Faturalama/Kurallar.cs`).

### Kural motoru ölçümü

`KesintiSenaryoTestleri`, bilerek hatalı üretilmiş 300 sentetik faturayı motora verir (%30 temiz, %70 tek tip hata):

| Senaryo | Adet | Doğru | Oran |
|---|---:|---:|---:|
| Temiz fatura (yanlış alarm yok) | 100 | 100 | %100 |
| Muayene notu eksik | 29 | 29 | %100 |
| Tanı yok | 14 | 14 | %100 |
| Endikasyon eksik | 21 | 21 | %100 |
| Tanı-işlem uyumsuzluğu | 22 | 22 | %100 |
| Mükerrer işlem | 22 | 22 | %100 |
| Provizyon yok | 25 | 25 | %100 |
| Cinsiyet uyumsuzluğu | 19 | 19 | %100 |
| Basamak uygunsuzluğu | 22 | 22 | %100 |
| Sonuç yok | 26 | 26 | %100 |

**Dürüst not:** Bu ölçüm, kuralların *tanımlı hata kalıplarını* doğru yakaladığını gösterir; gerçek SGK inceleme verisi üzerinde
bir doğruluk iddiası değildir. Gerçek dünyada kesinti nedenleri bu dokuz kuraldan çok daha fazladır.

## Çalıştırma

Gereksinimler: .NET 10 SDK, Node.js 22+, Docker Desktop.

```powershell
# 1) Veritabanı (SQL Server 2022 Developer, port 14333)
docker compose up -d sqlserver

# 2) Mock MEDULA / e-Nabız servisleri  → http://localhost:5200
dotnet run --project src/MiniHBYS.MockServices

# 3) API → http://localhost:5100  (ilk açılışta migration + sentetik veri otomatik yüklenir)
dotnet run --project src/MiniHBYS.Api

# 4) Arayüz → http://localhost:5173
cd web; npm install; npm run dev
```

Docker yerine bilgisayarda kurulu bir SQL Server (ör. Express) kullanmak için bağlantıyı ortam değişkeniyle verin:

```powershell
$env:ConnectionStrings__Hbys = 'Server=.\SQLEXPRESS;Database=MiniHBYS;Integrated Security=True;TrustServerCertificate=True'
dotnet run --project src/MiniHBYS.Api
```

Her şeyi konteynerde çalıştırmak için: `docker compose --profile tam up -d --build` → http://localhost:8080

Testler (SQL Server gerektirmez): `dotnet test`

## 5 dakikalık demo senaryosu

1. **Hasta Kabul** → `99999999990` ara → Dahiliye, hekim seç → **Başvuru aç**: MEDULA'dan 7 haneli takip numarası gelir.
2. **Muayeneye git** → şikâyeti yaz ama bulguyu boş bırak; tanı olarak `E11.9` ekle; **HbA1c**'yi endikasyonsuz iste.
   Sağdaki **fatura ön denetimi** paneli anında kırmızıya döner: R01 (bulgu yok), R03 (endikasyon yok), R09 (sonuç yok).
3. Bulguyu ve endikasyonu doldur, HbA1c sonucunu gir (ör. 8.1) → risk sıfırlanır. **Muayeneyi tamamla** → **Faturala**.
4. **e-Nabız Kuyruğu** → 103/105/106 paketlerinin gönderildiğini gör. **Servisleri çökert** → yeni bir başvuruyu tamamla →
   paket "Tekrar denenecek"e düşer, bekleme süresi katlanarak artar → **Normale döndür** → paket kendiliğinden gider.
5. **Fatura Ön Denetimi** → son 14 günde hangi kuralın ne kadar tutarı riske attığını gör.
6. **Denetim Logu** → **Zinciri doğrula**. Sonra SQL'den trigger'ı kapatıp bir kaydı değiştir, tekrar doğrula:

```sql
ALTER TABLE denetim.DenetimKaydi DISABLE TRIGGER trg_DenetimKaydi_Degistirilemez;
UPDATE denetim.DenetimKaydi SET Kullanici = N'sahte' WHERE Id = 5;
ALTER TABLE denetim.DenetimKaydi ENABLE TRIGGER trg_DenetimKaydi_Degistirilemez;
-- Arayüzde "Zinciri doğrula" → "ZİNCİR BOZUK: #5"
```

## Mock servis davranışları

| Durum | MEDULA cevabı |
|---|---|
| TCKN algoritmik olarak geçersiz | `1001` |
| TCKN'nin 9. hanesi `0` | `1201` müstehaklık yok |
| Rastgele (%5) | `9001` sistem yoğun (geçici) |
| Rastgele (%5 / %2) | HTTP 503 / 30 sn bekleyip zaman aşımı |
| Yanlış Basic Auth | HTTP 401 |

Oranlar `GET/POST http://localhost:5200/mock/ayarlar` ile çalışırken değiştirilebilir. WSDL'ler:
`/medula/HastaKabulIslemleri?wsdl`, `/enabiz/SYSServis?wsdl`.

## Bilinçli sınırlamalar ve sonraki adımlar

- **Kapsam dışı:** yatan hasta, eczane, ameliyathane, gerçek e-imza, gerçek MEDULA/e-Nabız bağlantısı, resmi VEM paket şemaları.
- **Kimlik doğrulama yok:** kullanıcı `X-Kullanici` başlığından okunuyor. Sonraki adım: JWT + rol bazlı yetki (hekim / sekreter / faturacı).
- **Tek API örneği varsayımı:** e-Nabız kuyruğu birden çok örnekte çalışacaksa paketler `UPDLOCK, READPAST` ile "kiralanmalı".
- **Hash zinciri kuyruğun sonundan silinen kaydı yakalamaz;** bunun için son hash periyodik olarak dışarıda (ör. zaman damgası servisi) saklanmalı.
- **Oracle'a taşıma notları:** `SEQUENCE` ve view'lar doğrudan taşınır; `HASHBYTES` → `STANDARD_HASH`, `INSTEAD OF` trigger → `BEFORE UPDATE OR DELETE` + `RAISE_APPLICATION_ERROR`,
  `TOP (n)` → `FETCH FIRST n ROWS ONLY`, JSON kolonlar → `JSON`/`CLOB`.
- Fikir: muayene notunda endikasyon cümlesi olup olmadığını kontrol eden, "taslak + hekim onayı" mantığıyla çalışan bir LLM yardımcısı.

## Veri kaynakları

- **ICD-10:** WHO ICD-10'dan küçük bir alt küme. **LOINC:** gerçek kodlar; referans/panik aralıkları eğitim amaçlı yaklaşık değerler.
- **SUT ve branş kodları, fiyatlar:** temsili. Gerçek kullanım için SGK'nın yayımladığı SUT ekleriyle doğrulanmalı.
- **Hastalar:** `BaslangicVerisi.cs` ile üretilen sentetik kişiler; TCKN'ler algoritmik olarak geçerli, `9` ile başlayan uydurma numaralar.

## Giriş ve roller

JWT ile giriş yapılır, rol bazlı yetkilendirme kullanılır. Şifreler PBKDF2 hash olarak saklanır. Arka arkaya 5 hatalı denemede hesap 5 dakika kilitlenir (HTTP 423). Varsayılan politika her uç için giriş ister; yalnızca `/api/auth/giris` ve `/api/saglik` açıktır. Testler, yeni bir uç yetkisiz kalırsa kırılır.

| Kullanıcı | Rol | Erişim |
|---|---|---|
| `sekreter` | Sekreter | Hasta kabul, başvuru, provizyon |
| `dr.kaplan` | Hekim (Dahiliye) | Yalnızca kendisine atanan başvuruların muayene, tanı, istem ve sonuçları |
| `dr.polat` | Hekim (Nöroloji) | Aynı (başka hekimin kaydına yazma isteği 403 döner ve denetim loguna düşer) |
| `faturaci` | Faturacı | Fatura ön denetimi, faturalama, kesinti riski raporu |
| `yonetici` | Yönetici | Raporlar, e-Nabız kuyruğu, denetim logu, hasta kabul |

Demo şifresi tüm kullanıcılar için `Demo.2026!`. İmza anahtarı `Jwt__Anahtar` ortam değişkeniyle verilir ve en az 32 karakter olmalıdır. Geliştirme anahtarı `appsettings.Development.json` dosyasındadır.
