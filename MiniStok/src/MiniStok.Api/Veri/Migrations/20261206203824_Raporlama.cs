using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniStok.Api.Veri.Migrations
{
    /// <summary>Raporlama katmanı: görünüm ve saklı yordamlar (elle yazılmış T-SQL).</summary>
    public partial class Raporlama : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE SCHEMA rapor;");

            migrationBuilder.Sql("""
                CREATE VIEW rapor.vw_StokDetay AS
                SELECT d.Id AS DepoId, d.Ad AS Depo, d.Tur AS DepoTuru,
                       m.Id AS MalzemeId, m.Ad AS Malzeme, m.ItsTakipli,
                       p.Id AS PartiId, p.LotNo, p.Skt,
                       DATEDIFF(DAY, CAST(GETDATE() AS date), p.Skt) AS KalanGun,
                       s.Miktar, CAST(s.Miktar * m.BirimFiyat AS decimal(14,2)) AS Deger,
                       CASE WHEN p.Skt < CAST(GETDATE() AS date) THEN N'0-MiadiGecmis'
                            WHEN DATEDIFF(DAY, CAST(GETDATE() AS date), p.Skt) <= 30 THEN N'1-0_30'
                            WHEN DATEDIFF(DAY, CAST(GETDATE() AS date), p.Skt) <= 90 THEN N'2-31_90'
                            WHEN DATEDIFF(DAY, CAST(GETDATE() AS date), p.Skt) <= 180 THEN N'3-91_180'
                            ELSE N'4-180Ustu' END AS SktBandi
                FROM stok.Stoklar s
                JOIN stok.Depolar d ON d.Id = s.DepoId
                JOIN stok.Partiler p ON p.Id = s.PartiId
                JOIN stok.Malzemeler m ON m.Id = p.MalzemeId
                WHERE s.Miktar > 0;
                """);

            // Depo bazında stok değeri, SKT bantlarına göre (PIVOT).
            migrationBuilder.Sql("""
                CREATE PROCEDURE rapor.sp_StokDegeriSktBandi AS
                BEGIN
                    SET NOCOUNT ON;
                    SELECT Depo,
                           ISNULL([0-MiadiGecmis], 0) AS MiadiGecmis,
                           ISNULL([1-0_30], 0)        AS Gun0_30,
                           ISNULL([2-31_90], 0)       AS Gun31_90,
                           ISNULL([3-91_180], 0)      AS Gun91_180,
                           ISNULL([4-180Ustu], 0)     AS Gun180Ustu,
                           ISNULL([0-MiadiGecmis], 0) + ISNULL([1-0_30], 0) + ISNULL([2-31_90], 0)
                             + ISNULL([3-91_180], 0) + ISNULL([4-180Ustu], 0) AS Toplam
                    FROM (SELECT Depo, DepoTuru, SktBandi, Deger FROM rapor.vw_StokDetay) k
                    PIVOT (SUM(Deger) FOR SktBandi IN ([0-MiadiGecmis], [1-0_30], [2-31_90], [3-91_180], [4-180Ustu])) pv
                    ORDER BY CASE DepoTuru WHEN 'Ana' THEN 0 ELSE 1 END, Depo;
                END
                """);

            // Aylık imha kaybı: depo × ay; en çok kaybettiren malzeme ile birlikte.
            migrationBuilder.Sql("""
                CREATE PROCEDURE rapor.sp_ImhaRaporu @Ay int AS
                BEGIN
                    SET NOCOUNT ON;
                    DECLARE @Bas date = DATEADD(MONTH, -@Ay + 1, DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1));
                    WITH i AS (
                        SELECT FORMAT(h.Zaman, 'yyyy-MM') AS Ay, d.Ad AS Depo, m.Ad AS Malzeme,
                               h.Miktar, h.Miktar * m.BirimFiyat AS Deger
                        FROM stok.Hareketler h
                        JOIN stok.Partiler p ON p.Id = h.PartiId
                        JOIN stok.Malzemeler m ON m.Id = p.MalzemeId
                        JOIN stok.Depolar d ON d.Id = h.KaynakDepoId
                        WHERE h.Tur = 'Imha' AND h.Zaman >= @Bas
                    ), toplam AS (
                        SELECT Ay, Depo, COUNT(*) AS Kalem, SUM(Miktar) AS Miktar, CAST(SUM(Deger) AS decimal(14,2)) AS Deger
                        FROM i GROUP BY Ay, Depo
                    ), enCok AS (
                        SELECT Ay, Depo, Malzeme,
                               ROW_NUMBER() OVER (PARTITION BY Ay, Depo ORDER BY SUM(Deger) DESC) AS Sira
                        FROM i GROUP BY Ay, Depo, Malzeme
                    )
                    SELECT t.Ay, t.Depo, t.Kalem, t.Miktar, t.Deger, e.Malzeme AS EnCokKayip
                    FROM toplam t JOIN enCok e ON e.Ay = t.Ay AND e.Depo = t.Depo AND e.Sira = 1
                    ORDER BY t.Ay DESC, t.Deger DESC;
                END
                """);

            // FEFO uyumu: çıkış hareketlerinin yüzde kaçı FEFO sırasına uydu (gerekçeli istisnalar ayrı sayılır).
            migrationBuilder.Sql("""
                CREATE PROCEDURE rapor.sp_FefoUyum @Gun int AS
                BEGIN
                    SET NOCOUNT ON;
                    SELECT d.Ad AS Depo,
                           COUNT(*) AS CikisSayisi,
                           SUM(CASE WHEN h.FefoIhlali = 1 THEN 1 ELSE 0 END) AS Istisna,
                           CAST(100.0 * SUM(CASE WHEN h.FefoIhlali = 0 THEN 1 ELSE 0 END) / COUNT(*) AS decimal(5,1)) AS UyumYuzde,
                           SUM(CASE WHEN h.Tur = 'Sarf' THEN h.Miktar ELSE 0 END) AS SarfMiktar
                    FROM stok.Hareketler h
                    JOIN stok.Depolar d ON d.Id = h.KaynakDepoId
                    WHERE h.Tur IN ('Sarf', 'Transfer') AND h.Zaman >= DATEADD(DAY, -@Gun, GETDATE())
                    GROUP BY d.Ad
                    ORDER BY d.Ad;
                END
                """);

            // İTS mutabakatı: takipli partilerde "stoktaki kutu sayısı" = "depolardaki toplam miktar" olmalı.
            migrationBuilder.Sql("""
                CREATE PROCEDURE rapor.sp_ItsMutabakat AS
                BEGIN
                    SET NOCOUNT ON;
                    WITH st AS (SELECT PartiId, SUM(Miktar) AS StokMiktar FROM stok.Stoklar GROUP BY PartiId),
                         kb AS (SELECT PartiId, COUNT(*) AS StoktakiKutu FROM stok.KarekodBirimleri WHERE Durum = 'Stokta' GROUP BY PartiId)
                    SELECT m.Ad AS Malzeme, p.LotNo, p.Skt,
                           ISNULL(st.StokMiktar, 0) AS StokMiktar, ISNULL(kb.StoktakiKutu, 0) AS StoktakiKutu,
                           ISNULL(kb.StoktakiKutu, 0) - ISNULL(st.StokMiktar, 0) AS Fark
                    FROM stok.Partiler p
                    JOIN stok.Malzemeler m ON m.Id = p.MalzemeId AND m.ItsTakipli = 1
                    LEFT JOIN st ON st.PartiId = p.Id
                    LEFT JOIN kb ON kb.PartiId = p.Id
                    WHERE ISNULL(st.StokMiktar, 0) > 0 OR ISNULL(kb.StoktakiKutu, 0) > 0
                    ORDER BY CASE WHEN ISNULL(kb.StoktakiKutu, 0) <> ISNULL(st.StokMiktar, 0) THEN 0 ELSE 1 END, m.Ad, p.Skt;
                END
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE rapor.sp_ItsMutabakat;");
            migrationBuilder.Sql("DROP PROCEDURE rapor.sp_FefoUyum;");
            migrationBuilder.Sql("DROP PROCEDURE rapor.sp_ImhaRaporu;");
            migrationBuilder.Sql("DROP PROCEDURE rapor.sp_StokDegeriSktBandi;");
            migrationBuilder.Sql("DROP VIEW rapor.vw_StokDetay;");
            migrationBuilder.Sql("DROP SCHEMA rapor;");
        }
    }
}
