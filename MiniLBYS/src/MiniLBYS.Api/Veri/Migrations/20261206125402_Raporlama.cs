using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniLBYS.Api.Veri.Migrations
{
    /// <summary>
    /// Raporlama şeması: elle yazılmış SQL. Raporlar canlı tablolara değil bu view'a bakar;
    /// ileride ayrı bir raporlama veritabanına taşınırsa yalnızca view değişir.
    /// </summary>
    public partial class Raporlama : Migration
    {
        protected override void Up(MigrationBuilder m)
        {
            m.Sql("IF SCHEMA_ID('rapor') IS NULL EXEC('CREATE SCHEMA rapor');");

            // Her aktif sonucun süreleri (dakika). TAT = turnaround time.
            m.Sql("""
                CREATE VIEW rapor.vw_SonucSureleri AS
                SELECT s.Id AS SonucId, n.Id AS NumuneId, n.Barkod, n.Oncelik, n.IsteyenBirim, n.NumuneTipi,
                       t.LoincKodu, ts.KisaAd, ts.Bolum, ts.Sira,
                       n.KabulZamani, s.AlinmaZamani, s.TeknikOnayZamani, s.UzmanOnayZamani,
                       DATEDIFF(MINUTE, n.KabulZamani, s.AlinmaZamani)       AS AnalizDk,
                       DATEDIFF(MINUTE, s.AlinmaZamani, s.UzmanOnayZamani)   AS OnayDk,
                       DATEDIFF(MINUTE, n.KabulZamani, s.UzmanOnayZamani)    AS ToplamDk,
                       CASE n.Oncelik WHEN 'Acil' THEN 60 ELSE 240 END       AS HedefDk,
                       s.OtomatikOnaylandi, s.Panik, s.Bayrak, s.OnayEngelleri,
                       pb.BildirimZamani,
                       DATEDIFF(MINUTE, s.AlinmaZamani, pb.BildirimZamani)   AS PanikBildirimDk
                FROM lbys.Sonuclar s
                JOIN lbys.Tetkikler t  ON t.Id = s.TetkikId
                JOIN lbys.Numuneler n  ON n.Id = t.NumuneId
                JOIN lbys.Testler ts   ON ts.LoincKodu = t.LoincKodu
                LEFT JOIN lbys.PanikBildirimleri pb ON pb.SonucId = s.Id
                WHERE s.Aktif = 1;
                """);

            // TAT raporu: test ve öncelik bazında medyan / 90. yüzdelik ve hedef içinde kalma oranı.
            // PERCENTILE_CONT bir pencere fonksiyonu olduğu için DISTINCT ile tek satıra indirilir.
            m.Sql("""
                CREATE PROCEDURE rapor.sp_TatRaporu @Gun int AS
                BEGIN
                    SET NOCOUNT ON;
                    WITH v AS (
                        SELECT * FROM rapor.vw_SonucSureleri
                        WHERE UzmanOnayZamani IS NOT NULL AND KabulZamani >= DATEADD(DAY, -@Gun, CAST(GETDATE() AS date))
                    )
                    SELECT DISTINCT Sira, KisaAd, Bolum, Oncelik, HedefDk,
                        COUNT(*) OVER (PARTITION BY KisaAd, Oncelik) AS SonucSayisi,
                        PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY AnalizDk) OVER (PARTITION BY KisaAd, Oncelik) AS MedyanAnalizDk,
                        PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY ToplamDk) OVER (PARTITION BY KisaAd, Oncelik) AS MedyanToplamDk,
                        PERCENTILE_CONT(0.9) WITHIN GROUP (ORDER BY ToplamDk) OVER (PARTITION BY KisaAd, Oncelik) AS P90ToplamDk,
                        CAST(100.0 * SUM(CASE WHEN ToplamDk <= HedefDk THEN 1 ELSE 0 END) OVER (PARTITION BY KisaAd, Oncelik)
                             / COUNT(*) OVER (PARTITION BY KisaAd, Oncelik) AS decimal(5,1)) AS HedefIcindeYuzde,
                        CAST(100.0 * SUM(CAST(OtomatikOnaylandi AS int)) OVER (PARTITION BY KisaAd, Oncelik)
                             / COUNT(*) OVER (PARTITION BY KisaAd, Oncelik) AS decimal(5,1)) AS OtomatikOnayYuzde
                    FROM v
                    ORDER BY Sira, Oncelik;
                END
                """);

            // Laboratuvar özeti: 3 sonuç kümesi (genel, günlük, otomatik onay engelleri).
            m.Sql("""
                CREATE PROCEDURE rapor.sp_LaboratuvarOzeti @Gun int AS
                BEGIN
                    SET NOCOUNT ON;
                    DECLARE @Bas date = DATEADD(DAY, -@Gun, CAST(GETDATE() AS date));

                    -- 1) Genel göstergeler
                    SELECT
                        (SELECT COUNT(*) FROM lbys.Numuneler WHERE KabulZamani >= @Bas) AS NumuneSayisi,
                        (SELECT COUNT(*) FROM lbys.Numuneler WHERE KabulZamani >= @Bas AND Durum = 'Red') AS RedSayisi,
                        COUNT(*) AS SonucSayisi,
                        CAST(100.0 * SUM(CAST(OtomatikOnaylandi AS int)) / NULLIF(COUNT(*), 0) AS decimal(5,1)) AS OtomatikOnayYuzde,
                        SUM(CAST(Panik AS int)) AS PanikSayisi,
                        SUM(CASE WHEN Panik = 1 AND BildirimZamani IS NULL THEN 1 ELSE 0 END) AS BildirilmemisPanik,
                        CAST(AVG(CAST(PanikBildirimDk AS decimal(9,2))) AS decimal(9,1)) AS OrtPanikBildirimDk,
                        CAST(100.0 * SUM(CASE WHEN PanikBildirimDk <= 30 THEN 1 ELSE 0 END)
                             / NULLIF(SUM(CASE WHEN BildirimZamani IS NOT NULL THEN 1 ELSE 0 END), 0) AS decimal(5,1)) AS Panik30DkIcindeYuzde
                    FROM rapor.vw_SonucSureleri
                    WHERE KabulZamani >= @Bas;

                    -- 2) Günlük iş yükü
                    SELECT CAST(KabulZamani AS date) AS Gun,
                           COUNT(DISTINCT NumuneId) AS NumuneSayisi,
                           COUNT(DISTINCT CASE WHEN Oncelik = 'Acil' THEN NumuneId END) AS AcilNumune,
                           COUNT(*) AS SonucSayisi,
                           SUM(CAST(Panik AS int)) AS PanikSayisi
                    FROM rapor.vw_SonucSureleri
                    WHERE KabulZamani >= @Bas
                    GROUP BY CAST(KabulZamani AS date)
                    ORDER BY Gun;

                    -- 3) Otomatik onaydan neden geçemedi? (OnayEngelleri "OO2 Panik değer; OO3 Referans dışı" biçiminde)
                    SELECT LEFT(LTRIM(e.value), 3) AS KuralKodu, LTRIM(e.value) AS Kural, COUNT(*) AS Sayi
                    FROM rapor.vw_SonucSureleri v
                    CROSS APPLY STRING_SPLIT(v.OnayEngelleri, ';') e
                    WHERE v.KabulZamani >= @Bas AND v.OnayEngelleri IS NOT NULL AND LTRIM(e.value) <> ''
                    GROUP BY LTRIM(e.value)
                    ORDER BY Sayi DESC;
                END
                """);
        }

        protected override void Down(MigrationBuilder m)
        {
            m.Sql("DROP PROCEDURE IF EXISTS rapor.sp_LaboratuvarOzeti;");
            m.Sql("DROP PROCEDURE IF EXISTS rapor.sp_TatRaporu;");
            m.Sql("DROP VIEW IF EXISTS rapor.vw_SonucSureleri;");
        }
    }
}
