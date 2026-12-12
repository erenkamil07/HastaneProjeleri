# MiniStok — Hastane eczane/depo stoku: İTS karekod, FEFO ve SKT riski

Hastane ana deposu (eczane) ve servis depoları arasında ilaç/tıbbi malzeme akışını yöneten küçük bir MKYS/eczane stok modülü.
Odak noktası: **miadı dolan ürünü imhaya gitmeden önce yakalamak.**

> Simülasyon: ürünler, GTIN'ler, lotlar ve hareketler sentetiktir. İTS'ye bildirim yapılmaz.

## Ekran görüntüleri

**SKT risk paneli**: tüketim hızına göre tahmini imha tutarı ve net kazançlı transfer önerisi

![SKT risk paneli](docs/risk.png)

**Parti bazında stok**: en yakın SKT üstte, İTS ve soğuk zincir işaretleri

![Parti bazında stok](docs/stok.png)

## Öne çıkanlar

- **İTS karekod (GS1 DataMatrix) ayrıştırıcı**:
  - Desteklenen alanlar: `01` GTIN, `21` seri, `17` SKT, `10` lot, `11` üretim tarihi.
  - Değişken uzunluklu alanlar GS (`\u001d`) ayırıcısıyla biter.
  - Kabul edilen biçimler: `]d2` öneki, parantezli insan-okunur biçim, metin olarak yazılmış `<GS>`/`{GS}`.
  - SKT'de gün `00` ise ayın son günü kabul edilir.
  - GTIN kontrol basamağı GS1 mod-10 ile doğrulanır.
- **FEFO (First Expired, First Out)**:
  - Her çıkışta en erken SKT'li parti önerilir. Miadı geçmiş parti asla çıkmaz.
  - Daha geç miatlı kutu okutulursa `FEFO_UYARI` döner (yumuşak engel).
  - Gerekçe yazılırsa işlem yapılır ve hareket "FEFO istisnası" olarak işaretlenir.
- **Tüketim hızına dayalı SKT riski**:
  - Sabit "90 gün kaldı" eşiği yerine, her depo için son 30 günün tüketim hızıyla FEFO sırası simüle edilir.
  - Sonuç: *"bu partiden SKT'ye kadar kaç adet tüketilemeyecek?"* sorusunun cevabı, ₺ değeriyle.
- **Transfer önerici**:
  - Riskli fazlayı, aynı ilacı daha hızlı tüketen depoya taşımayı önerir.
  - Hedef deponun kendi partilerinde yaratacağı yeni risk düşülür; yalnız net kazancı olan öneriler gelir.
  - Öneri tek tıkla uygulanır.
- **Stok bütünlüğü**:
  - Stok koşullu `UPDATE … WHERE Miktar >= m` ile düşer.
  - CHECK kısıtları ve benzersiz `(GTIN, seri)` ile `(malzeme, lot)` indeksleri vardır.
  - Talepler rowversion ile korunur; hareket defteri değişmezdir.
  - İTS mutabakatı: "stokta" kutu sayısı = parti stoğu.
- **SQL raporları** (`rapor` şeması):
  - `vw_StokDetay`
  - `sp_StokDegeriSktBandi` (PIVOT)
  - `sp_ImhaRaporu` (CTE + ROW_NUMBER)
  - `sp_FefoUyum`
  - `sp_ItsMutabakat`

## İş kuralları

| Kod | Durum | Ne zaman |
|---|---|---|
| `FEFO_UYARI` | 409 | Depoda daha erken SKT'li parti varken gerekçesiz çıkış |
| `KISA_MIAD` | 409 | Mal kabulde SKT'ye 90 günden az kalmışsa (gerekçe gerekir) |
| `MUKERRER_KAREKOD` | 409 | Aynı GTIN+seri ikinci kez kabul ediliyor |
| `KAREKOD_KULLANILMIS` | 409 | Kullanılmış/imha edilmiş kutu tekrar okutuldu |
| `KAREKOD_GEREKLI` | 422 | İTS takipli ilaç karekodsuz sarf ediliyor |
| `STOK_YETERSIZ` | 409 | Çıkış miktarı FEFO ile karşılanamıyor |
| `TALEP_KAPALI` | 409 | Karşılanmış/reddedilmiş talep tekrar işleniyor |

Hatalar `ProblemDetails` olarak döner; `kod` ve `ek` alanları arayüzün doğru tepkiyi vermesini sağlar.

## Roller

| Kullanıcı | Rol | Yetki |
|---|---|---|
| `eczaci` | Eczacı | Mal kabul, transfer, imha, talep karşılama, risk önerisi uygulama, raporlar |
| `hemsire.acil`, `hemsire.dahiliye` | Hemşire | Yalnız kendi servis deposu: sarf, talep, stok görüntüleme |
| `yonetici` | Yönetici | Risk paneli ve raporlar |

Şifre (hepsi): `Demo.2026!`

## Mimari

```
MiniStok/
├─ src/MiniStok.Api        .NET 10 minimal API · EF Core 10 (SQL Server) · Dapper (raporlar) · JWT
│  ├─ Alan/                Karekod, Fefo, SktRisk (saf, test edilebilir) · DepoServisi (işlemler)
│  ├─ Veri/                Varlıklar, DbContext, 60 günlük simülasyonla başlangıç verisi
│  ├─ Uclar/               HTTP uçları + IslemHatasi → ProblemDetails
│  └─ Migrations/          Şema + elle yazılmış rapor görünüm/yordamları
├─ tests/MiniStok.Tests    xUnit: karekod, FEFO, risk/transfer, yetki (WebApplicationFactory) — 40 test
└─ web/                    React 19 + TypeScript + Vite
```

## Çalıştırma

Gereken: .NET 10 SDK, Node 20+, SQL Server (Express yeterli). Bağlantı dizesi `src/MiniStok.Api/appsettings.json` → `ConnectionStrings:Stok` içindedir.
İlk açılışta migration'lar uygulanır ve demo verisi yüklenir.

```powershell
cd src/MiniStok.Api; dotnet run --urls http://localhost:5400
```

```powershell
cd web; npm install; npm run dev
```

```powershell
dotnet test MiniStok.sln
```

Arayüz: http://localhost:5175 (API'ye `/api` vekili ile bağlanır).

## Demo senaryosu (5 dakika)

1. **eczaci** ile girin. SKT Risk Paneli şunları gösterir:
   - Dahiliye'deki seftriakson fazlası 42 gün içinde tüketilemeyecek.
   - Acil aynı ilacı çok daha hızlı tüketiyor.
2. Öneriyi **Uygula**. Risk değeri düşer ve hareket defterine transfer yazılır.
3. Çıkış yapıp **hemsire.acil** ile girin → *Hastaya Sarf*:
   - Hasta protokolü girin ve raftan seftriakson kutusu "okutun".
   - Gelen kutu yeni partidense **FEFO uyarısı** çıkar. Gerekçe yazıp uygulayın.
   - Aynı kutuyu tekrar okutmak `KAREKOD_KULLANILMIS` döner.
4. Hemşire olarak *Talepler*'den ana depoya talep açın. Eczacı ile FEFO planını görüp **Karşıla**'ya basın.
5. *Mal Kabul*:
   - Koli simülasyonu ile karekodlar üretin ve okutun.
   - SKT'si yakın bir koli `KISA_MIAD` gerekçesi ister.
   - Aynı koliyi tekrar okutmak `MUKERRER_KAREKOD` döner.
6. *Raporlar*'da şunlara bakın:
   - SKT bantlarına göre stok değeri
   - Aylık imha kaybı
   - Depo bazında FEFO uyumu (az önceki istisna görünür)
   - İTS mutabakatı

## Sınırlar / bilinçli basitleştirmeler

- Kutu düzeyinde **raf/konum** tutulmaz; karekod depo bazında izlenir.
- İTS'ye bildirim (alım, satış/sarf, imha) yapılmaz. Bildirim kuyruğu eklenebilecek doğal bir sonraki adımdır.
- Soğuk zincir yalnız işarettir, sıcaklık kaydı yoktur.
- Tüketim hızı basit 30 günlük ortalamadır; mevsimsellik veya trend yoktur.
- Sipariş/satın alma ve MKYS entegrasyonu kapsam dışıdır.
