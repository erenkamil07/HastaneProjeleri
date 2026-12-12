using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniRandevu.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Raporlama : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE SCHEMA rapor");

            // Her satır bir randevu; tarih/saat/bekleme/yaş bantları tek yerde hesaplanır.
            // GunNo: 1900-01-01 Pazartesi olduğundan DATEDIFF % 7 → 0 = Pazartesi (DATEFIRST/dil ayarından bağımsız).
            migrationBuilder.Sql(@"
CREATE VIEW rapor.vw_RandevuDetay AS
SELECT r.Id, r.Zaman, t.Tarih, t.GunNo,
       CHOOSE(t.GunNo + 1, N'Pazartesi', N'Salı', N'Çarşamba', N'Perşembe', N'Cuma', N'Cumartesi', N'Pazar') AS GunAdi,
       DATEPART(hour, r.Zaman) AS Saat,
       CASE WHEN DATEPART(hour, r.Zaman) < 9 THEN N'08–09' WHEN DATEPART(hour, r.Zaman) < 12 THEN N'09–12'
            WHEN DATEPART(hour, r.Zaman) < 15 THEN N'13–15' ELSE N'15–17' END AS SaatBandi,
       p.Id AS PoliklinikId, p.Kod AS PoliklinikKod, p.Ad AS Poliklinik, d.Id AS DoktorId, d.AdSoyad AS Doktor, d.SlotDakika,
       r.Kanal, r.Durum, r.IlkMuayene, r.IptalNedeni,
       b.BeklemeGunu,
       CASE WHEN b.BeklemeGunu = 0 THEN 1 WHEN b.BeklemeGunu <= 3 THEN 2 WHEN b.BeklemeGunu <= 7 THEN 3
            WHEN b.BeklemeGunu <= 14 THEN 4 WHEN b.BeklemeGunu <= 30 THEN 5 ELSE 6 END AS BeklemeSira,
       CASE WHEN b.BeklemeGunu = 0 THEN N'Aynı gün' WHEN b.BeklemeGunu <= 3 THEN N'1–3 gün' WHEN b.BeklemeGunu <= 7 THEN N'4–7 gün'
            WHEN b.BeklemeGunu <= 14 THEN N'8–14 gün' WHEN b.BeklemeGunu <= 30 THEN N'15–30 gün' ELSE N'30+ gün' END AS BeklemeBandi,
       y.Yas,
       CASE WHEN y.Yas < 18 THEN 1 WHEN y.Yas < 35 THEN 2 WHEN y.Yas < 65 THEN 3 ELSE 4 END AS YasSira,
       CASE WHEN y.Yas < 18 THEN N'0–17' WHEN y.Yas < 35 THEN N'18–34' WHEN y.Yas < 65 THEN N'35–64' ELSE N'65+' END AS YasGrubu,
       h.Cinsiyet, h.Ilce, h.MesafeKm,
       CASE WHEN h.MesafeKm < 10 THEN N'0–10 km' WHEN h.MesafeKm < 25 THEN N'10–25 km' ELSE N'25+ km' END AS MesafeBandi,
       r.RiskSkoru, r.ModelSurumuId, ms.Ad AS ModelAd,
       CASE WHEN r.RiskSkoru >= 0.5 THEN 4 WHEN r.RiskSkoru >= 0.3 THEN 3 WHEN r.RiskSkoru >= 0.15 THEN 2 WHEN r.RiskSkoru IS NOT NULL THEN 1 END AS BantSira,
       CASE WHEN r.RiskSkoru >= 0.5 THEN N'Çok yüksek' WHEN r.RiskSkoru >= 0.3 THEN N'Yüksek' WHEN r.RiskSkoru >= 0.15 THEN N'Orta'
            WHEN r.RiskSkoru IS NOT NULL THEN N'Düşük' END AS RiskBandi,
       CASE r.Durum WHEN 'Gelmedi' THEN 1 WHEN 'Geldi' THEN 0 END AS Gelmedi,
       CASE WHEN sh.Tur IS NULL THEN 0 ELSE 1 END AS HatirlatmaVar,
       sh.Tur AS SonHatirlatmaTur, sh.Sonuc AS SonHatirlatmaSonuc
FROM randevu.Randevular r
JOIN randevu.Doktorlar d ON d.Id = r.DoktorId
JOIN randevu.Poliklinikler p ON p.Id = d.PoliklinikId
JOIN randevu.Hastalar h ON h.Id = r.HastaId
LEFT JOIN randevu.ModelSurumleri ms ON ms.Id = r.ModelSurumuId
CROSS APPLY (SELECT CAST(r.Zaman AS date) AS Tarih, DATEDIFF(day, '19000101', r.Zaman) % 7 AS GunNo) t
CROSS APPLY (SELECT DATEDIFF(day, CAST(r.OlusturmaZamani AS date), t.Tarih) AS BeklemeGunu) b
CROSS APPLY (SELECT DATEDIFF(year, h.DogumTarihi, t.Tarih)
                    - CASE WHEN DATEADD(year, DATEDIFF(year, h.DogumTarihi, t.Tarih), h.DogumTarihi) > t.Tarih THEN 1 ELSE 0 END AS Yas) y
OUTER APPLY (SELECT TOP (1) x.Tur, x.Sonuc FROM randevu.Hatirlatmalar x WHERE x.RandevuId = r.Id ORDER BY x.Zaman DESC) sh;");

            // Tek sorguda altı ayrı kırılım + genel toplam: GROUPING SETS. GROUPING() hangi boyutun satırı olduğunu söyler.
            migrationBuilder.Sql(@"
CREATE PROCEDURE rapor.sp_GelmemeKirilim @Gun int = 90
AS
SET NOCOUNT ON;
DECLARE @Bugun date = CAST(GETDATE() AS date);
SELECT CASE WHEN GROUPING(Poliklinik) = 0 THEN N'Poliklinik' WHEN GROUPING(GunAdi) = 0 THEN N'Gün'
            WHEN GROUPING(SaatBandi) = 0 THEN N'Saat' WHEN GROUPING(BeklemeBandi) = 0 THEN N'Bekleme süresi'
            WHEN GROUPING(YasGrubu) = 0 THEN N'Yaş' WHEN GROUPING(Kanal) = 0 THEN N'Kanal' ELSE N'Genel' END AS Boyut,
       COALESCE(Poliklinik, GunAdi, SaatBandi, BeklemeBandi, YasGrubu, Kanal, N'Tümü') AS Deger,
       COALESCE(GunNo, BeklemeSira, YasSira, 0) AS Sira,
       COUNT(*) AS Randevu, SUM(Gelmedi) AS Gelmedi,
       CAST(AVG(CAST(Gelmedi AS float)) AS decimal(6, 4)) AS Oran
FROM rapor.vw_RandevuDetay
WHERE Gelmedi IS NOT NULL AND Kanal IN ('Mhrs', 'Telefon', 'Kontrol')
  AND Tarih > DATEADD(day, -@Gun, @Bugun) AND Tarih <= @Bugun
GROUP BY GROUPING SETS ((Poliklinik), (GunNo, GunAdi), (SaatBandi), (BeklemeSira, BeklemeBandi), (YasSira, YasGrubu), (Kanal), ())
ORDER BY Boyut, Sira, Deger;");

            // Üretimde model izleme: sonuç belli olmadan önce kaydedilen tahmin vs gerçekleşen.
            // Hatırlatma yapılan randevularda tahmin 'müdahalesiz' senaryodur; kalibrasyon ayrıca müdahalesiz alt kümede verilir.
            migrationBuilder.Sql(@"
CREATE PROCEDURE rapor.sp_ModelIzleme @Hafta int = 12
AS
SET NOCOUNT ON;
DECLARE @Bugun date = CAST(GETDATE() AS date);
SELECT DATEADD(day, -GunNo, Tarih) AS HaftaBasi, ModelAd,
       COUNT(*) AS Randevu,
       CAST(AVG(RiskSkoru) AS decimal(6, 4)) AS OrtTahmin,
       CAST(AVG(CAST(Gelmedi AS float)) AS decimal(6, 4)) AS GercekOran,
       CAST(AVG(SQUARE(RiskSkoru - Gelmedi)) AS decimal(7, 5)) AS Brier,
       SUM(HatirlatmaVar) AS Hatirlatilan,
       SUM(1 - HatirlatmaVar) AS MudahalesizN,
       CAST(AVG(CASE WHEN HatirlatmaVar = 0 THEN RiskSkoru END) AS decimal(6, 4)) AS MudahalesizTahmin,
       CAST(AVG(CASE WHEN HatirlatmaVar = 0 THEN CAST(Gelmedi AS float) END) AS decimal(6, 4)) AS MudahalesizGercek
FROM rapor.vw_RandevuDetay
WHERE RiskSkoru IS NOT NULL AND Gelmedi IS NOT NULL
  AND Tarih >= DATEADD(week, -@Hafta, @Bugun) AND Tarih <= @Bugun
GROUP BY DATEADD(day, -GunNo, Tarih), ModelAd
ORDER BY HaftaBasi, ModelAd;");

            // Adalet denetimi: model cinsiyeti kullanmıyor; yine de her grupta tahmin ≈ gerçek mi?
            migrationBuilder.Sql(@"
CREATE PROCEDURE rapor.sp_GrupKalibrasyon @Gun int = 56
AS
SET NOCOUNT ON;
DECLARE @Bugun date = CAST(GETDATE() AS date);
SELECT CASE WHEN GROUPING(YasGrubu) = 0 THEN N'Yaş' WHEN GROUPING(MesafeBandi) = 0 THEN N'Uzaklık'
            WHEN GROUPING(Cinsiyet) = 0 THEN N'Cinsiyet' ELSE N'Poliklinik' END AS Boyut,
       COALESCE(YasGrubu, MesafeBandi, CASE Cinsiyet WHEN 'K' THEN N'Kadın' WHEN 'E' THEN N'Erkek' END, Poliklinik) AS Grup,
       COALESCE(YasSira, 0) AS Sira,
       COUNT(*) AS Randevu,
       CAST(AVG(RiskSkoru) AS decimal(6, 4)) AS OrtTahmin,
       CAST(AVG(CAST(Gelmedi AS float)) AS decimal(6, 4)) AS GercekOran,
       CAST(AVG(RiskSkoru) - AVG(CAST(Gelmedi AS float)) AS decimal(6, 4)) AS Fark
FROM rapor.vw_RandevuDetay
WHERE RiskSkoru IS NOT NULL AND Gelmedi IS NOT NULL AND HatirlatmaVar = 0
  AND Tarih > DATEADD(day, -@Gun, @Bugun) AND Tarih <= @Bugun
GROUP BY GROUPING SETS ((YasSira, YasGrubu), (MesafeBandi), (Cinsiyet), (Poliklinik))
ORDER BY Boyut, Sira, Grup;");

            // Müdahale etkisi (gözlemsel): tahmin, hatırlatma YOKKEN beklenen orandır; gerçekleşenle farkı kabaca önlenen gelmemedir.
            migrationBuilder.Sql(@"
CREATE PROCEDURE rapor.sp_MudahaleEtkisi @Gun int = 56
AS
SET NOCOUNT ON;
DECLARE @Bugun date = CAST(GETDATE() AS date);
SELECT BantSira, RiskBandi,
       CASE WHEN HatirlatmaVar = 0 THEN N'Hatırlatma yok'
            ELSE CONCAT(CASE SonHatirlatmaTur WHEN 'Sms' THEN N'SMS · ' ELSE N'Arama · ' END,
                        CASE SonHatirlatmaSonuc WHEN 'Onayladi' THEN N'onayladı' WHEN 'IptalEtti' THEN N'iptal etti'
                             WHEN 'Ulasilamadi' THEN N'ulaşılamadı' ELSE N'yanıt yok' END) END AS Mudahale,
       COUNT(*) AS Randevu,
       SUM(CASE WHEN Durum = 'IptalHasta' AND HatirlatmaVar = 1 THEN 1 ELSE 0 END) AS ErkenIptal,
       SUM(CASE WHEN Gelmedi IS NOT NULL THEN 1 ELSE 0 END) AS Sonuclanan,
       CAST(AVG(CASE WHEN Gelmedi IS NOT NULL THEN RiskSkoru END) AS decimal(6, 4)) AS BeklenenOran,
       CAST(AVG(CAST(Gelmedi AS float)) AS decimal(6, 4)) AS GercekOran,
       CAST(SUM(CASE WHEN Gelmedi IS NOT NULL THEN RiskSkoru END) - SUM(Gelmedi) AS decimal(8, 1)) AS OnlenenTahmini
FROM rapor.vw_RandevuDetay
WHERE RiskSkoru IS NOT NULL AND (Gelmedi IS NOT NULL OR Durum = 'IptalHasta')
  AND Tarih > DATEADD(day, -@Gun, @Bugun) AND Tarih <= @Bugun
GROUP BY BantSira, RiskBandi, HatirlatmaVar, SonHatirlatmaTur, SonHatirlatmaSonuc
ORDER BY BantSira, HatirlatmaVar, Mudahale;");

            // Kayıp kapasite: gelinmeyen slotların hekim-saat karşılığı; ek randevu ve erken iptal ile geri kazanılan.
            migrationBuilder.Sql(@"
CREATE PROCEDURE rapor.sp_KayipKapasite @Ay int = 6
AS
SET NOCOUNT ON;
DECLARE @Bugun date = CAST(GETDATE() AS date);
DECLARE @Bas date = DATEADD(month, -(@Ay - 1), DATEFROMPARTS(YEAR(@Bugun), MONTH(@Bugun), 1));
WITH v AS (
    SELECT FORMAT(Tarih, 'yyyy-MM') AS Ay, Poliklinik, Kanal, Durum, Gelmedi, SlotDakika, HatirlatmaVar
    FROM rapor.vw_RandevuDetay WHERE Tarih >= @Bas AND Tarih <= @Bugun
)
SELECT Ay, Poliklinik,
       SUM(CASE WHEN Gelmedi IS NOT NULL THEN 1 ELSE 0 END) AS Sonuclanan,
       SUM(Gelmedi) AS Gelmedi,
       CAST(SUM(CASE WHEN Gelmedi = 1 THEN SlotDakika ELSE 0 END) / 60.0 AS decimal(8, 1)) AS KayipHekimSaat,
       SUM(CASE WHEN Kanal = 'Ek' AND Gelmedi = 0 THEN 1 ELSE 0 END) AS EkRandevuGelen,
       SUM(CASE WHEN Durum = 'IptalHasta' AND HatirlatmaVar = 1 THEN 1 ELSE 0 END) AS ErkenIptal
FROM v
GROUP BY Ay, Poliklinik
ORDER BY Ay DESC, Poliklinik;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE rapor.sp_KayipKapasite");
            migrationBuilder.Sql("DROP PROCEDURE rapor.sp_MudahaleEtkisi");
            migrationBuilder.Sql("DROP PROCEDURE rapor.sp_GrupKalibrasyon");
            migrationBuilder.Sql("DROP PROCEDURE rapor.sp_ModelIzleme");
            migrationBuilder.Sql("DROP PROCEDURE rapor.sp_GelmemeKirilim");
            migrationBuilder.Sql("DROP VIEW rapor.vw_RandevuDetay");
            migrationBuilder.Sql("DROP SCHEMA rapor");
        }
    }
}
