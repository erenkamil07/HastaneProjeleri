# Hastane Yazılımı Projeleri

Türkiye sağlık BT ekosistemindeki (HBYS, MEDULA, e-Nabız, SUT, İTS, laboratuvar cihaz protokolleri) gerçek problemleri ele alan altı mini proje. Her proje uçtan uca çalışır: veritabanı, API, arayüz, testler, örnek veri ve 5 dakikalık bir demo senaryosu içerir.

> **Hepsi simülasyondur.** Hasta verileri sentetiktir. MEDULA, e-Nabız ve İTS bağlantıları yerel sahte (mock) servislerdir; gerçek SGK veya Sağlık Bakanlığı servislerine bağlanılmaz. Kodlar, fiyatlar ve referans aralıkları temsilidir.

## Projeler

| Proje | Çözdüğü problem | Öne çıkanlar | Test |
|---|---|---|---|
| [**MiniHBYS**](MiniHBYS) | SGK fatura kesintilerini fatura kesilmeden yakalamak | Hasta kabul → MEDULA provizyonu → muayene (ICD-10, SUT, LOINC) → ön fatura kural motoru → e-Nabız paket kuyruğu. SOAP/WCF mock servisler, outbox + yeniden deneme, hash zincirli denetim logu, Docker Compose | 71 |
| [**MiniLBYS**](MiniLBYS) | Laboratuvar cihazlarının LBYS ile konuşması ve sonuçların güvenle onaylanması | ASTM E1381/E1394 ve HL7 v2.5 (MLLP) protokolleri, sanal analizör simülatörü, otomatik onay (CLSI AUTO10 tarzı), delta kontrol, panik değer bildirimi ve geri okuma | 46 |
| [**MiniStok**](MiniStok) | Miadı dolan ilacı imhaya gitmeden önce yakalamak | İTS karekod (GS1 DataMatrix) ayrıştırıcı, FEFO çıkış, tüketim hızına göre SKT riski (₺), depolar arası transfer önerici | 40 |
| [**MiniRandevu**](MiniRandevu) | Poliklinikte gelmeyen hastaların boşa harcadığı slotlar | Sıfırdan yazılmış lojistik regresyon (IRLS), AUC/Brier/kalibrasyon, kontrollü ek randevu optimizasyonu. Etik çerçeve: model yalnızca destek ekler, kimsenin randevusunu kısıtlamaz | 46 |
| [**MiniNobet**](MiniNobet) | Elle hazırlanan, kural kaçıran ve adaletsiz bulunan nöbet listeleri | Kısıt tabanlı çözücü (açgözlü + benzetimli tavlama), bağımsız kural denetçisi, puanla ölçülen ve aylar arasında devreden adalet bakiyesi, devir/takas akışı | 39 |
| [**MiniEpikriz**](MiniEpikriz) | Taburcu epikrizinde yanlış sayı, unutulan ilaç, dosyada olmayan cümle | Her cümlesi kaynak kayda bağlı taslak, kural tabanlı doğrulayıcı, sürüm/onay/kilit akışı, isteğe bağlı Claude üreticisi (aynı doğrulamadan geçer) | 35 |

Toplam **277 otomatik test**. Testler veritabanı gerektirmez.

## Ekran görüntüleri

| | |
|---|---|
| **MiniHBYS:** fatura ön denetimi, kural bazında kesinti riski<br>[![MiniHBYS fatura ön denetimi](MiniHBYS/docs/fatura.png)](MiniHBYS) | **MiniLBYS:** panik değer, delta kontrol ve otomatik onay<br>[![MiniLBYS numune detayı](MiniLBYS/docs/numune-detay.png)](MiniLBYS) |
| **MiniStok:** tüketim hızına göre SKT riski ve transfer önerisi<br>[![MiniStok SKT risk paneli](MiniStok/docs/risk.png)](MiniStok) | **MiniRandevu:** randevu başına gelmeme olasılığı ve gerekçeleri<br>[![MiniRandevu günlük liste](MiniRandevu/docs/gunluk.png)](MiniRandevu) |
| **MiniNobet:** sert kural ihlali olmayan, puanla dengelenmiş çizelge<br>[![MiniNobet nöbet çizelgesi](MiniNobet/docs/cizelge.png)](MiniNobet) | **MiniEpikriz:** cümlenin kaynak kayıtları vurgulanıyor<br>[![MiniEpikriz epikriz ekranı](MiniEpikriz/docs/epikriz.png)](MiniEpikriz) |

Her projenin README'sinde daha fazla ekran görüntüsü var.

## Ortak teknoloji

| Katman | Kullanılan |
|---|---|
| API | .NET 10 (ASP.NET Core Minimal API), EF Core 10, saklı yordamlar için Dapper |
| Veritabanı | SQL Server: şemalara ayrılmış tablolar, CHECK kısıtları, filtrelenmiş benzersiz indeksler, rowversion ile iyimser eşzamanlılık; `rapor` şemasında view ve saklı yordamlar (pencere fonksiyonları, `PERCENTILE_CONT`) |
| Güvenlik | JWT, rol ve birim/servis bazlı yetki; varsayılan olarak her uç giriş ister |
| Arayüz | React 19, TypeScript, Vite; grafikler kütüphanesiz, el yapımı SVG |
| Test | xUnit + `WebApplicationFactory` (uçtan uca API testleri dahil) |

Projeler harici ML, optimizasyon ya da kural motoru kütüphanesi kullanmaz; model, çözücü ve kural motorları C# ile yazıldı.

## Çalıştırma

Ön koşullar: .NET 10 SDK, Node.js 20+, SQL Server (Express yeterli; projeler `.\SQLEXPRESS01` örneğini varsayar, bağlantı dizesi her projenin `appsettings.json` dosyasında). MiniHBYS için Docker Desktop ile tüm yığın tek komutla da kurulabilir.

Her proje kendi klasöründe aynı şekilde çalışır. API ilk açılışta migration'ları uygular ve sentetik veriyi üretir:

```powershell
cd MiniNobet/src/MiniNobet.Api; dotnet run
```

```powershell
cd MiniNobet/web; npm install; npm run dev
```

Testler için proje klasöründe:

```powershell
dotnet test
```

Portlar, demo hesapları (şifre hepsinde `Demo.2026!`) ve demo senaryoları her projenin kendi README'sinde.

## Notlar

- Depodaki JWT anahtarları ve MiniHBYS'nin Docker SQL şifresi yalnızca yerel geliştirme içindir. Gerçek bir kurulumda ortam değişkeni ya da gizli kasa ile verilmelidir.
- Mevzuat, SUT kuralları, nöbet yönergeleri ve epikriz bölümleri kurumdan kuruma değişir. Her projenin README'sinde "Sınırlar" bölümü bilinçli basitleştirmeleri listeler.
