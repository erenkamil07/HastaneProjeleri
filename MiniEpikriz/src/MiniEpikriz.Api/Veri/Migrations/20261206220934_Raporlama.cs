using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniEpikriz.Api.Veri.Migrations
{
    /// <summary>Raporlama katmanı: görünüm + saklı yordamlar (T-SQL pencere fonksiyonları, PERCENTILE_CONT).</summary>
    public partial class Raporlama : Migration
    {
        protected override void Up(MigrationBuilder m)
        {
            m.Sql("IF SCHEMA_ID('rapor') IS NULL EXEC('CREATE SCHEMA rapor');");

            // Taburcu edilen her yatış için epikriz durumu, onay süresi ve aktif sürüm ölçüleri.
            m.Sql("""
                CREATE OR ALTER VIEW rapor.vw_EpikrizDurum AS
                SELECT y.Id AS YatisId, y.ServisId, s.Kod AS Servis, y.TaburcuZamani,
                       e.Id AS EpikrizId, ISNULL(e.Durum, N'Yok') AS Durum, e.AktifSurum, e.Onaylayan,
                       CAST(e.OnayZamani AT TIME ZONE 'UTC' AT TIME ZONE 'Turkey Standard Time' AS datetime2) AS OnayZamaniYerel,
                       DATEDIFF(MINUTE, y.TaburcuZamani, CAST(e.OnayZamani AT TIME ZONE 'UTC' AT TIME ZONE 'Turkey Standard Time' AS datetime2)) / 60.0 AS OnaySuresiSaat,
                       a.Uretici AS AktifUretici, a.DegisimOrani, a.HataSayisi, a.UyariSayisi
                FROM klinik.Yatislar y
                JOIN klinik.Servisler s ON s.Id = y.ServisId
                LEFT JOIN epikriz.Epikriz e ON e.YatisId = y.Id
                LEFT JOIN epikriz.EpikrizSurum a ON a.EpikrizId = e.Id AND a.SurumNo = e.AktifSurum
                WHERE y.Durum = N'Taburcu';
                """);

            m.Sql("""
                CREATE OR ALTER PROCEDURE rapor.sp_EpikrizOzeti @Gun int = 30, @ServisId int = NULL AS
                BEGIN
                    SET NOCOUNT ON;
                    WITH d AS (
                        SELECT * FROM rapor.vw_EpikrizDurum
                        WHERE TaburcuZamani >= DATEADD(DAY, -@Gun, SYSDATETIME()) AND (@ServisId IS NULL OR ServisId = @ServisId)
                    )
                    SELECT DISTINCT Servis,
                           COUNT(*) OVER (PARTITION BY Servis) AS Taburcu,
                           SUM(CASE WHEN Durum = N'Onaylandi' THEN 1 ELSE 0 END) OVER (PARTITION BY Servis) AS Onayli,
                           SUM(CASE WHEN Durum = N'Taslak' THEN 1 ELSE 0 END) OVER (PARTITION BY Servis) AS Taslak,
                           SUM(CASE WHEN Durum = N'Yok' THEN 1 ELSE 0 END) OVER (PARTITION BY Servis) AS Bekleyen,
                           CAST(PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY OnaySuresiSaat) OVER (PARTITION BY Servis) AS decimal(8,1)) AS MedyanOnaySaat,
                           CAST(100.0 * SUM(CASE WHEN Durum = N'Onaylandi' AND AktifUretici = N'Kural' THEN 1 ELSE 0 END) OVER (PARTITION BY Servis)
                                / NULLIF(SUM(CASE WHEN Durum = N'Onaylandi' THEN 1 ELSE 0 END) OVER (PARTITION BY Servis), 0) AS decimal(5,1)) AS DuzeltmesizOnayYuzde
                    FROM d
                    ORDER BY Servis;
                END
                """);

            // Aktif sürümlerdeki doğrulama bulgularının dağılımı (hangi kural en çok tetikleniyor?).
            m.Sql("""
                CREATE OR ALTER PROCEDURE rapor.sp_BulguDagilimi @Gun int = 30, @ServisId int = NULL AS
                BEGIN
                    SET NOCOUNT ON;
                    SELECT b.Kod, b.Seviye, COUNT(*) AS Adet, COUNT(DISTINCT e.Id) AS Epikriz,
                           CAST(100.0 * COUNT(*) / SUM(COUNT(*)) OVER () AS decimal(5,1)) AS Yuzde
                    FROM epikriz.Epikriz e
                    JOIN klinik.Yatislar y ON y.Id = e.YatisId
                    JOIN epikriz.EpikrizSurum s ON s.EpikrizId = e.Id AND s.SurumNo = e.AktifSurum
                    JOIN epikriz.SurumBulgu b ON b.SurumId = s.Id
                    WHERE y.YatisZamani >= DATEADD(DAY, -@Gun - 10, SYSDATETIME()) AND (@ServisId IS NULL OR y.ServisId = @ServisId)
                    GROUP BY b.Kod, b.Seviye
                    ORDER BY CASE b.Seviye WHEN N'Hata' THEN 0 WHEN N'Uyari' THEN 1 ELSE 2 END, Adet DESC;
                END
                """);

            // Hekim düzenleme yükü: onaylanan epikrizlerde kural taslağından sapma ve sürüm sayısı.
            m.Sql("""
                CREATE OR ALTER PROCEDURE rapor.sp_DuzenlemeYuku @Gun int = 30, @ServisId int = NULL AS
                BEGIN
                    SET NOCOUNT ON;
                    WITH o AS (
                        SELECT d.Servis, d.Onaylayan, d.DegisimOrani, d.AktifSurum,
                               (SELECT COUNT(*) FROM epikriz.EpikrizSurum x WHERE x.EpikrizId = d.EpikrizId AND x.Uretici = N'Hekim') AS HekimSurumu
                        FROM rapor.vw_EpikrizDurum d
                        WHERE d.Durum = N'Onaylandi' AND d.TaburcuZamani >= DATEADD(DAY, -@Gun, SYSDATETIME()) AND (@ServisId IS NULL OR d.ServisId = @ServisId)
                    )
                    SELECT Servis, Onaylayan, COUNT(*) AS Onaylanan,
                           CAST(AVG(DegisimOrani) * 100 AS decimal(5,1)) AS OrtDegisimYuzde,
                           CAST(MAX(DegisimOrani) * 100 AS decimal(5,1)) AS EnFazlaDegisimYuzde,
                           CAST(AVG(CAST(AktifSurum AS decimal(6,2))) AS decimal(4,1)) AS OrtSurum,
                           SUM(CASE WHEN HekimSurumu > 0 THEN 1 ELSE 0 END) AS Duzeltilen
                    FROM o
                    GROUP BY Servis, Onaylayan
                    ORDER BY Servis, Onaylayan;
                END
                """);
        }

        protected override void Down(MigrationBuilder m)
        {
            m.Sql("DROP PROCEDURE IF EXISTS rapor.sp_DuzenlemeYuku;");
            m.Sql("DROP PROCEDURE IF EXISTS rapor.sp_BulguDagilimi;");
            m.Sql("DROP PROCEDURE IF EXISTS rapor.sp_EpikrizOzeti;");
            m.Sql("DROP VIEW IF EXISTS rapor.vw_EpikrizDurum;");
        }
    }
}
