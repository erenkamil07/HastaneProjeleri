using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniNobet.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Raporlama : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE SCHEMA rapor");
            migrationBuilder.Sql("""
                CREATE VIEW rapor.vw_AtamaDetay AS
                SELECT a.Id AS AtamaId, a.CizelgeId, c.BirimId, b.Kod AS BirimKod, c.Yil, c.Ay, c.Durum AS CizelgeDurumu,
                       a.Tarih, a.SlotNo, a.Tur, a.Unvan, a.Puan, a.PersonelId, p.AdSoyad, p.Kidem,
                       CASE WHEN DATEDIFF(day, '19000101', a.Tarih) % 7 IN (5, 6) OR (t.Tarih IS NOT NULL AND t.YarimGun = 0) THEN 1 ELSE 0 END AS OzelGun,
                       t.Ad AS Tatil
                FROM nobet.Atamalar a
                JOIN nobet.Cizelgeler c ON c.Id = a.CizelgeId
                JOIN nobet.Birimler b ON b.Id = c.BirimId
                LEFT JOIN nobet.Personeller p ON p.Id = a.PersonelId
                LEFT JOIN nobet.Tatiller t ON t.Tarih = a.Tarih
                """);

            // Kişi × ay yük; kapanmış aylarda hedef ve yıl içi kümülatif fark (devreden bakiye)
            migrationBuilder.Sql("""
                CREATE PROCEDURE rapor.sp_YukDagilimi @Yil int, @BirimId int = NULL AS
                BEGIN
                    SET NOCOUNT ON;
                    WITH a AS (
                        SELECT d.BirimId, d.BirimKod, d.PersonelId, d.AdSoyad, d.Unvan, d.Ay, d.CizelgeId, d.CizelgeDurumu,
                               SUM(d.Puan) AS Puan, COUNT(*) AS Gorev, SUM(d.OzelGun) AS OzelGun
                        FROM rapor.vw_AtamaDetay d
                        WHERE d.Yil = @Yil AND d.CizelgeDurumu <> 'Taslak' AND d.PersonelId IS NOT NULL AND (@BirimId IS NULL OR d.BirimId = @BirimId)
                        GROUP BY d.BirimId, d.BirimKod, d.PersonelId, d.AdSoyad, d.Unvan, d.Ay, d.CizelgeId, d.CizelgeDurumu)
                    SELECT a.BirimId, a.BirimKod, a.PersonelId, a.AdSoyad, a.Unvan, a.Ay, a.CizelgeDurumu, a.Puan, a.Gorev, a.OzelGun,
                           b.HedefPuan AS Hedef, a.Puan - b.HedefPuan AS Fark,
                           SUM(a.Puan - b.HedefPuan) OVER (PARTITION BY a.PersonelId ORDER BY a.Ay ROWS UNBOUNDED PRECEDING) AS KumulatifFark
                    FROM a
                    LEFT JOIN nobet.Bakiyeler b ON b.PersonelId = a.PersonelId AND b.CizelgeId = a.CizelgeId
                    ORDER BY a.BirimId, a.Unvan, a.AdSoyad, a.Ay;
                END
                """);

            // Birim × unvan × ay adalet göstergeleri (kapanmış aylar)
            migrationBuilder.Sql("""
                CREATE PROCEDURE rapor.sp_AdaletOzeti @Yil int, @BirimId int = NULL AS
                BEGIN
                    SET NOCOUNT ON;
                    SELECT c.BirimId, bi.Kod AS BirimKod, p.Unvan, b.Yil, b.Ay, COUNT(*) AS Kisi,
                           CAST(AVG(b.GerceklesenPuan) AS decimal(6, 2)) AS OrtPuan,
                           CAST(STDEV(b.GerceklesenPuan - b.HedefPuan) AS decimal(6, 2)) AS SapmaStd,
                           MAX(ABS(b.GerceklesenPuan - b.HedefPuan)) AS EnBuyukSapma,
                           SUM(CASE WHEN ABS(b.GerceklesenPuan - b.HedefPuan) > 1.5 THEN 1 ELSE 0 END) AS SapanKisi,
                           MAX(b.HaftaSonuSayisi) - MIN(b.HaftaSonuSayisi) AS OzelGunAraligi
                    FROM nobet.Bakiyeler b
                    JOIN nobet.Personeller p ON p.Id = b.PersonelId
                    JOIN nobet.Cizelgeler c ON c.Id = b.CizelgeId
                    JOIN nobet.Birimler bi ON bi.Id = c.BirimId
                    WHERE b.Yil = @Yil AND (@BirimId IS NULL OR c.BirimId = @BirimId)
                    GROUP BY c.BirimId, bi.Kod, p.Unvan, b.Yil, b.Ay
                    ORDER BY c.BirimId, p.Unvan, b.Ay;
                END
                """);

            // Çözücüden bağımsız, SQL ile kural denetimi (pencere fonksiyonları). Önceki ayın son iki günü de dahil.
            migrationBuilder.Sql("""
                CREATE PROCEDURE rapor.sp_KuralDenetimi @CizelgeId int AS
                BEGIN
                    SET NOCOUNT ON;
                    DECLARE @BirimId int, @Bas date, @Bit date, @Kidemli bit;
                    SELECT @BirimId = c.BirimId, @Bas = DATEFROMPARTS(c.Yil, c.Ay, 1), @Kidemli = b.KidemliGerekli
                    FROM nobet.Cizelgeler c JOIN nobet.Birimler b ON b.Id = c.BirimId WHERE c.Id = @CizelgeId;
                    SET @Bit = EOMONTH(@Bas);

                    WITH kapsam AS (
                        SELECT a.* FROM nobet.Atamalar a JOIN nobet.Cizelgeler c ON c.Id = a.CizelgeId
                        WHERE c.BirimId = @BirimId AND a.PersonelId IS NOT NULL AND a.Tarih BETWEEN DATEADD(day, -2, @Bas) AND @Bit
                          AND (c.Id = @CizelgeId OR c.Durum <> 'Taslak')),
                    sirali AS (
                        SELECT k.*, LAG(k.Tarih) OVER (PARTITION BY k.PersonelId ORDER BY k.Tarih) AS OncekiTarih,
                               LAG(k.Tur) OVER (PARTITION BY k.PersonelId ORDER BY k.Tarih) AS OncekiTur
                        FROM kapsam k),
                    nobetler AS (
                        SELECT k.*, LAG(k.Tarih) OVER (PARTITION BY k.PersonelId ORDER BY k.Tarih) AS OncekiNobet
                        FROM kapsam k WHERE k.Tur = 'Nobet'),
                    bulgu AS (
                        SELECT 'NOBET_SONRASI' AS Kod, CAST(1 AS bit) AS Sert, s.Tarih, s.PersonelId,
                               CONCAT(FORMAT(s.OncekiTarih, 'dd.MM'), ' 24 saat nöbetinin ertesi günü görev') AS Aciklama
                        FROM sirali s WHERE s.OncekiTur = 'Nobet' AND DATEDIFF(day, s.OncekiTarih, s.Tarih) = 1 AND s.Tarih >= @Bas
                        UNION ALL
                        SELECT 'SIK_NOBET', 0, n.Tarih, n.PersonelId, CONCAT('Önceki nöbet ', FORMAT(n.OncekiNobet, 'dd.MM'))
                        FROM nobetler n WHERE DATEDIFF(day, n.OncekiNobet, n.Tarih) = 2 AND n.Tarih >= @Bas
                        UNION ALL
                        SELECT 'IZINLI', 1, k.Tarih, k.PersonelId, CONCAT(i.Tur, ' izni: ', FORMAT(i.Baslangic, 'dd.MM'), '–', FORMAT(i.Bitis, 'dd.MM'))
                        FROM kapsam k JOIN nobet.Izinler i ON i.PersonelId = k.PersonelId AND i.Durum = 'Onaylandi' AND k.Tarih BETWEEN i.Baslangic AND i.Bitis
                        WHERE k.CizelgeId = @CizelgeId
                        UNION ALL
                        SELECT 'AYLIK_SINIR', 1, NULL, k.PersonelId, CONCAT(COUNT(*), ' görev, sınır ', MAX(p.AylikEnFazla))
                        FROM kapsam k JOIN nobet.Personeller p ON p.Id = k.PersonelId
                        WHERE k.CizelgeId = @CizelgeId GROUP BY k.PersonelId HAVING COUNT(*) > MAX(p.AylikEnFazla)
                        UNION ALL
                        SELECT 'ISTEMEDIGI_GUN', 0, k.Tarih, k.PersonelId, 'Kişi bu gün nöbet istemediğini bildirmişti'
                        FROM kapsam k JOIN nobet.Tercihler t ON t.PersonelId = k.PersonelId AND t.Tarih = k.Tarih AND t.Tur = 'Istemiyor'
                        WHERE k.CizelgeId = @CizelgeId)
                    SELECT b.Kod, b.Sert, b.Tarih, b.PersonelId, p.AdSoyad, b.Aciklama
                    FROM bulgu b LEFT JOIN nobet.Personeller p ON p.Id = b.PersonelId
                    UNION ALL
                    SELECT 'ACIK_SLOT', 1, a.Tarih, NULL, NULL, CONCAT(a.Unvan, ' ', a.Tur, ' görevi boş')
                    FROM nobet.Atamalar a WHERE a.CizelgeId = @CizelgeId AND a.PersonelId IS NULL
                    UNION ALL
                    SELECT 'KIDEMLI_YOK', 1, a.Tarih, NULL, NULL, 'Asistan nöbet ekibinde 2. yılını doldurmuş asistan yok'
                    FROM nobet.Atamalar a JOIN nobet.Personeller p ON p.Id = a.PersonelId
                    WHERE @Kidemli = 1 AND a.CizelgeId = @CizelgeId AND a.Tur = 'Nobet' AND a.Unvan = 'Asistan'
                    GROUP BY a.Tarih HAVING MAX(CASE WHEN p.Kidem >= 2 THEN 1 ELSE 0 END) = 0
                    ORDER BY Sert DESC, Tarih;
                END
                """);

            // Nöbet değişimleri: ay bazında talep/onay/ret, devir-takas ayrımı ve karar süresi
            migrationBuilder.Sql("""
                CREATE PROCEDURE rapor.sp_DegisimIstatistik @Yil int, @BirimId int = NULL AS
                BEGIN
                    SET NOCOUNT ON;
                    SELECT c.BirimId, b.Kod AS BirimKod, c.Ay, COUNT(*) AS Talep,
                           SUM(CASE WHEN d.Durum = 'Onaylandi' THEN 1 ELSE 0 END) AS Onaylanan,
                           SUM(CASE WHEN d.Durum = 'Reddedildi' THEN 1 ELSE 0 END) AS Reddedilen,
                           SUM(CASE WHEN d.Durum IN ('KarsiTarafBekliyor', 'SorumluBekliyor') THEN 1 ELSE 0 END) AS Bekleyen,
                           SUM(CASE WHEN d.Durum = 'Onaylandi' AND d.AlinanAtamaId IS NULL THEN 1 ELSE 0 END) AS Devir,
                           SUM(CASE WHEN d.Durum = 'Onaylandi' AND d.AlinanAtamaId IS NOT NULL THEN 1 ELSE 0 END) AS Takas,
                           CAST(AVG(CASE WHEN d.KararZamani IS NOT NULL THEN DATEDIFF(minute, d.TalepZamani, d.KararZamani) / 60.0 END) AS decimal(6, 1)) AS OrtKararSaat
                    FROM nobet.Degisimler d
                    JOIN nobet.Cizelgeler c ON c.Id = d.CizelgeId
                    JOIN nobet.Birimler b ON b.Id = c.BirimId
                    WHERE c.Yil = @Yil AND (@BirimId IS NULL OR c.BirimId = @BirimId)
                    GROUP BY c.BirimId, b.Kod, c.Ay
                    ORDER BY c.BirimId, c.Ay;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var p in new[] { "sp_DegisimIstatistik", "sp_KuralDenetimi", "sp_AdaletOzeti", "sp_YukDagilimi" })
                migrationBuilder.Sql($"DROP PROCEDURE rapor.{p}");
            migrationBuilder.Sql("DROP VIEW rapor.vw_AtamaDetay");
            migrationBuilder.Sql("DROP SCHEMA rapor");
        }
    }
}
