# MiniLBYS — Laboratuvar Bilgi Yönetim Sistemi ve Cihaz Entegrasyon Simülatörü

Hastane laboratuvarındaki analizörlerin LBYS ile **gerçek cihaz protokolleri üzerinden** konuşmasını,
sonuçların otomatik değerlendirilip onaylanmasını ve panik değer yönetimini uçtan uca gösteren bir proje.

> **Simülasyon.** Hastalar ve sonuçlar sentetiktir; cihazlar yerel sanal analizörlerdir.
> Referans ve panik aralıkları temsilidir, klinik karar için kullanılamaz.

## Ekran görüntüleri

**Numune detayı**: panik potasyum, delta kontrolü aşılan glukoz, otomatik onaydan geçen testler ve zorunlu panik bildirimi formu

![Numune detayı](docs/numune-detay.png)

**Cihaz monitörü**: sanal analizörlerle ASTM hattındaki ham çerçeveler (`<STX>`, `<ACK>`, sağlama toplamı) ve arıza enjeksiyonu

![Cihaz monitörü](docs/cihazlar.png)

**Raporlar**: otomatik onay oranı, onaydan düşme nedenleri ve test bazında medyan/P90 TAT

![Raporlar](docs/raporlar.png)

## Ne gösteriyor?

| Konu | Uygulama |
|---|---|
| **ASTM E1381 (LIS1-A)** alt katman | ENQ/ACK/NAK/EOT el sıkışması, `STX FN metin ETB/ETX C1C2 CR LF` çerçeveleri, mod-256 sağlama toplamı, 240 karakterlik bölme, 1–7/0 çerçeve numarası, 6 deneme, 15/30 sn zaman aşımı |
| **ASTM E1394 (LIS2-A2)** kayıtları | H, P, O, R, C, Q, L kayıtları; `\| \ ^ &` ayırıcıları ve `&F& &S& &R& &E&` kaçışları |
| **Host query** | Cihaz barkodu okur, LBYS'ye "bu tüpte hangi testler var?" diye sorar (Q kaydı), LBYS sipariş (O kaydı) döner |
| **HL7 v2.5 ORU^R01 / MLLP** | `VT … FS CR` çerçeveleme; ACK kodları: AA (kabul), AE (hata, cihaz tekrar göndermez), AR (red, cihaz tekrar dener) |
| **Test eşleştirme ve birim dönüşümü** | Cihaz test kodu → LOINC; örnek: HGB cihazdan g/L gelir, ×0,1 ile g/dL'ye çevrilir |
| **Otomatik onay (CLSI AUTO10 tarzı)** | OO1 sayısal değil · OO2 panik · OO3 referans dışı · OO4 delta aşıldı · OO5 cihaz uyarısı (hemoliz vb.) · OO6 test otomatik onaya kapalı |
| **Delta kontrol** | Hastanın son 30 gündeki onaylı sonucuyla karşılaştırma. Eski ve yeni değer ikisi de referans içindeyse uyarı verilmez |
| **İki aşamalı onay** | Teknisyen (teknik) → uzman (tıbbi). Eksik adım varsa API 409 döner ve neyin eksik olduğunu listeler |
| **Panik değer bildirimi** | Uzman onayı için zorunlu. Bildirilen kişi ve geri okuma (read-back) olmadan kayıt alınmaz (Sağlıkta Kalite Standartları) |
| **Dayanıklılık** | Arıza enjeksiyonu: bozuk çerçeve (LBYS NAK döner, cihaz yeniden gönderir) ve bağlantı kopması (yarım mesaj kaydedilmez, cihaz yeniden dener) |
| **Raporlama (SQL)** | `rapor.sp_TatRaporu` (PERCENTILE_CONT ile medyan ve P90 TAT), `rapor.sp_LaboratuvarOzeti` (3 sonuç kümesi, STRING_SPLIT ile kural dağılımı), `rapor.vw_SonucSureleri` |
| **Veri bütünlüğü** | Barkod için SQL sequence; numunede rowversion (eşzamanlı onay çakışması 409); tetkik başına tek aktif sonuç için filtreli unique index |

## Mimari

```
┌────────────────────┐   TCP 7001 (ASTM)    ┌──────────────────────┐      ┌────────────────┐
│ MiniLBYS.Simulator │ ───────────────────▶ │                      │      │                │
│  BIOKIM-1 (ASTM)   │   TCP 7002 (MLLP)    │   MiniLBYS.Api       │ ───▶ │ SQL Server     │
│  HEMATO-1 (HL7)    │ ───────────────────▶ │  cihaz dinleyicileri │      │ (lbys, rapor,  │
│  HTTP :5301 /sim   │                      │  REST + JWT :5300    │      │  guvenlik)     │
└────────▲───────────┘                      └──────────▲───────────┘      └────────────────┘
         │ numune yükle / arıza ver                    │ /api
         └──────────────── React (Vite :5174) ─────────┘
```

- `src/MiniLBYS.Protokol`: ASTM ve HL7 kütüphanesi. Bağımsızdır; Stream üzerinde çalışır, soket gerektirmez.
- `src/MiniLBYS.Simulator`: sanal analizörler (BackgroundService). LBYS'ye istemci olarak bağlanır, kopunca yeniden bağlanır.
- `src/MiniLBYS.Api`: .NET 10 minimal API, EF Core 10, Dapper (raporlar), JWT.
- `web`: React 19 + TypeScript + Vite.
- `tests/MiniLBYS.Tests`: 46 xUnit testi. Çerçeve ve sağlama toplamı, NAK sonrası yeniden gönderim, HL7 kaçışları, değerlendirme kuralları, gerçek simülatör ile sahte host, rol yetkileri.

## Roller

Demo şifresi hepsi için `Demo.2026!`.

| Kullanıcı | Rol | Yetkiler |
|---|---|---|
| `kabul` | Numune kabul | Hasta arama, numune kabul ve barkod, numune reddi |
| `teknisyen` | Laboratuvar teknisyeni | Cihaz monitörü, teknik onay, tekrar çalışma, panik bildirimi |
| `uzman` | Laboratuvar uzmanı | Hepsi + uzman (son) onayı ve TAT raporları |

## Çalıştırma

Gereksinimler: .NET 10 SDK, Node 20+, SQL Server. Varsayılan bağlantı `.\SQLEXPRESS01` ve Windows kimlik doğrulaması kullanır;
başka bir sunucu için `ConnectionStrings__Lbys` ortam değişkenini verin. Veritabanı ilk açılışta migration ile kurulur
ve örnek veri yüklenir: 40 hasta ve 10 günlük geçmiş.

```powershell
dotnet build MiniLBYS.sln
```

```powershell
cd src/MiniLBYS.Api; $env:ASPNETCORE_ENVIRONMENT='Development'; dotnet run --urls http://localhost:5300
```

```powershell
cd src/MiniLBYS.Simulator; dotnet run --urls http://localhost:5301
```

```powershell
cd web; npm ci; npm run dev
```

Tarayıcıda http://localhost:5174 adresini açın.

Testler:

```powershell
dotnet test MiniLBYS.sln
```

## Demo senaryosu (5 dakika)

1. `uzman` ile girin. **Numune Kabul** → hasta "Kaya" → "Rutin biyokimya" ve "Tam kan sayımı" → öncelik Acil → *Kabul et*.
   İki tüp ve iki barkod çıkar: serum ve EDTA.
2. Serum tüpünde senaryo olarak **Panik değer**i seçip *Cihaza yükle*yin, EDTA tüpünü *Rastgele* ile yükleyin.
3. **Cihaz Monitörü** → hat izlemede `<ENQ> <ACK> <STX>1H|\^&…<ETX>xx` çerçevelerini, host query'yi ve HL7 `MSA|AA` ACK'ini görün.
   Test eşleştirmesinde HGB çarpanı 0,1'dir.
4. **İş Listesi** → numune → panik GLU, OO2/OO4 engelleri; diğer testler "Geçti" (otomatik onay).
5. *Uzman onayı*na hemen basın: 409 döner ve eksikleri listeler. Ardından *Teknik onay* verin, panik formunu geri okumayla doldurun ve *Uzman onayı*na basın: numune onaylanır.
6. **Arıza enjeksiyonu**nda çerçeve bozma oranını %30 yapıp yeni numune yükleyin; hatta `<NAK>` ve yeniden gönderimleri görün.
7. **Raporlar** → medyan/P90 TAT, hedef içinde yüzdesi, otomatik onay oranı, kural dağılımı.

## Sınırlar

- Gerçek cihazların üreticiye özel uzantıları (QC kayıtları, kalibrasyon, rerun bayrakları) modellenmedi.
- Seri port (RS-232) yerine TCP kullanılır; ASTM alt katmanı aynıdır.
- HBYS bağlantısı (istem alma, sonuç gönderme) bu projede yoktur. MiniHBYS ile birleştirilebilir.
