# MiniEpikriz: kaynağa bağlı epikriz taslağı

Taburcu sırasında epikriz yazmak hekimin en çok zaman alan işlerinden biridir. Bilgi dosyanın her yerine dağılmıştır: tanılar, laboratuvar sonuçları, vizit notları, orderlar, konsültasyonlar. Kopyala-yapıştırla yazılan epikrizde yanlış sayı, unutulan ilaç ya da dosyada olmayan bir cümle kolayca kalır.

MiniEpikriz bu işi üç adımda ele alır:

1. **Taslak:** Yatış dosyasından bölüm bölüm bir epikriz taslağı üretilir. **Her cümle, dayandığı kayıtlara bağlıdır** (`lab:55`, `order:12`, `not:7` gibi).
2. **Doğrulama:** Kural tabanlı bir doğrulayıcı taslağı dosyayla karşılaştırır. Kaynaksız cümleleri, dosyada olmayan sayıları, atlanan tanı ve anormal sonuçları, taburcu ilacındaki eksikleri bulur.
3. **Onay:** Hekim düzenler ve onaylar. Hata seviyesinde bulgu varsa onay verilemez. Onaylanan sürüm kilitlenir ve her sürüm saklanır.

Taslağı iki üretici yazabilir. **Kural üreticisi** deterministiktir: aynı dosyadan her zaman aynı metni üretir ve API anahtarı gerektirmez. **Claude üreticisi** isteğe bağlıdır ve daha akıcı metin yazar. İkisinin çıktısı aynı doğrulayıcıdan geçer.

## Ekran görüntüleri

**Epikriz**: seçili cümlenin kaynak laboratuvar kayıtları sağda vurgulanıyor; hekim eklemesi turuncu çizgiyle işaretli

![Epikriz](docs/epikriz.png)

**Doğrulama**: kesin tanısı olmayan yatışta onay düğmesi kilitli

![Doğrulama](docs/dogrulama.png)

**Kalite raporları**: servislere göre epikriz durumu, doğrulama bulguları ve hekim düzenleme yükü

![Kalite raporları](docs/raporlar.png)

## Teknoloji

| Katman | Kullanılan |
|---|---|
| API | .NET 10 Minimal API, EF Core 10 (SQL Server), saklı yordamlar için Dapper, JWT ve rol/servis bazlı yetki |
| Veritabanı | SQL Server Express. `klinik`, `epikriz`, `guvenlik` ve `rapor` şemaları |
| Üretici | Şablon tabanlı kural üreticisi; isteğe bağlı Claude (Anthropic C# SDK, yapılandırılmış JSON çıktısı) |
| Arayüz | React 19, TypeScript, Vite |
| Test | xUnit + WebApplicationFactory (35 test) |

## Çalıştırma

Ön koşullar: .NET 10 SDK, Node 20+, ve `.\SQLEXPRESS01` örneği. Bağlantı dizesi `src/MiniEpikriz.Api/appsettings.json` dosyasında.

API ilk açılışta migration'ları uygular ve sentetik veriyi üretir. Önce API'yi başlatın:

```powershell
cd src/MiniEpikriz.Api; dotnet run --urls http://localhost:5700
```

Sonra arayüzü başlatın. Vite 5178 portunda açılır ve istekleri 5700'e yönlendirir:

```powershell
cd web; npm install; npm run dev
```

Testleri çalıştırmak için:

```powershell
dotnet test MiniEpikriz.sln
```

Testler Claude'u kapalı tutar ve hiçbir API çağrısı yapmaz.

### Claude üreticisini açmak (isteğe bağlı)

Claude üreticisi, API sürecinde kimlik bilgisi bulununca kendiliğinden açılır. Kimlik bilgisi yoksa arayüzdeki "Claude ile üret" düğmesi pasif kalır ve kural üreticisi tek başına çalışır.

Kendi makinenizde en kolay yol, Claude Console hesabınızla tarayıcıdan giriş yapmaktır. Bunun için API anahtarı oluşturmanız gerekmez:

```powershell
ant auth login
```

Alternatif olarak API sürecini başlatmadan önce `ANTHROPIC_API_KEY` ortam değişkenini tanımlayabilirsiniz.

> Claude Code kullanıyorsanız ve Claude Code kendi `/login` oturumunun süresinin dolmak üzere olduğunu ya da dolduğunu söylüyorsa, devam etmeden önce `/login` çalıştırın. Aksi halde Claude Code sormadan bu Console girişine geçebilir; o durumda konuşma o ana kadarki haliyle Console organizasyonuna gönderilir ve oradan faturalanır.

`appsettings.json` içindeki `Claude` bölümü:

| Ayar | Varsayılan | Anlamı |
|---|---|---|
| `Etkin` | boş | Boşsa kimlik bilgisi varlığına bakılır. `false` Claude'u her durumda kapatır. |
| `Model` | `claude-opus-5-5` | Kullanılan model. |
| `MaxTokens` | `16000` | Yanıt üst sınırı. |

İstekte sunucu taraflı yedek model (server-side fallback) açıktır. Model geçici olarak aşırı yüklüyse istek başka bir modelle sonuçlanır. Model yanıtı reddederse (`CLAUDE_RED`), yanıt kesilirse (`CLAUDE_KESIK`) ya da JSON bozuk gelirse (`CLAUDE_BICIM`) API anlamlı bir hata döner ve kural taslağı korunur.

**Gizlilik:** Claude'a hasta adı, TC kimlik ya da protokol numarası gönderilmez. Yalnızca yaş, cinsiyet, servis ve anahtarlı klinik olgular gider (örneğin `lab:55: 26.11 Potasyum 3,36 mmol/L (ref 3,5–5,1; düşük)`). Gerçek bir hastanede bunun da kurumun veri işleme kurallarına, KVKK'ya ve sözleşmeye uygun olması gerekir. Bu proje yalnızca sentetik veriyle çalışır.

## Demo hesapları

Tüm hesapların şifresi `Demo.2026!`.

| Kullanıcı | Rol | Ne yapabilir |
|---|---|---|
| `dr.selin` (Dahiliye), `dr.murat` (Kardiyoloji), `dr.ayse` (Göğüs) | Hekim | Kendi servisinin yatışlarını görür. Taslak üretir, düzenler, **onaylar** ve onayı gerekçeyle geri alır. Kendi servisinin raporlarını görür. |
| `asistan.emre`, `asistan.ceren`, `asistan.deniz` | Asistan | Kendi servisinde taslak üretir ve düzenler. **Onaylayamaz.** |
| `kalite` | Yönetici | Tüm servisleri **salt okur** ve kalite raporlarını görür. |

## Epikriz bölümleri

| Kod | Bölüm | Kaynağı |
|---|---|---|
| `YATIS` | Yatış nedeni | Yatış kaydı, ön tanı, ilk muayene notu |
| `OYKU` | Öykü ve başvuru bulguları | Muayene notu, ilk vital bulgular |
| `TANI` | Tanılar | Kesin ve ek tanılar (ICD-10) |
| `LAB` | Laboratuvar | Anormal testlerin ilk, en uç ve son değeri ile eğilimi. Normal testler tek cümlede özetlenir. Anormal sonuç yoksa bu bölüm isteğe bağlıdır. |
| `SEYIR` | Klinik seyir | Order başlama ve kesilme tarihleri, ateşin düştüğü gün, konsültasyon ve işlemler, son vizit ve son vital bulgular |
| `ILAC` | Taburcu ilaçları | "Taburcuda devam" işaretli orderlar |
| `ONERI` | Öneriler | Son notun "Öneri:" kısmı |

Eğilim ifadesi ("geriledi", "yükseldi", "belirgin değişmedi") değişimin **referans aralığının genişliğine** oranıyla belirlenir. Bu, pH (7,35–7,45) gibi dar aralıklı testlerde 7,15 → 7,38 değişiminin "belirgin değişmedi" diye yazılmasını önler.

## Doğrulama kuralları

| Kod | Seviye | Kural |
|---|---|---|
| `EKSIK_BOLUM` | Hata (YATIS, TANI) / Uyarı | Zorunlu bölüm boş. |
| `GECERSIZ_KAYNAK` | Hata | Cümle bu yatışa ait olmayan ya da var olmayan bir kayda bağlanmış. |
| `KAYNAKSIZ_CUMLE` | Hata (makine) / Uyarı (hekim) | Cümle hiçbir kayda bağlı değil. Hekimin kendi yazdığı cümle uyarı alır; makinenin yazdığı kaynaksız cümle onayı engeller. |
| `SAYI_DESTEKSIZ` | Hata (makine) / Uyarı (hekim) | Cümledeki bir sayı, bağlı kaynakların hiçbirinde yok. Tarih ve saatler bu denetimin dışındadır. |
| `KESIN_TANI_YOK` | Hata | Yatışta kesin tanı girilmemiş. Epikriz ön tanıyla kapatılamaz. |
| `TANI_ATLANMIS` | Uyarı | Dosyadaki bir kesin ya da ek tanı epikrizde geçmiyor. |
| `ANORMAL_LAB_ATLANMIS` | Uyarı | Son ölçümü anormal olan bir test laboratuvar bölümünde yok. |
| `ILAC_EKSIK` | Hata | Taburcuda devam eden bir ilaç, ilaç bölümünde yok. |
| `ILAC_KESILMIS` | Hata | İlaç bölümünde, yatışta kesilmiş bir ilaç var. |
| `ICD_ONERI` | Bilgi | Notlarda geçen bir anahtar kelime, dosyada kodlanmamış bir tanıya işaret ediyor (örneğin hipokalemi → E87.6). |
| `TABURCU_OLMADI` | Hata | Hasta henüz taburcu edilmedi. |

Aynı doğrulayıcı hem kural hem Claude taslağına uygulanır. Böylece modelin uydurduğu bir sayı ya da kaynaksız bir cümle onaydan önce yakalanır.

## Sürüm, onay ve kilit

- Her üretim ve her düzenleme yeni bir **sürüm** oluşturur. Sürümde üreticisi, yazan kişi, zaman, içeriğin SHA-256 özeti, bulgu sayıları ve kural taslağından **sapma oranı** saklanır. Sapma oranı, eklenen ve silinen cümle sayısının toplam cümleye oranıdır.
- Düzenlemede metni değişmeyen cümleler önceki yazarını ve kaynaklarını korur. Değişen ya da yeni cümleler "Hekim" olarak işaretlenir. Hekim, dosya panelinde bir kayda tıklayarak seçili cümleye kaynak bağlayabilir.
- Kaydetme iyimser eşzamanlılıkla yapılır. Başka biri arada yeni sürüm kaydettiyse istek reddedilir (`ESZAMANLI`). Hiçbir şey değişmediyse yeni sürüm oluşmaz (`DEGISIKLIK_YOK`).
- Onay anında bulgular sunucuda yeniden hesaplanır. Hata varsa onay reddedilir (`ONAY_ENGELI`) ve hatalar listelenir. Onaylı epikriz yeniden üretilemez ve düzenlenemez (`ONAYLI`).
- Onay yalnızca hekim tarafından, en az 10 karakterlik gerekçeyle geri alınabilir. Geri alma yeni bir taslak sürüm açar ve gerekçe sürüm notuna yazılır.
- Yazdırılan çıktının altında sürüm numarası, onaylayan ve içerik özeti bulunur.

## SQL raporları (`rapor` şeması)

| Nesne | Ne yapar |
|---|---|
| `vw_EpikrizDurum` | Taburcu yatışları aktif sürüm, onay durumu ve taburcudan onaya geçen süreyle birleştirir. Zamanlar `AT TIME ZONE` ile Türkiye saatine çevrilir. |
| `sp_EpikrizOzeti` | Servis başına onaylı, taslak ve epikrizi olmayan taburcu sayısını, medyan onay süresini (`PERCENTILE_CONT`) ve düzeltmesiz onay oranını verir. |
| `sp_BulguDagilimi` | Aktif sürümlerdeki bulguları koda ve seviyeye göre sayar, payını pencere fonksiyonuyla hesaplar. |
| `sp_DuzenlemeYuku` | Onaylayan hekim başına onay sayısını, düzeltilen epikriz sayısını, ortalama ve en yüksek sapmayı ve ortalama sürüm sayısını verir. |

Servis kısıtı rapor yordamlarına da parametre olarak geçer. Hekim yalnızca kendi servisinin rakamlarını görür.

## Sentetik veri

Veri 3 servisten oluşur: Dahiliye, Kardiyoloji ve Göğüs Hastalıkları. 11 klinik senaryodan (pnömoni, KOAH alevlenmesi, pulmoner emboli, diyabetik ketoasidoz, piyelonefrit, akut böbrek hasarı, GİS kanama, kalp yetmezliği, NSTEMI, atriyal fibrilasyon, nedeni belirsiz ateş) yaklaşık 39 yatış üretilir. Değerler her yatışta küçük oynamalarla değişir.

Epikriz geçmişi gerçek iş akışıyla oluşturulur:

- Bir kısmı kural taslağından değiştirilmeden onaylanmıştır.
- Bir kısmında hekim kaynaksız bir cümle eklemiş ve öyle onaylamıştır.
- Birinde hekim yanlış bir sayı yazmış, taslak beklemektedir.
- "Nedeni belirsiz ateş" yatışlarında yalnızca ön tanı vardır; bunlar `KESIN_TANI_YOK` nedeniyle onaylanamaz.
- Bir kısmı henüz yatmaktadır ya da epikrizi hiç yazılmamıştır.

## Demo senaryosu

1. `asistan.emre` ile girin. Dahiliye'de epikrizi olmayan bir yatışı açın ve "Kural ile üret" deyin. Bir cümleye tıklayınca sağdaki yatış dosyasında kaynak kayıtları vurgulanır. "Onayla" düğmesinin pasif olduğunu görün.
2. `dr.selin` ile girin. Diyabetik ketoasidoz yatışını açın. "Düzenle" deyin, öneri bölümüne bir cümle ekleyin ve içine dosyadakinden farklı bir potasyum değeri yazın. Kaydedin: cümle `KAYNAKSIZ_CUMLE` ve `SAYI_DESTEKSIZ` uyarısı alır. Cümleyi seçip dosya panelinden ilgili potasyum sonucuna tıklayarak kaynak bağlayın.
3. "Önceki sürümle karşılaştır" seçeneğiyle eklenen ve silinen cümleleri görün. "Onayla ve kilitle" deyin. Onaydan sonra "Onayı geri al" ancak gerekçeyle mümkündür.
4. Nedeni belirsiz ateş yatışında onay düğmesi `KESIN_TANI_YOK` hatası nedeniyle çalışmaz.
5. `kalite` ile Kalite raporları sayfasını açın. Servislere göre tamamlanma oranını, medyan onay süresini, bulgu dağılımını ve hekim düzenleme yükünü inceleyin.
6. API anahtarı tanımlıysa bir yatışta "Claude ile üret" deyin. Claude taslağı da aynı doğrulamadan geçer; cümleler "Claude" etiketiyle işaretlenir.

## Sınırlar

- Veri sentetiktir. Epikriz bölümleri ve kurallar kurumdan kuruma değişir. Sağlık Bakanlığı e-Nabız epikriz paketi (HL7 CDA) ve SKRS kodlarıyla entegrasyon yoktur.
- `ICD_ONERI` basit anahtar kelime eşleşmesidir. Olumsuzlamayı ("hipokalemi yok") ve bağlamı anlamaz; bu yüzden yalnızca bilgi seviyesindedir.
- Sayı denetimi, sayının kaynakta geçip geçmediğine bakar. Sayının doğru kayda ya da doğru teste ait olduğunu anlamaz; birim dönüşümü (mg/dL ↔ mmol/L) yapmaz.
- Kural üreticisinin Türkçesi şablon tabanlıdır ve tekrarlı okunabilir. Claude metni daha akıcıdır ama yine hekim kontrolü gerektirir.
- Hekim onayı elektronik imza (e-imza, zaman damgası) değildir. İçerik özeti yalnızca bütünlüğü gösterir.
