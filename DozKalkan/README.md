# DozKalkan — Yatak başı kapalı döngü ilaç uygulama: 5 Doğru, çevrimdışı kuyruk, mükerrer doz karantinası

Hemşirenin telefonla hasta bilekliğini ve ilaç kutusunun karekodunu okutup ilacı **doğru hastaya, doğru ilacı, doğru dozda, doğru yoldan, doğru zamanda** verdiğini doğrulayan bir web uygulaması. Hemşire ekranları telefonun tarayıcısında açılır (kurulum yok, kamera ile okutma); hekim, sorumlu hemşire ve etiket basımı aynı uygulamanın masaüstü panelindedir. Giriş yapan kullanıcının rolü hangi ekranın açılacağını belirler.
Odak noktası: **hatalı dozu kayda geçmeden önce durdurmak** — Wi-Fi'ın koptuğu koridorda bile.

> Simülasyon: hastalar, ilaçlar, GTIN'ler ve lotlar sentetiktir. HBYS, İTS veya e-Nabız'a bağlanılmaz. Klinik eşikler temsilidir.

## Ekran görüntüleri

**Mükerrer doz karantinası**: Elif çevrimdışıyken dozu uyguladı, bu arada Burak aynı dozu verdi; internet gelince Elif'in kaydı karantinaya düştü

| Telefon (Elif) | Panel: inceleme kuyruğu |
|---|---|
| ![Mükerrer doz karantinası](docs/mobil-karantina.png) | ![İnceleme kuyruğunda iki kayıt yan yana](docs/inceleme.png) |

**Bayat order**: hemşire kontrol ekranındayken hekim dozu değiştirdi; telefon 3 sn içinde kilitlendi

| Panel: order çekmecesi, v1 → v2 farkı | Telefon (Elif) |
|---|---|
| ![Order değişikliği farkı](docs/order-fark.png) | ![ORDER DEĞİŞTİ engeli](docs/mobil-order-degisti.png) |

**Servis panosu**: 24 saatlik doz matrisi, şimdiki saat iğnesi, hash zinciri durumu

![Servis panosu](docs/pano.png)

**İki hekim aynı order'ı değiştirirse**: iyimser kilit, 409 SÜRÜM ÇAKIŞMASI

![Sürüm çakışması](docs/order-cakisma.png)

**Etiket basımı**: hasta bilekliği QR ve ilaç kutusu GS1 DataMatrix, A4'e 2 × 4

![Etiket basımı](docs/etiketler.png)

## Öne çıkanlar

- **5 Doğru motoru (C# ve TypeScript'te aynı kurallar)**:
  - Telefon kararı yerelde verir; ağ beklenmez. Sunucu aynı kuralları kayıt anında yeniden çalıştırır.
  - Hasta: bileklik ↔ order hastası, alerji (etken madde) kontrolü.
  - İlaç: GTIN eşleşmesi, SKT, geri çağrılmış lot.
  - Doz: order dozu / ilaç kuvveti; tablet ve ampulde bölünmüş doz uyarısı, birim uyuşmazlığı.
  - Yol: ilacın uygun yolları. Zaman: ±30 dk pencere, 60 dk'dan erken engel, 120 dk sonrası kaçırıldı.
  - Uyarılar gerekçe ister; engeller "devam" düğmesi sunmaz.
- **Yüksek riskli ilaçta çift onay (HMAC QR)**:
  - İkinci hemşirenin telefonu `DKO1.{kullanıcı}.{dilim}.{imza}` QR'ı gösterir; 30 sn'lik dilimle döner.
  - İmza HMAC-SHA256, anahtar oturumla gelir. Kendi QR'ınız ve ekran görüntüsü (süresi geçmiş dilim) geçmez.
  - Aynı test vektörü C# ve TypeScript testlerinde birebir doğrulanır.
- **Çevrimdışı kuyruk ve idempotent senkron**:
  - Her olay önce tarayıcının IndexedDB kuyruğuna yazılır (UUIDv7 kimlik + cihaz sıra numarası), sonra gönderilir. Sayfa kapansa da olay kaybolmaz.
  - Aynı olayı tekrar göndermek aynı sonucu döner; yabancı içerikle aynı kimlik 409'dur.
- **Mükerrer doz karantinası**:
  - Bir doz için yalnız bir kabul edilen uygulama olabilir: filtrelenmiş benzersiz indeks (`UX_Uygulama_TekKabul`).
  - Anlık kanalda ikinci kayıt reddedilir; kuyruk kanalında karantinaya alınır ve sorumlu hemşirenin inceleme kuyruğuna düşer. Hasta ilacı zaten almıştır, kaydı silmek bilgi kaybıdır.
- **Bayat order koruması**:
  - Kontrol ekranı açıkken telefon order sürümünü 3 sn'de bir yoklar; değişirse `ORDER DEĞİŞTİ` kilidi düşer.
  - Eski sürümle gelen kayıt sunucuda `ORDER_DEGISTI` (anlık) veya `ESKI_ORDER` karantinası (kuyruk) olur.
  - Hekim tarafında iyimser kilit: beklenen sürüm tutmazsa `SURUM_CAKISMA` (409); her sürüm gerekçesiyle saklanır.
- **Değiştirilemez denetim izi**: her uygulama bir öncekinin SHA-256 özetini taşır; panel zinciri baştan doğrular, tek bir alanın değişmesi zinciri kırar.
- **Saat şüphesi**: kuyruktan gelen kayıtta cihaz saati sunucudan 2 dk'dan fazla ilerideyse `SAAT_SUPHELI` karantinası.

## İş kuralları

| Kod | Nerede | Ne zaman |
|---|---|---|
| `YANLIS_HASTA` | Telefon | Okutulan bileklik başka hastanın |
| `ALERJI` | Telefon + sunucu | İlacın etken maddesi hastanın alerji listesinde |
| `YANLIS_ILAC` · `SKT_GECTI` · `GERI_CAGRILI` | Telefon + sunucu | Kutu order'daki ilaç değil · miadı geçmiş · lotu geri çağrılmış |
| `YANLIS_YOL` · `COK_ERKEN` | Telefon + sunucu | Uygun olmayan yol · plandan 60 dk'dan erken |
| `GEREKCE_GEREKLI` | Sunucu | Uyarılı (geç, bölünmüş doz…) kayıt gerekçesiz geldi |
| `ONAY_GECERSIZ` | Sunucu | Yüksek riskli ilaçta onay QR'ı yok, imzası hatalı ya da süresi geçmiş |
| `ORDER_DEGISTI` / `ESKI_ORDER` | Sunucu | Kayıt eski order sürümüne göre yapılmış (anlık red / kuyruk karantina) |
| `MUKERRER` | Sunucu | Doz zaten başka bir kayıtla uygulanmış (kuyruk → karantina) |
| `SAAT_SUPHELI` | Sunucu | Cihaz saati sunucudan 2 dk'dan fazla ileride |
| `SURUM_CAKISMA` | Sunucu (409) | Hekim eski sürüm üzerinden order değiştiriyor |

Hatalar `ProblemDetails` olarak döner; `kod` ve `ek` alanları arayüzün doğru ekranı açmasını sağlar.

## Roller

| Kullanıcı | Rol | Nerede | Yetki |
|---|---|---|---|
| `elif`, `burak` | Hemşire | Telefon | Doz uygulama, senkron, onay QR'ı gösterme; panelde salt okuma |
| `murat` | Hekim | Panel | Order değiştirme ve iptal (gerekçeli, sürümlü) |
| `sevgi` | Sorumlu hemşire | Panel | İnceleme kuyruğunu kapatma, demo sıfırlama |

Şifre (hepsi): `Demo123!`

## Mimari

```
DozKalkan/
├─ src/DozKalkan.Api        .NET 10 minimal API · EF Core 10 (SQL Server, doz şeması) · JWT
│  ├─ Alan/                 Karekod (GS1), BesDogru, OnayQr (saf, test edilebilir) · UygulamaServisi (kayıt, zincir, karantina)
│  ├─ Veri/                 Varlıklar, DbContext, migration, saate göre planlanan başlangıç verisi
│  └─ Uclar/                HTTP uçları + IslemHatasi → ProblemDetails
├─ tests/DozKalkan.Tests    xUnit — 85 test (10'u gerçek SQL Server'da uçtan uca senaryo)
└─ web/                     React 19 + TypeScript + Vite — tek uygulama, rol bazlı iki arayüz · 8 test
   ├─ src/hemsire/          Telefon ekranları: servis, tara, hasta, uygula, senkron, onay QR
   │  ├─ alan/              Karekod, 5 Doğru, onay QR: C# motorunun TypeScript karşılığı
   │  ├─ depo/              IndexedDB kuyruğu, cihaz kimliği, UUIDv7
   │  └─ bilesen/           Kamera vizörü (BarcodeDetector, yoksa zxing-wasm), kontrol şeritleri, engel ekranı
   └─ src/sayfalar/         Panel: pano, orderlar, inceleme, etiket basımı
```

Görsel dil ("Klinik Telemetri & Donanım Kilidi": koyu zemin, kart yerine bordür, tabular rakamlar, sekizgen engel ekranı) Gemini ile birlikte tasarlandı.

## Çalıştırma

Gereken: .NET 10 SDK, Node 20+, SQL Server (Express yeterli). Bağlantı dizesi `src/DozKalkan.Api/appsettings.json` → `ConnectionStrings:Doz` içindedir.
İlk açılışta migration uygulanır ve dozlar o anki saate göre planlanır.

```powershell
cd src/DozKalkan.Api; dotnet run --launch-profile http
```

```powershell
cd web; npm install; npm run dev
```

```powershell
dotnet test DozKalkan.sln
```

```powershell
cd web; npm test
```

- API: http://localhost:5800. Uygulama: http://localhost:5179 (API'ye `/api` vekili ile bağlanır).
- Hemşire olarak girilince telefon ekranı açılır; masaüstünde 430 px'lik bir cihaz çerçevesinde görünür. Kamera yoksa "Simüle barkod" listesi aynı yoldan okutur.
- **İki telefon tek bilgisayarda:** her sekme `?profil=` ile kendi oturumunu ve kuyruğunu tutar. `http://localhost:5179/?profil=1` (Elif), `?profil=2` (Burak), `?profil=panel` (Sevgi / Murat). Onay QR'ı yan sekmeden okutma listesine kendiliğinden düşer.
- **Gerçek telefonla:** `cd web; npm run dev:telefon` sunucuyu yerel ağa HTTPS ile açar (tarayıcılar kamerayı yalnızca HTTPS'te verir). Telefonda `https://<bilgisayarın IP'si>:5179` adresini açın, öz imzalı sertifika uyarısını geçin. Android Chrome yerleşik barkod okuyucuyu kullanır; iPhone Safari'de zxing (WebAssembly) devreye girer.
- Gerçek telefonla okutmak için panelden **Etiket basımı** sayfasını yazdırın.

## Demo senaryosu (5 dakika)

1. `?profil=1` sekmesinde **elif** ile girin. Servis listesinde her hastanın sıradaki dozu ve geri sayımı var.
2. **Fatma Demir** → metamizol: bilekliği ve kutuyu okutun. Hasta adımında **ALERJİ** engeli çıkar, devam düğmesi yoktur.
3. **Ayşe Yılmaz** → insülin (yüksek riskli): şeritler sırayla açılır, çift onay ister.
   - İkinci sekmede (`?profil=2`) **burak** ile girip *Onay QR* sekmesini açın; QR Elif'in okutma listesine düşer.
   - Okutun, **basılı tutun** (650 ms) → **MÜHÜRLENDİ**, zincir özetiyle.
4. İki telefonda da *Senkron* → **uçak modu** açın. İkisi de **Mehmet Kaya** metoprolol dozunu uygulasın (ikisi de yerelde mühürlenir, kuyrukta bekler).
   - Önce Elif'in, sonra Burak'ın uçak modunu kapatın: Elif'inki kabul, Burak'ınki **KARANTİNA · MÜKERRER DOZ**.
5. `?profil=panel` sekmesinde **sevgi** ile girin: telemetri şeridinde KARANTİNA: 1. *İnceleme kuyruğu*nda iki kayıt yan yana; karar seçip mühürleyerek kapatın.
6. Telefonda bir dozu kontrol ekranına kadar getirin. Panelde **murat** ile aynı order'ın dozunu değiştirip yayınlayın → telefon 3 sn içinde **ORDER DEĞİŞTİ**.
7. Demo saatleri kaydıysa sevgi ile **Demo sıfırla**: dozlar şimdiki saate göre yeniden planlanır.

## Sınırlar / bilinçli basitleştirmeler

- Order'ı hekim panelden yalnız değiştirir/iptal eder; yeni order yazma ve ilaç-ilaç etkileşimi kapsam dışıdır.
- Alerji kontrolü etken madde adı eşleşmesidir; çapraz duyarlılık (ör. penisilin → sefalosporin) yoktur.
- Doz kontrolü order dozu ile kutu kuvvetini karşılaştırır; kiloya göre doz ve infüzyon hızı yoktur.
- Onay QR anahtarı oturumla tarayıcıya gelir ve yerel depoda durur; gerçek kurulumda anahtar MDM ile yönetilen cihazda, donanım destekli depoda (WebAuthn / platform anahtarı) tutulmalıdır.
- Canlı güncelleme SignalR yerine bilinçli olarak polling'dir (telefonda 3 sn, panelde 5 sn).
- Bileklik `DKH:{protokol}` biçimli düz QR'dır; HBYS'nin gerçek bileklik standardı kurumdan kuruma değişir.
