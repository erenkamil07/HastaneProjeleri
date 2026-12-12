# MiniRandevu: poliklinik randevularında gelmeme (no-show) riski

Bu proje her randevu için hastanın gelmeme olasılığını tahmin eder. Sekreter bu tahmini şu işlerde kullanır:

- en riskli hastaları önce aramak,
- düşük riskli bir slot önermek,
- gerektiğinde kontrollü ek randevu (overbooking) vermek.

Bu proje harici bir ML kütüphanesi kullanmaz. Lojistik regresyon, değerlendirme metrikleri ve ek randevu optimizasyonu C# ile sıfırdan yazıldı ve birim testleri var.

> **Etik çerçeve:** Model **yalnızca destek** ekler: hatırlatma SMS'i, telefonla arama, ek slot. Hiçbir hastanın randevusu riskinden dolayı kısıtlanmaz, geciktirilmez ya da reddedilmez.
> **Cinsiyet bilerek modelde yok.** Raporlarda grup bazında kalibrasyon (yaş, mesafe, cinsiyet, poliklinik) ayrıca denetlenir.

## Ekran görüntüleri

**Günlük liste**: her randevu için gelmeme olasılığı ve modelin gerekçeleri

![Günlük liste](docs/gunluk.png)

**Model**: sürümler, zaman bazlı test AUC ve Brier, ROC eğrisi ve kalibrasyon

![Model](docs/model.png)

## Teknoloji

| Katman | Kullanılan |
|---|---|
| API | .NET 10 Minimal API, EF Core 10 (SQL Server), saklı yordamlar için Dapper, JWT ve rol/poliklinik bazlı yetki |
| Veritabanı | SQL Server Express. `randevu`, `guvenlik` ve `rapor` şemaları; filtrelenmiş benzersiz indeks, CHECK kısıtları, rowversion |
| Model | L2 cezalı lojistik regresyon (Newton/IRLS + Cholesky). Ayrıca AUC, Brier, log-loss, ROC, kalibrasyon ve lift hesapları |
| Arayüz | React 19, TypeScript, Vite. Grafik kütüphanesi yok, grafikler el yapımı SVG |
| Test | xUnit + WebApplicationFactory (46 test) |

## Çalıştırma

Ön koşullar: .NET 10 SDK, Node 20+, ve `.\SQLEXPRESS01` örneği. Bağlantı dizesini `src/MiniRandevu.Api/appsettings.json` dosyasından değiştirebilirsiniz.

API ilk açılışta migration'ları uygular ve sentetik veriyi üretir (yaklaşık 12 sn). Önce API'yi başlatın:

```powershell
cd src/MiniRandevu.Api; dotnet run --urls http://localhost:5500
```

Sonra arayüzü başlatın. Vite 5176 portunda açılır ve istekleri 5500'e yönlendirir:

```powershell
cd web; npm install; npm run dev
```

Testleri çalıştırmak için:

```powershell
dotnet test MiniRandevu.sln
```

Tüm demo hesaplarının şifresi `Demo.2026!`.

| Kullanıcı | Rol | Görebildiği |
|---|---|---|
| `sekreter.dahiliye` | Sekreter | Yalnızca Dahiliye: günlük liste, hatırlatma, randevu verme |
| `sekreter.psikiyatri` | Sekreter | Yalnızca Psikiyatri |
| `yonetici` | Yönetici | Tüm poliklinikler, model sürümleri, raporlar |

## Model

### Özellikler (20 adet, veri sızıntısı yok)

- **Geçmiş:**
  - yumuşatılmış geçmiş gelmeme oranı (önsel %15, ağırlık 4),
  - geçmiş randevu sayısı (log),
  - son randevuya gelmedi mi.
- **Randevu:**
  - bekleme günü (log),
  - pazartesi / cuma,
  - günün ilk slotu,
  - öğleden sonra,
  - ilk muayene mi,
  - kanal (telefon, kontrol; referans MHRS).
- **Hasta:**
  - yaş grubu (çocuk, genç, ileri yaş),
  - hastaneye mesafe (log).
- **Poliklinik:** KBB, Göz, Ortopedi, Psikiyatri, Dermatoloji (referans Dahiliye).

Geçmiş özellikleri `GecmisIndeksi` ile hesaplanır. Bu indeks hasta başına önek toplamları tutar. Eğitimde her randevunun geçmişi **randevunun oluşturulduğu an** itibarıyla alınır. Canlı skorlamada ise "şu an" itibarıyla alınır. Böylece model, eğitimde gelecekteki bir gelmemeyi göremez.

### Doğrulama

- **Zaman bazlı ayrım:** Verinin son %20'si test dönemidir. Rastgele ayrım geleceği sızdırırdı.
- **Kıyas:** Model, yalnızca geçmiş gelmeme oranına bakan basit kuralla karşılaştırılır. Ek özelliklerin bir şey kattığı böyle gösterilir.
- **Yayınlanan model:** Test metrikleri raporlandıktan sonra model tüm veriyle yeniden eğitilir.
- **Açıklama:** Her tahmin "ortalama hastaya göre" katkılarla açıklanır (katkı = w·z). Arayüzde örneğin "Geçmiş 6 randevusunun 3'üne gelmedi" gibi cümleler görünür.
- **Olasılık oranları:** Her biri anlamlı bir birimle verilir. Oran için +10 puan, log özellikler için "2 katına çıkınca", ikili özellikler için var/yok.

### Müdahale sorunu

Model yayına girince yüksek riskli hastalar aranır ve aranan hastaların bir kısmı gelir. Bu durumda etiket artık "müdahale olmasaydı ne olurdu" sorusunu yanıtlamaz. Bu yüzden:

- **Eğitim ve test etiketleri:** Hatırlatma yapılan randevular etiket olarak **kullanılmaz**. Bu randevular hastanın geçmişine ise sayılır.
- **v2'nin düşük AUC'si:** Etiketler çıkınca v2'nin test kümesi daha homojen olur (aralık kısıtlaması). Riskli hastalar arandığı için çoğu test dışında kalır. Bu yüzden v2'nin AUC'si v1'den düşük çıkar (≈0.65 ve ≈0.70). Bu fark modelin kötüleştiğini göstermez, ve arayüzde açıklanır.
- **Asıl ölçüt:** Üretimde müdahalesiz randevulardaki kalibrasyondur (Raporlar → model izleme).

### Risk politikası

| Bant | Eşik | Öneri |
|---|---|---|
| Düşük | < %15 | — |
| Orta | %15–30 | SMS ile onay iste |
| Yüksek | %30–50 | Telefonla ara |
| Çok yüksek | ≥ %50 | Ara + ek randevu düşün |

### Ek randevu (overbooking)

Her slot için o günün planlı hastalarının gelme olasılıkları alınır. Gelecek hasta sayısının dağılımı **Poisson-binom** olarak dinamik programlamayla hesaplanır.

- **Maliyet:** boş slot × 1 + kapasite üstü hasta × 2. Taşmanın maliyeti daha yüksek tutulur, çünkü hekimin fazla mesaisi ve hastanın beklemesi daha kötüdür.
- **Optimizasyon:** k = 0…6 ek randevu için beklenen maliyet hesaplanır. Ek randevu alan hastanın gelme olasılığı 0.9 kabul edilir.
- **Çıktı:** Öneri gerekçesiyle gösterilir: zaten boş slot sayısı, beklenen gelmeme sayısı, beklenen kapasite üstü.

## Kurallar (API hata kodları)

- **Randevu verme:**
  - `GECERSIZ_SLOT`, `GECMIS_SLOT`: geçersiz ya da geçmiş slot.
  - `SLOT_DOLU`: slot dolu. Filtrelenmiş benzersiz indeks `UX_Randevu_Slot` ile de korunur.
  - `MUKERRER_RANDEVU`: aynı hastaya aynı gün aynı poliklinikte ikinci randevu.
  - `SLOT_BOS`, `EK_DOLU`, `EK_SINIRI`: ek randevu kuralları. Ek randevu yalnızca dolu slota verilir, aynı slota bir ek ve günde sınırlı ek olabilir.
- **Durum değiştirme:**
  - `ERKEN`: randevu saati gelmeden "geldi/gelmedi" girilemez.
  - `DURUM_KAPALI`: sonuçlanmış randevu değiştirilemez.
  - `NEDEN_GEREKLI`: iptal için neden gerekir.
  - `ESZAMANLI`: rowversion ile eşzamanlılık denetimi.
- **Hatırlatma:** Hasta hatırlatmada "iptal" derse randevu iptal edilir ve slot başka hastaya açılır.

## SQL raporları (`rapor` şeması)

| Nesne | Ne yapar |
|---|---|
| `vw_RandevuDetay` | Randevu + hasta + poliklinik + bant + müdahale bilgisi |
| `sp_GelmemeKirilim` | Tek sorguda poliklinik, bekleme, gün, saat, yaş ve kanal kırılımları (`GROUPING SETS`) |
| `sp_ModelIzleme` | Haftalık tahmin ve gerçekleşen değerleri, tümü ve müdahalesiz alt küme için |
| `sp_GrupKalibrasyon` | Grup bazında tahmin ve gerçek karşılaştırması (adalet denetimi), yalnızca müdahalesiz randevularda |
| `sp_MudahaleEtkisi` | Risk bandı × hatırlatma sonucu; beklenen, gerçek ve "önlenen" gelmeme (gözlemsel) |
| `sp_KayipKapasite` | Aylık kayıp hekim-saat, ek randevuyla geri kazanılan, erken iptal |

## Sentetik veri

Seed şunları üretir: 6 poliklinik, 4000 hasta, 150 günlük geçmiş (~24.600 randevu) ve önümüzdeki 16 günün planlı randevuları.

- **Gelmeme mekanizması:** Gerçek gelmeme, gizli bir "hasta eğilimi" ile bilinen etkenlerin (bekleme, gün, saat, mesafe, yaş, poliklinik) birleşiminden çıkar. Model hasta eğilimini göremez, yalnızca geçmişten tahmin edebilir.
- **v1 sürümü:** 8 hafta önce eğitilir. O tarihten sonra politikadaki hatırlatmalar simüle edilir. Onaylayan hastada gelmeme logiti −1.3, yalnızca SMS gönderilen hastada −0.25 azalır.
- **v2 sürümü:** Düne kadarki veriyle eğitilir ve aktif sürümdür.

Seed'den sonra elde edilen örnek sonuçlar:

- Test kümesinde en riskli %20, gelmeyenlerin ~%38'ini yakalar.
- Müdahalesiz kalibrasyon: tahmin %13.1, gerçek %13.9.
- Cinsiyete göre fark 1 puanın altında.
- Son 30 günde gelmeme oranı %19.5 tabandan %10.6'ya iniyor.

## Demo senaryosu

1. **Hatırlatma (sekreter.dahiliye):** Liste riske göre sıralı gelir. Bir hastayı "aradı, onayladı" olarak işaretleyin. Bir başkasını "iptal etti" olarak işaretleyin: slot boşalır.
2. **Günlük:** Ek randevu analizinde önerilen sayıyı ve gerekçesini görün. "+ Ek randevu ver" ile ek randevu verin.
3. **Randevu Ver:** Hastayı seçin. Isı haritasında aynı hasta için slotların riski görünür: pazartesi sabahı ve uzak tarih daha riskli. "En düşük riskli slot" önerisini kullanın.
4. **Model (yonetici):** Sürümleri ve ROC, kalibrasyon ve lift sonuçlarını inceleyin. Katsayıları olasılık oranlarıyla görün. Yeni sürüm eğitin ve aktifleştirin.
5. **Raporlar:** Model izleme grafiğini, kırılımları, grup kalibrasyonunu, hatırlatma etkisini ve kayıp kapasiteyi inceleyin.

## Sınırlar

- Veri tamamen sentetiktir. Gerçek hastane verisinde etkenler ve büyüklükleri farklı olacaktır.
- Hatırlatma etkisi gözlemseldir, randomize değildir. Gerçek etkiyi ölçmek için A/B (randomize) hatırlatma gerekir.
- MHRS, SMS sağlayıcısı veya santral entegrasyonu yoktur. Bunlar arayüzde manuel kayıtla simüle edilir.
- Model basittir: lojistik regresyon, etkileşim terimi yok. Ama yorumlanabilir ve kalibre bir modeldir. Daha karmaşık bir model (gradient boosting) aynı değerlendirme altyapısıyla kıyaslanabilir.
